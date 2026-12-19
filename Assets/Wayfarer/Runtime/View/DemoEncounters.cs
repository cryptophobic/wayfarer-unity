using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wayfarer.Battle;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// TEMPORARY, for the demo (2026-12-01): enemies in the world until the encounters come from
    /// the exported JSON (mostly obstacles; wandering or ambushing foes are not decided yet).
    /// Each region but the village, the start and the tower gets 0 to 2 groups, each one of the
    /// usual line-ups of game_system/tactics/enemies.md, at a seeded random spot away from the
    /// passages. Walking within Radius of a group starts a battle with it. The Explorer owns this:
    /// which groups are beaten, the battle, the autosave.
    sealed class DemoEncounters
    {
        // the line-ups of enemies.md that have units (1 bear, 3-4 watchmen, 5-7 robbers, three wolves);
        // the troll (2) is left out for now: no model yet, and its placeholder capsule is in the way
        static readonly string[][] LineUps =
        {
            new[] { "bear" }, new[] { "watchman" }, new[] { "watchman", "watchman" },
            new[] { "cutthroat" }, new[] { "bowman" }, new[] { "cutthroat", "bowman" }, new[] { "wolf", "wolf", "wolf" },
        };

        public const float Radius = 2.5f;     // tiles: this close and they attack

        public sealed class Group
        {
            public int Id, Region;
            public Vector3 At;
            public string[] Kinds;
            public GameObject Go;
            public bool Armed = true;          // false until the hero has stepped away (after a failed start)
        }

        public readonly List<Group> Groups = new();
        public readonly HashSet<int> Beaten = new();
        Transform root;
        readonly List<Object> owned = new();

        public void Build(WorldView v, Transform parent)
        {
            Clear();
            var w = v.World;
            root = new GameObject("Demo encounters (temporary)").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(w.Seed * 7919 + 1013);

            // where a group may stand: walkable with walkable around it, away from passages, people and the spawn
            var keepAway = new List<Vector2>();
            foreach (var d in w.Doors) keepAway.Add(new Vector2(d.Tile.x + 1, d.Tile.y + 1));
            foreach (var n in w.Npcs) keepAway.Add(new Vector2(n.Tile.x + 1, n.Tile.y + 1));
            keepAway.Add(new Vector2(w.Spawn.x + 0.5f, w.Spawn.y + 0.5f));
            var guarded = new List<Vector2Int>(v.Herds);   // herds with their herdsmen, people at work: well away from them
            foreach (var p in w.Props) if (p.kind == "villager" && p.role is "mower" or "stacker" or "beekeeper" or "fisherman") guarded.Add(new(p.x, p.y));
            foreach (var n in w.Npcs) if (n.Kind is "shepherd" or "goatherd") guarded.Add(n.Tile);
            var places = new Dictionary<int, List<Vector2Int>>();
            for (int y = 2; y < w.Height - 2; y += 2)
            for (int x = 2; x < w.Width - 2; x += 2)
            {
                int r = w.RegionAt(x, y);
                if (r == WorldData.Wall) continue;
                bool open = true;
                for (int dy = -2; dy <= 2 && open; dy++)
                for (int dx = -2; dx <= 2 && open; dx++)
                    open = w.IsWalkable(x + dx, y + dy) && w.RegionAt(x + dx, y + dy) == r;
                if (!open || keepAway.Any(k => (k - new Vector2(x, y)).sqrMagnitude < (Radius + 3) * (Radius + 3))) continue;
                if (guarded.Any(k => (k - new Vector2Int(x, y)).sqrMagnitude < 18 * 18)) continue;
                if (!places.TryGetValue(r, out var list)) places[r] = list = new List<Vector2Int>();
                list.Add(new Vector2Int(x, y));
            }

            var ring = Own(BattleFx.Ring(Radius - 0.1f, Radius, 64));
            var ringMat = Own(BattleView.MakeTransparent(new Color(1f, 0.45f, 0.15f, 0.22f)));
            foreach (var region in w.Regions.OrderBy(r => r.Id))
            {
                int count = rng.Next(0, 3);
                if (region.Biome == "village" || region.Id == w.StartRegion || region.Id == w.FinishRegion) continue;
                if (!places.TryGetValue(region.Id, out var spots)) continue;
                var taken = new List<Vector2Int>();
                for (int i = 0; i < count; i++)
                {
                    var free = spots.Where(s => taken.All(t => (t - s).sqrMagnitude > 64)).ToList();
                    if (free.Count == 0) break;
                    var at = free[rng.Next(free.Count)];
                    taken.Add(at);
                    var g = new Group
                    {
                        Id = Groups.Count, Region = region.Id, Kinds = LineUps[rng.Next(LineUps.Length)],
                        At = OnGround(v, w.ToWorld(at.x + 0.5f, at.y + 0.5f)),
                    };
                    g.Go = Spawn(v, g, ring, ringMat, rng);
                    Groups.Add(g);
                }
            }
            foreach (var g in Groups) if (Beaten.Contains(g.Id)) g.Go.SetActive(false);
        }

        GameObject Spawn(WorldView v, Group g, Mesh ring, Material ringMat, System.Random rng)
        {
            var go = new GameObject($"Encounter {g.Id}: {string.Join(" + ", g.Kinds)}");
            go.transform.SetParent(root, false);
            go.transform.position = g.At;
            for (int i = 0; i < g.Kinds.Length; i++)
            {
                float a = (i / (float)g.Kinds.Length + (float)rng.NextDouble() * 0.2f) * Mathf.PI * 2f;
                var offset = g.Kinds.Length == 1 ? Vector3.zero : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.75f;
                var pos = OnGround(v, g.At + offset);
                var facing = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                var entry = v.People != null ? v.People.For(g.Kinds[i]) : null;
                Transform body;
                if (entry != null)
                {
                    body = Object.Instantiate(entry.model, go.transform).transform;
                    UnitModels.Dress(body, entry, g.Id * 31 + i);
                    UnitModels.KeepProps(body, entry.props);
                    body.localScale *= v.PeopleScale;
                    if (!body.TryGetComponent(out Animator anim)) anim = body.gameObject.AddComponent<Animator>();
                    anim.runtimeAnimatorController = entry.controller;
                    anim.applyRootMotion = false;
                }
                else   // no model yet (the troll): a big dark capsule holds its place
                {
                    body = GameObject.CreatePrimitive(PrimitiveType.Capsule).transform;
                    Object.Destroy(body.GetComponent<Collider>());
                    body.SetParent(go.transform, false);
                    body.localScale = new Vector3(0.7f, 0.9f, 0.7f) * v.PeopleScale * 1.6f;
                    var m = Own(BattleView.MakeTransparent(new Color(0.25f, 0.33f, 0.2f, 1f)));
                    body.GetComponent<MeshRenderer>().sharedMaterial = m;
                    pos += Vector3.up * body.localScale.y;
                }
                body.SetPositionAndRotation(pos, facing * body.rotation);
            }
            // a faint orange ring on the ground: how close is too close
            var r = new GameObject("Danger");
            r.transform.SetParent(go.transform, false);
            r.transform.localPosition = Vector3.up * 0.12f;
            r.AddComponent<MeshFilter>().sharedMesh = ring;
            var mr = r.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ringMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Vector3 OnGround(WorldView v, Vector3 p) => new(p.x, v.GroundAt(p), p.z);

        /// The group the hero has walked into, if any (seen, not beaten, armed); disarmed groups
        /// arm again once the hero is away.
        public Group Touching(Vector3 hero, System.Func<int, bool> seen)
        {
            Group hit = null;
            foreach (var g in Groups)
            {
                if (Beaten.Contains(g.Id)) continue;
                bool visible = seen(g.Region);
                if (g.Go.activeSelf != visible) g.Go.SetActive(visible);
                var d = new Vector2(hero.x - g.At.x, hero.z - g.At.z).magnitude;
                if (!g.Armed) { if (d > Radius + 1f) g.Armed = true; continue; }
                if (visible && d < Radius && hit == null) hit = g;
            }
            return hit;
        }

        public void Beat(Group g)
        {
            Beaten.Add(g.Id);
            if (g.Go != null) g.Go.SetActive(false);
        }

        T Own<T>(T o) where T : Object { owned.Add(o); return o; }

        public void Clear()
        {
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
            Groups.Clear();
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
