using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// A laid-out village's furnishing, as the generator placed it (entities.json "props"): benches,
    /// barrels, crates, buckets, tables, wagons, the smith's cauldron, the inn's lantern, cows,
    /// horses, a dog, villagers. Each stands on its tiles (which the hero cannot walk through) and
    /// looks the way it is told; here they are only drawn. Which piece a kind of thing is and who
    /// plays a role are the village kit's tables (Resources/VillageKit.asset, in the Inspector);
    /// any other kind is a beast of the unit models (a dog by its breed).
    public partial class WorldView
    {

        static Vector3 Compass(string facing) => facing switch
        {
            "n" => Vector3.forward, "s" => Vector3.back, "e" => Vector3.right, "w" => Vector3.left, _ => Vector3.back,
        };

        void BuildVillageLife(Transform parent)
        {
            var w = World;
            if (w.Props.Count == 0) return;
            var kit = VillageKit.Load();
            int folk = 0, things = 0;
            var unknown = new System.Collections.Generic.HashSet<string>();
            var stallTrade = StallTrades(w);
            foreach (var p in w.Props)
            {
                var look = Compass(p.facing);
                // the middle of its tiles, in tile coordinates and in the world
                float tx = p.x + p.w / 2f, ty = p.y + p.h / 2f;
                var at = w.ToWorld(tx, ty, Footing(tx, ty));
                var seed = p.x * 7919 + p.y * 31 + w.Seed;
                if (p.kind == "wares" && kit != null)   // by a stall: a crate, sack or barrel of what it sells
                {
                    int trade = NearestStall(w, p, stallTrade);
                    var side = Thing(kit, trade >= 0 ? Trades[trade].side : "Crate_Wooden", parent, at, look, 1, 1);
                    if (side != null)
                    {
                        float big = Bounds(side).size.magnitude;   // a crate or barrel by a stall, not a packing case
                        if (big > 0.9f) side.localScale *= 0.9f / big;
                        StandOn(side, at.y);
                        Unsquare(side, seed);
                        if (trade >= 0 && Trades[trade].onSide is { } onTop && PieceOf(kit, onTop, true) is { } lying)
                        {
                            // tossed on top, a little askew and off its middle
                            var sb = Bounds(side);
                            lying.rotation = Quaternion.Euler(0f, 25f + seed % 40, 0f) * lying.rotation;
                            float sz = Mathf.Max(Bounds(lying).size.x, Bounds(lying).size.z);
                            if (sz > 1e-3f) lying.localScale = Vector3.one * 0.5f / sz;
                            // its face painted (a plain wooden one is lost on the crate's boards)
                            foreach (var r in lying.GetComponentsInChildren<Renderer>())
                                foreach (var m in r.materials)
                                    if (m.HasProperty(SteelColorId) && m.GetColor(SteelColorId).r > 0.4f)
                                        m.SetColor(SteelColorId, m.GetColor(SteelColorId) * new Color(0.75f, 0.32f, 0.26f));
                            // down on the lid, not over it: the crate's top is found by a ray, not its bounds
                            float lid = float.MinValue;
                            var probe = new Vector3(sb.center.x, sb.max.y + 0.5f, sb.center.z);
                            var cols = new List<MeshCollider>();
                            foreach (var f in side.GetComponentsInChildren<MeshFilter>())
                                if (f.sharedMesh != null && f.sharedMesh.isReadable) cols.Add(f.gameObject.AddComponent<MeshCollider>());
                            Physics.SyncTransforms();
                            foreach (var hit in Physics.RaycastAll(probe, Vector3.down, 1.5f))
                                if (hit.collider is MeshCollider mc && cols.Contains(mc)) lid = Mathf.Max(lid, hit.point.y);
                            foreach (var c in cols) Destroy(c);
                            if (lid == float.MinValue) lid = sb.max.y - 0.03f;   // no mesh to look at: a little under its bounds (the corner irons)
                            lying.position = new Vector3(sb.center.x + 0.05f, lid, sb.center.z - 0.04f);
                            StandOn(lying, lid - 0.01f);
                            lying.SetParent(side, true);
                        }
                        things++;
                    }
                    continue;
                }
                if (p.kind == "villager")
                {
                    // the kit says who plays the role; an older file named the model itself
                    var person = (kit != null ? kit.PersonFor(p.role) : null) ?? p.model ?? "villager";
                    var made = Villager(parent, person, $"Villager {++folk} ({p.role})", at, look, seed, p.role);   // his trade's looks and work: WorldFolk.cs
                    if (made == null) folk--;
                    else if (p.role == "fisherman") FishingRod(made, look);   // his rod and line (WorldFishery.cs)
                }
                else if (p.kind is "outhouse" or "dung heap")   // built in code (WorldYard)
                {
                    YardThing(p.kind, at, look, parent, seed);
                    things++;
                }
                else if (p.kind == "herb camp")   // the herb witch's fire, cauldron and herbs (WorldSwamp)
                {
                    HerbWitchCamp(at, parent, seed);
                    things++;
                }
                else if (RuinProp(parent, p, at, look, seed)) things++;   // the sealed spring, its altar (WorldRuins.cs)
                else if (RuinFolkProp(parent, p, at, look, seed)) things++;   // the guard's tent, the scholar's table, pits (WorldRuinsFolk.cs)
                else if (WoodlandProp(parent, p, at, look, seed)) things++;   // stumps, woodpiles, the charcoal pit (WorldWoodland.cs)
                else if (FisheryProp(parent, p, at, look, seed)) things++;   // the rowboat, the rack of nets (WorldFishery.cs)
                else if (LakeProp(parent, p, at, look, seed)) things++;   // piers, willows; the meal in the field, the beekeeper's table (WorldLakes.cs)
                else if (MeadowProp(parent, p, at, look, seed)) things++;   // the beehives (WorldMeadow.cs)
                else if (p.kind == "fruit tree")
                {
                    if (FruitTree(parent, at, seed)) things++; else unknown.Add(p.kind);
                }
                else if (p.kind == "bush" || p.kind == "tree")
                {
                    // a bush by a house or in a clump on the grass, a shade tree: the forest's own
                    var kind = p.kind == "bush" ? PropKind.Bush : PropKind.Tree;
                    if (people != null && people.nature != null
                        && people.nature.Place(kind, parent.InverseTransformPoint(at), seed, parent, kind == PropKind.Bush ? 1.5f : 1f) != null) things++;
                    else unknown.Add(p.kind);
                }
                else if (kit != null && kit.ThingFor(p.kind, p.use) is { } row)
                {
                    if (row.onWall > 0f)
                    {
                        // on the wall behind its tile (the tile before the wall), at its height
                        var piece = kit.Get(row.model);
                        if (piece == null) { unknown.Add(row.model); continue; }
                        var wall = w.ToWorld(p.x + 0.5f, p.y + 0.5f, Footing(p.x + 0.5f, p.y + 0.5f)) - look * 0.38f;
                        var holder = new GameObject(row.model).transform;
                        holder.SetParent(parent, false);
                        holder.SetPositionAndRotation(wall + Vector3.up * row.onWall, Quaternion.LookRotation(look));
                        Battle.HeldItems.Tint(Instantiate(piece, holder, false));
                        things++;
                        continue;
                    }
                    if (p.kind == "windmill")
                    {
                        if (Windmill(kit, row.model, parent, at, look, p.w, seed)) things++;
                        else unknown.Add(row.model);
                        continue;
                    }
                    if (p.kind == "bucket" && p.use == "by the well" && w.Buildings.Find(b => b.kind == "well") is { } well)
                    {
                        // stood against the well's wall; it takes no tile, one walks by
                        var mid = w.ToWorld(well.x + well.w / 2f, well.y + well.h / 2f, at.y);
                        var out_ = Vector3.ProjectOnPlane(w.ToWorld(p.x + 0.5f, p.y + 0.5f) - mid, Vector3.up).normalized;
                        at = mid + out_ * (well.w / 2f + 0.22f);
                        at.y = GroundAt(at);
                        var pail = Thing(kit, row.model, parent, at, look, 1, 1);
                        if (pail != null) { PailWater(pail); things++; }
                        continue;
                    }
                    var thing = Thing(kit, row.model, parent, at, look, p.w, p.h);
                    if (thing == null) { unknown.Add(row.model); continue; }
                    things++;
                    if (p.w == 1 && p.h == 1 && Loose(p.kind)) Unsquare(thing, seed);
                    if (p.kind == "bucket" && p.use == "dogs' water")
                    {
                        PailWater(thing);
                        var stand = thing.position + look * 0.75f;
                        var dt = TileOf(stand);
                        if (animals && people != null && OnFoot(dt.x, dt.y) &&
                            PlaceAnimal(parent, "shiba", dt.x, dt.y + 2, new System.Random(seed), roam: 4f, roamSpeed: 1f, rest: "Eating") is { } dog && dog.TryGetComponent<Roamer>(out var goes))
                        {
                            goes.drink = stand;
                            goes.bowl = thing.position;
                        }
                    }
                    if (p.kind == "table" && p.use == "inn") InnTable(kit, thing, parent, look, seed);
                    else if (!string.IsNullOrEmpty(row.onTop)) OnTop(kit, row.onTop, thing, parent, look, row.onTopRoll);
                    if (p.kind == "water barrel") WaterIn(thing);
                    if (p.kind == "anvil")   // the kit's is a giant's: its face at a smith's knuckles (~0.8 m)
                    {
                        float floor = Bounds(thing).min.y;
                        thing.localScale *= 0.8f;
                        thing.position += Vector3.up * (floor - Bounds(thing).min.y);
                        var ab = Bounds(thing);
                        anvilFace = new Vector3(ab.center.x, ab.max.y, ab.center.z);
                    }   // the smith's quench: open, full of water
                    if (stallTrade.TryGetValue(p, out var t)) Wares(kit, thing, seed, Trades[t]);
                    if (!string.IsNullOrEmpty(p.load) && p.load != "none") Cargo(kit, p.load, thing, seed);
                    if (!string.IsNullOrEmpty(row.flock))   // the coop's hens about it
                        Flock(parent, row.flock, row.flockCount, new Vector2Int(p.x + p.w / 2, p.y + p.h / 2), new System.Random(seed));
                }
                else if (people != null && people.For(p.breed ?? p.kind) != null)
                {
                    var (roam, pace) = p.use == "tethered" ? (0f, 0f) : Roaming(p.kind);   // tied at the byre: stays put
                    if (p.use == "tethered") Tether(at, look, parent, seed);
                    PlaceAnimal(parent, p.breed ?? p.kind, p.x, p.y, new System.Random(seed),
                                new Vector2(tx, ty), Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, roam, pace);
                }
                else
                    unknown.Add(p.kind);
            }
            if (kit != null) Pond(parent, kit);
            InnSign(parent);
            StreetDogs(parent);
            Debug.Log($"[Wayfarer] village life: {folk} villagers, {things} things");
            if (unknown.Count > 0)
                Debug.LogWarning($"[Wayfarer] village: nothing to draw for {string.Join(", ", unknown)} " +
                                 "(add it to Resources/VillageKit: Things, or to the unit models)");
        }

        /// The windmill: its tower as wide as its tiles (the sails reach out past them, high over
        /// the ground), its sails to `look` and turning slowly in the wind.
        bool Windmill(VillageKit kit, string name, Transform parent, Vector3 at, Vector3 look, int n, int seed)
        {
            var prefab = kit.Get(name);
            if (prefab == null) return false;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(at, Quaternion.LookRotation(look));
            var model = Instantiate(prefab, holder, false).transform;
            Battle.HeldItems.Tint(model.gameObject);
            Transform sails = null, tower = null;
            foreach (var t in model.GetComponentsInChildren<Transform>())
                if (t.GetComponent<Renderer>() != null) { if (t.name.EndsWith("Blades")) sails = t; else tower = t; }
            if (tower == null) { Destroy(holder.gameObject); return false; }
            var tb = tower.GetComponent<Renderer>().bounds;
            holder.localScale = Vector3.one * (n * 0.95f / Mathf.Max(0.01f, Mathf.Max(tb.size.x, tb.size.z)));
            StandOn(holder, at.y - 0.05f);   // its foot a little into the knoll
            if (sails != null)
            {
                var spin = sails.gameObject.AddComponent<Spin>();
                spin.axis = holder.forward;
                spin.speed = 22f + 8f * Hash01(seed, 5);   // degrees a second: a steady breeze
                sails.Rotate(holder.forward, Hash01(seed, 7) * 45f, Space.World);
            }
            return true;
        }

        /// Turns its object round a world axis through its own middle (a windmill's sails).
        sealed class Spin : MonoBehaviour
        {
            public Vector3 axis = Vector3.forward;
            public float speed = 20f;
            void Update() => transform.Rotate(axis, speed * Time.deltaTime, Space.World);
        }

        /// A kit model on its tiles: turned so its front looks `look` and its long side lies along
        /// the tiles' long side, made smaller if it would not fit them, standing on the ground.
        Transform Thing(VillageKit kit, string name, Transform parent, Vector3 at, Vector3 look, int w, int h)
        {
            var prefab = kit.Get(name);
            if (prefab == null) return null;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var model = Instantiate(prefab, holder, false).transform;
            Battle.HeldItems.Tint(model.gameObject);   // the props kit's colours are in its corners (carrots, apples)
            // its size as it comes (the holder not turned yet: world axes are its own)
            var size = Bounds(holder).size;
            bool modelLongX = size.x >= size.z;
            bool tilesLongX = w >= h;
            bool lookX = Mathf.Abs(look.x) > 0.5f;
            // after turning the holder to `look`, its local Z runs along look: the model's long side
            // should run along the tiles' long side
            bool wantLongZ = w != h && tilesLongX == lookX;
            if (w != h && wantLongZ == modelLongX) model.localRotation = Quaternion.Euler(0f, 90f, 0f) * model.localRotation;
            holder.rotation = Quaternion.LookRotation(look);
            var b = Bounds(holder);
            float fit = Mathf.Min(1f, Mathf.Min((w + 0.25f) / Mathf.Max(0.01f, b.size.x), (h + 0.25f) / Mathf.Max(0.01f, b.size.z)));
            holder.localScale = Vector3.one * fit;
            StandOn(holder, at.y);
            return holder;
        }

        // What a stall sells, one trade a stall (no two stalls of a fair alike while trades last).
        // A ware: a kit piece, laid flat or not, how many side by side, its size (the longest side,
        // metres; 0: as big as its place allows, for crates and pots), piled up (a heap of fish) or
        // side by side. The counter's wares, the
        // upper shelf's (a cart's: other, smaller things), and what stands by the stall.
        // "salo" and "kolbasa" (a ring of home-made sausage) are built in code: the kit's sausage
        // reads as a twig.
        struct Ware { public string piece; public bool flat, pile; public int count; public float size; public Color? tint;
                      public Ware(string piece, bool flat, int count, float size, bool pile, Color? tint) { this.piece = piece; this.flat = flat; this.count = count; this.size = size; this.pile = pile; this.tint = tint; } }
        // middle: a cart's step between the two (else its shelf's wares); behind: a second row on the
        // counter, nearer the trader; leaning: a piece stood on the ground against the stall's front;
        // onSide: one lying on top of what stands by the stall
        struct Trade { public Ware[] counter, shelf, middle, behind; public string side, leaning, onSide; public Color? cloth; }
        static Ware W(string piece, int count, float size, bool flat = false, bool pile = false, Color? tint = null) => new(piece, flat, count, size, pile, tint);

        static readonly Trade[] Trades =
        {
            new() { counter = new[] { W("FarmCrate_Apple", 1, 0f), W("Pumpkin", 2, 0.32f), W("FarmCrate_Carrot", 1, 0f), W("Turnip", 3, 0.14f) },
                    shelf = new[] { W("Apple", 4, 0.09f), W("Tomato", 3, 0.09f), W("Pepper_Red", 3, 0.1f) }, side = "FarmCrate_Carrot" },   // greengrocer
            new() { counter = new[] { W("Bread", 2, 0.3f), W("Croissant", 3, 0.16f), W("Bread", 2, 0.26f) },
                    shelf = new[] { W("Croissant", 3, 0.13f), W("Jar_Large", 2, 0.14f) }, side = "Bag" },                                 // baker (honey on the shelf)
            new() { counter = new[] { W("kolbasa", 2, 0.27f), W("salo", 2, 0.28f), W("kolbasa", 2, 0.25f), W("ChickenLeg", 3, 0.16f) },
                    shelf = new[] { W("eggs", 1, 0.24f), W("Jar_Large", 2, 0.14f) }, side = "Barrel" },                             // sausage rings and salo
            new() { counter = new[] { W("Bottle1", 3, 0.34f), W("Jar_Large", 1, 0.3f), W("Bottle2", 3, 0.3f) },
                    shelf = new[] { W("Mug", 4, 0.11f), W("Potion_1", 3, 0.12f) }, side = "Barrel",
                    middle = new[] { W("kolbasa", 1, 0.2f), W("Bread", 1, 0.24f), W("salo", 1, 0.2f), W("Croissant", 2, 0.14f), W("kolbasa", 1, 0.2f) } },                       // home brew, and his wife's bite to go with it
            new() { counter = new[] { W("Pot_1", 2, 0f), W("Bucket_Wooden_1", 1, 0f), W("Pot_1", 1, 0f) },
                    shelf = new[] { W("Mug", 4, 0.11f), W("CandleStick", 2, 0.15f) }, side = "Crate_Wooden" },                         // potter
            new() { counter = new[] { W("Axe_Bronze", 1, 0.45f, true), W("Sword_Bronze", 1, 0.6f, true), W("Pickaxe_Bronze", 1, 0.5f, true), W("Axe_Bronze", 1, 0.42f, true) },
                    shelf = new[] { W("Chain_Coil", 1, 0.25f), W("CandleStick", 2, 0.15f) }, side = "Crate_Wooden",
                    leaning = "Shield_Wooden", onSide = "Shield_Wooden",   // a shield against the stall, another on the crate
                    cloth = new Color(0.2f, 0.22f, 0.26f) },   // on a dark cloth: bronze on bare boards is lost                   // smith's wares, laid flat
            new() { counter = new[] { W("Fish", 8, 0.3f, pile: true), W("eggs", 1, 0.32f), W("Fish", 2, 0.34f) },
                    behind = new[] { W("Fish", 5, 0.32f, pile: true, tint: new Color(0.32f, 0.46f, 0.36f)), W("Fish", 6, 0.32f, pile: true, tint: new Color(0.95f, 0.7f, 0.35f)) },   // perch and carp nearer him
                    shelf = new[] { W("Mushroom", 4, 0.11f) }, side = "Bucket_Wooden_1" },                                                // fish, eggs, mushrooms
        };

        /// Which trade each stall of the village has: the stalls in the file's order, the trades
        /// shuffled once by the world's seed and handed out in turn.
        static Dictionary<PropJson, int> StallTrades(WorldData w)
        {
            var order = new System.Random(w.Seed);
            var trades = Enumerable.Range(0, Trades.Length).OrderBy(_ => order.Next()).ToArray();
            var map = new Dictionary<PropJson, int>();
            foreach (var p in w.Props)
                if (p.kind is "market stall" or "market cart") map[p] = trades[map.Count % trades.Length];
            return map;
        }

        static int NearestStall(WorldData w, PropJson p, Dictionary<PropJson, int> trades)
        {
            int best = -1, bestD = 9;   // within a few tiles
            foreach (var (s, t) in trades)
            {
                int d = Mathf.Max(Mathf.Abs(s.x - p.x), Mathf.Abs(s.y - p.y)) - Mathf.Max(s.w, s.h);
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        /// Goods laid out on a market stall's counter, and on a cart's upper shelf behind it: rays
        /// from under the awning find them (the model's own meshes, given colliders for the moment).
        /// Each heap's pieces stand side by side, never in one another; on the shelf only what
        /// fits under the awning.
        void Wares(VillageKit kit, Transform stall, int seed, Trade trade)
        {
            var rng = new System.Random(seed);
            var colliders = new List<MeshCollider>();
            foreach (var f in stall.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null && f.sharedMesh.isReadable) colliders.Add(f.gameObject.AddComponent<MeshCollider>());
            Physics.SyncTransforms();
            RaycastHit? Cast(Vector3 from, Vector3 dir, float far)
            {
                RaycastHit? best = null;
                foreach (var hit in Physics.RaycastAll(from, dir, far))
                    if (hit.collider is MeshCollider mc && colliders.Contains(mc) && (best == null || hit.distance < best.Value.distance))
                        best = hit;
                return best;
            }
            // a piece sits right: in nothing of the stall (a post, the shelf over it, the rail behind),
            // and the board under it all along (not half over the edge)
            bool shelf = false;   // the narrow upper shelf: a rail along its back, so only the middle of a piece counts
            bool onStep = false, stepAlongX = false;    // a cart's middle step: nothing hanging over its ends
            bool Sits(Transform t, float board)
            {
                var pb = Bounds(t);
                float keep = shelf ? 0.55f : 0.85f;
                var e = new Vector3(pb.extents.x * keep, Mathf.Max(0.005f, pb.extents.y - 0.015f), pb.extents.z * keep);
                foreach (var c in Physics.OverlapBox(pb.center + Vector3.up * 0.015f, e))
                    if (c is MeshCollider mc && colliders.Contains(mc)) return false;
                var front = stall.forward;   // toward the buyers: nothing over the step's front edge either
                var points = onStep ? (stepAlongX ? new[] { (0f, 0f), (0.8f, 0f), (-0.8f, 0f), (0f, Mathf.Sign(front.z) * 0.8f) }
                                                  : new[] { (0f, 0f), (0f, 0.8f), (0f, -0.8f), (Mathf.Sign(front.x) * 0.8f, 0f) })   // a narrow step: its ends along it, its front
                           : shelf ? new[] { (0f, 0f) } : new[] { (0f, 0f), (0.7f, 0.7f), (-0.7f, 0.7f), (0.7f, -0.7f), (-0.7f, -0.7f) };
                foreach (var (dx, dz) in points)
                {
                    var from = new Vector3(pb.center.x + dx * pb.extents.x, board + 0.03f, pb.center.z + dz * pb.extents.z);
                    if (Cast(from, Vector3.down, 0.06f) is not { } under || Mathf.Abs(under.point.y - board) > 0.025f) return false;
                }
                return true;
            }
            var b = Bounds(stall);
            bool alongX = b.size.x >= b.size.z;
            var axis = alongX ? Vector3.right : Vector3.forward;
            float length = alongX ? b.size.x : b.size.z;
            float scale = stall.lossyScale.x;
            int n = Mathf.Clamp(Mathf.RoundToInt(length * 0.8f / (0.42f * scale)), 3, 6);
            float depth = alongX ? b.size.z : b.size.x;
            var back = -stall.forward;   // away from the buyers: a cart's upper shelf
            float lift = 0f, clothWidth = 0f;
            if (trade.cloth is { } cloth)   // a cloth spread along the counter, the wares on it
            {
                var mid = b.center + back * (-0.1f * depth);
                mid.y = b.min.y + b.size.y * 0.55f;
                if (Cast(mid, Vector3.down, b.size.y * 0.55f) is { } board && board.point.y > b.min.y + 0.3f * scale)
                {
                    var m = new SwampMeshes();
                    var p = m.For(-1);
                    m.Box(p, Vector3.zero, new Vector3(depth * 0.31f, 0.006f, length * 0.39f), Quaternion.identity, cloth);
                    m.Box(p, new Vector3(0f, 0.0005f, 0f), new Vector3(depth * 0.31f - 0.02f, 0.006f, length * 0.39f - 0.02f), Quaternion.identity, cloth * 1.25f);
                    var holder = new GameObject("Cloth").transform;
                    Emit(holder, m, p, "cloth");
                    holder.SetParent(stall, true);
                    holder.SetPositionAndRotation(board.point + Vector3.up * 0.006f, Quaternion.LookRotation(axis));
                    lift = 0.012f;
                    clothWidth = depth * 0.62f;
                }
            }
            float counterY = float.NaN, upperY = float.NaN;   // the boards found, for a cart's middle step
            for (int row = 0; row < 2; row++)
            {
                var wares = row == 0 ? trade.counter : trade.shelf;
                shelf = row == 1;
                int k = 0;
                for (int i = 0; i < n; i++)
                {
                    var from = b.center + axis * (((i + 0.5f) / n - 0.5f) * length * 0.8f) + back * (row == 0 ? -0.1f : 0.32f) * depth;
                    from.y = b.min.y + b.size.y * 0.55f;   // under the awning
                    if (Cast(from, Vector3.down, b.size.y * 0.55f) is not { } top || top.point.y < b.min.y + 0.3f * scale) continue;   // the ground
                    if (row == 1 && top.point.y < b.min.y + 1.05f * scale) continue;   // no shelf above the counter there
                    // the room above: up to the awning or the beam over the shelf
                    float above = Cast(top.point + Vector3.up * 0.02f, Vector3.up, b.size.y) is { } roof ? roof.distance : b.size.y;
                    if (row == 0) counterY = top.point.y; else upperY = top.point.y;
                    var ware = wares[k++ % wares.Length];
                    float room = 0.8f * length / n;
                    float cap = ware.size > 0f ? ware.size * 1.25f : Mathf.Min(room, 0.42f * scale);   // a little larger than life, to read
                    Heap(kit, ware, stall, top.point + Vector3.up * (row == 0 ? lift : 0f), axis, back, room, row == 0 ? depth * 0.35f : 0f, cap, above * 0.8f, rng, Sits,
                         row == 0 ? clothWidth : 0f);
                }
            }
            // a second row on the counter nearer the trader, clear of what lies in front already
            if (trade.behind != null && !float.IsNaN(counterY))
            {
                shelf = false;
                var laid = new List<Bounds>();
                foreach (Transform c in stall)
                    if (c.GetComponentInChildren<Renderer>() != null && c.name != "Cloth" && Bounds(c).max.y > counterY) laid.Add(Bounds(c));
                bool Clear(Transform t, float board)
                {
                    var tb = Bounds(t);
                    tb.Expand(new Vector3(0.03f, 0f, 0.03f));
                    return Sits(t, board) && !laid.Any(l => l.Intersects(tb) && l.min.y > board - 0.05f && l.size.magnitude < 0.9f);
                }
                int k = 0;
                for (int i = 0; i < n; i++)
                {
                    var from = b.center + axis * (((i + 0.5f) / n - 0.5f) * length * 0.8f) + back * 0.3f * depth;
                    from.y = b.min.y + b.size.y * 0.55f;
                    if (Cast(from, Vector3.down, b.size.y * 0.55f) is not { } top || Mathf.Abs(top.point.y - counterY) > 0.03f) continue;
                    float above = Cast(top.point + Vector3.up * 0.02f, Vector3.up, b.size.y) is { } roof ? roof.distance : b.size.y;
                    var ware = trade.behind[k++ % trade.behind.Length];
                    float room = 0.8f * length / n;
                    Heap(kit, ware, stall, top.point, axis, back, room, 0f, ware.size * 1.25f, above * 0.8f, rng, Clear);
                }
            }
            if (trade.leaning != null && kit.Get(trade.leaning) is { } leanPrefab)
                Lean(leanPrefab, stall, b, axis, length, rng, Cast);
            // a cart's middle step, between the counter and the upper shelf: found by looking down from
            // just under the upper shelf, a little way back from the counter's front
            if (!float.IsNaN(counterY) && !float.IsNaN(upperY) && upperY - counterY > 0.25f * scale)
            {
                var wares = trade.middle ?? trade.shelf;
                shelf = true; onStep = true; stepAlongX = alongX;   // under the upper shelf, and nothing hanging over the step's ends
                // where the step itself runs: the cart's shafts make its bounds lopsided
                var found = new List<(float along, float y)>();
                for (int j = 0; j <= 40; j++)
                {
                    float along = (j / 40f - 0.5f) * length;
                    foreach (float d in new[] { 0.12f, 0.18f, 0.24f, 0.06f })
                    {
                        var probe = b.center + axis * along + back * d * depth;
                        probe.y = upperY - 0.04f;
                        if (Cast(probe, Vector3.down, upperY - counterY) is { } hit && hit.point.y > counterY + 0.08f && hit.point.y < upperY - 0.08f)
                        { found.Add((along, hit.point.y)); break; }
                    }
                }
                // the step is the board most of those hits are on (a shaft rising by it is not)
                float lo = float.MaxValue, hi = float.MinValue;
                if (found.Count > 0)
                {
                    float level = found.Select(f => f.y).OrderBy(y => y).ElementAt(found.Count / 2);
                    foreach (var (along, y) in found)
                        if (Mathf.Abs(y - level) < 0.03f) { lo = Mathf.Min(lo, along); hi = Mathf.Max(hi, along); }
                }
                if (hi <= lo) { foreach (var c in colliders) Destroy(c); return; }
                float stepMid = (lo + hi) * 0.5f, stepLength = hi - lo;
                int k = 0, m = Mathf.Clamp(Mathf.RoundToInt(stepLength / (0.3f * scale)), 2, 6);
                for (int i = 0; i < m; i++)
                {
                    // across the step: where its board is, front to back, and the middle of that
                    RaycastHit? step = null;
                    float dLo = float.MaxValue, dHi = float.MinValue;
                    var along = axis * (stepMid + ((i + 0.5f) / m - 0.5f) * stepLength * 0.85f);
                    for (float d = -0.1f; d <= 0.45f; d += 0.025f)
                    {
                        var probe = b.center + along + back * d * depth;
                        probe.y = upperY - 0.04f;
                        if (Cast(probe, Vector3.down, upperY - counterY) is { } hit && hit.point.y > counterY + 0.08f && hit.point.y < upperY - 0.08f)
                        { dLo = Mathf.Min(dLo, d); dHi = Mathf.Max(dHi, d); }
                    }
                    if (dHi >= dLo)
                    {
                        var from = b.center + along + back * ((dLo + dHi) * 0.5f) * depth;
                        from.y = upperY - 0.04f;
                        step = Cast(from, Vector3.down, upperY - counterY);
                    }
                    if (step is not { } top) continue;
                    float above = Cast(top.point + Vector3.up * 0.02f, Vector3.up, b.size.y) is { } roof ? roof.distance : upperY - top.point.y;
                    var ware = wares[k++ % wares.Length];
                    float room = 0.85f * stepLength / m;
                    float cap = ware.size > 0f ? ware.size * 1.25f : Mathf.Min(room, 0.3f * scale);
                    Heap(kit, ware, stall, top.point, axis, back, room, 0f, cap, above * 0.8f, rng, Sits);
                }
            }
            foreach (var c in colliders) Destroy(c);
        }

        /// A piece (a shield) stood on the ground against the stall's front at one end, leaning back on it.
        void Lean(GameObject prefab, Transform stall, Bounds b, Vector3 axis, float length, System.Random rng,
                  System.Func<Vector3, Vector3, float, RaycastHit?> cast)
        {
            var holder = new GameObject(prefab.name + " leaning").transform;
            var piece = Instantiate(prefab, holder, false).transform;
            Battle.HeldItems.Tint(piece.gameObject);
            var front = stall.forward;
            // its face to the buyers: the turn that leaves it thinnest along the front
            Quaternion best = Quaternion.identity;
            float thin = float.MaxValue;
            foreach (var turn in new[] { Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(90f, 0f, 0f) })
            {
                holder.rotation = turn;
                float d = Mathf.Abs(Vector3.Dot(Bounds(holder).size, new Vector3(Mathf.Abs(front.x), Mathf.Abs(front.y), Mathf.Abs(front.z))));
                if (d < thin) { thin = d; best = turn; }
            }
            holder.rotation = Quaternion.AngleAxis(-16f, axis * (Vector3.Dot(Vector3.Cross(axis, Vector3.up), front) > 0f ? 1f : -1f)) * best;   // its top back against the stall
            float size = Bounds(holder).size.y;
            if (size > 1e-3f) holder.localScale = Vector3.one * 0.55f / size;
            // what it leans on: a leg of the stall itself (its awning and a cart's axle reach further
            // out than its legs). A leg is what rays from the buyers' side hit both low and at the
            // height of the shield's top, at the same depth; the shield stands on the middle of it.
            var across = new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z));
            float reach = Vector3.Dot(b.extents, across);
            float side = rng.Next(2) == 0 ? -1f : 1f;
            RaycastHit? Probe(float along, float height)
            {
                var from = b.center + axis * along + front * (reach + 0.3f);
                from.y = b.min.y + height;
                return cast(from, -front, reach * 2f + 0.3f);
            }
            var legs = new List<(float along, float half, RaycastHit hit)>();   // middles of the legs seen from the front
            float runStart = float.NaN, runDepth = 0f;
            RaycastHit runHit = default;
            const float step = 0.02f;
            for (float along = -length * 0.55f; along <= length * 0.55f + step; along += step)
            {
                bool leg = false;
                if (Probe(along, 0.48f) is { } hi && Probe(along, 0.2f) is { } lo
                    && Mathf.Abs(Vector3.Dot(hi.point - lo.point, front)) < 0.04f)
                {
                    float depth = Vector3.Dot(hi.point, front);
                    leg = float.IsNaN(runStart) || Mathf.Abs(depth - runDepth) < 0.03f;
                    if (leg && float.IsNaN(runStart)) { runStart = along; runDepth = depth; runHit = hi; }
                }
                if (!leg && !float.IsNaN(runStart))
                {
                    float width = along - runStart;
                    if (width > 0.05f && width < 0.4f) legs.Add(((runStart + along - step) / 2f, width / 2f, runHit));
                    runStart = float.NaN;
                }
            }
            RaycastHit? rest = null;
            float restAlong = 0f, legHalf = 0f;
            if (legs.Count > 0)
            {
                var pick = legs.OrderByDescending(l => l.along * side).First();   // the end leg on its side
                rest = pick.hit;
                legHalf = pick.half;
                // a little in from it: its handle at the back goes past the leg, its rim rests on it
                restAlong = pick.along - side * 0.13f;
            }
            var foot = b.center + axis * (rest != null ? restAlong : side * length * 0.36f) + front * (reach + 0.02f);
            holder.position = new Vector3(foot.x, b.min.y, foot.z);
            StandOn(holder, b.min.y);
            // back against it: what of the shield is in front of the leg (its rim) just touching it
            var hb = Bounds(holder);
            float wall = rest != null ? Vector3.Dot(rest.Value.point, front) : Vector3.Dot(b.center, front) + reach;
            float backEdge = float.MaxValue;
            if (rest != null)
            {
                float legAlong = Vector3.Dot(b.center + axis * (restAlong + side * 0.13f), axis);
                foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var w = mf.transform.TransformPoint(v);
                        if (w.y > b.min.y + 0.12f && Mathf.Abs(Vector3.Dot(w, axis) - legAlong) < legHalf + 0.01f)
                            backEdge = Mathf.Min(backEdge, Vector3.Dot(w, front));
                    }
                }
            }
            if (backEdge == float.MaxValue) backEdge = Vector3.Dot(hb.center, front) - Vector3.Dot(hb.extents, across);
            holder.position -= front * (backEdge - wall - 0.005f);
            holder.SetParent(stall, true);
        }

        /// One heap of a ware on a counter at `at`: its pieces side by side along the counter (and
        /// in two rows if there's depth for it), as many as fit in `room`, none taller than `high`;
        /// or, a pile, one over another. A piece that doesn't sit right (`sits`) is left out.
        void Heap(VillageKit kit, Ware ware, Transform stall, Vector3 at, Vector3 axis, Vector3 back, float room, float deep,
                  float cap, float high, System.Random rng, System.Func<Transform, float, bool> sits, float within = 0f)
        {
            var pieces = new List<(Transform t, Vector3 size)>();
            for (int c = 0; c < ware.count; c++)
            {
                var holder = ware.piece switch
                {
                    "salo" => Salo(rng),
                    "kolbasa" => Kolbasa(rng),
                    "eggs" => EggBox(rng),
                    _ => PieceOf(kit, ware.piece, ware.flat),
                };
                if (holder == null) return;
                if (ware.piece.EndsWith("_Bronze")) Steel(holder.gameObject);   // a smith's wares: steel
                if (ware.tint is { } tint)   // another fish, another colour
                    foreach (var r in holder.GetComponentsInChildren<Renderer>())
                        foreach (var m in r.materials)
                            if (m.HasProperty(SteelColorId)) m.SetColor(SteelColorId, m.GetColor(SteelColorId) * tint);
                holder.SetParent(stall, true);
                // long tools along the counter, not across it into the rail; the rest a little askew or turned
                // flat tools on a deep counter lie across it, side by side like a smith lays them out
                bool crosswise = ware.flat && deep > 0.15f;
                float yaw = ware.flat ? (crosswise ? 90f : 0f) + (float)rng.NextDouble() * 12f - 6f : (float)rng.NextDouble() * 50f - 25f + 90f * rng.Next(2);
                if (ware.pile) yaw = (float)rng.NextDouble() * 360f;
                holder.rotation = Quaternion.LookRotation(axis) * Quaternion.Euler(0f, yaw, 0f);
                var sz = Bounds(holder).size;
                var flatAxis = new Vector3(Mathf.Abs(axis.x), 0f, Mathf.Abs(axis.z));
                if (crosswise && Vector3.Dot(sz, flatAxis) > Vector3.Dot(sz, Vector3.one - flatAxis - Vector3.up))   // its length still along the counter: turn it
                {
                    holder.rotation = Quaternion.AngleAxis(90f, Vector3.up) * holder.rotation;
                    sz = Bounds(holder).size;
                }
                if (crosswise) cap = Mathf.Min(cap, deep * 1.5f);   // no longer than the counter is deep
                float fit = Mathf.Min(cap / Mathf.Max(0.01f, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z))), high / Mathf.Max(0.01f, sz.y));
                holder.localScale = Vector3.one * Mathf.Min(1f, fit) / stall.lossyScale.x;
                if (crosswise && within > 0f)   // all of it on the cloth: no longer than the cloth is wide
                {
                    var crossAxis = Vector3.one - flatAxis - Vector3.up;
                    float cross = Vector3.Dot(Bounds(holder).size, crossAxis);
                    if (cross > within * 0.85f) holder.localScale *= within * 0.85f / cross;
                }
                pieces.Add((holder, Bounds(holder).size));
            }
            if (ware.pile)
            {
                // a heap: the first few on the board in a ring, the rest on top of them, each a little higher
                float spread = Mathf.Min(room, 0.4f) * 0.3f;
                for (int c = 0; c < pieces.Count; c++)
                {
                    var (t, sz) = pieces[c];
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = spread * (c < 4 ? 1f : 0.45f) * (0.6f + 0.4f * (float)rng.NextDouble());
                    t.position = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    StandOn(t, at.y + (c < 4 ? 0f : sz.y * 0.55f * (1 + (c - 4) / 3)));
                    if (c < 4 && !sits(t, at.y)) Destroy(t.gameObject);
                }
                return;
            }
            float step = 0f;
            bool flatAcross = ware.flat && deep > 0.15f;   // then only their width along the counter counts
            foreach (var (_, sz) in pieces)
                step = Mathf.Max(step, (flatAcross ? Mathf.Abs(Vector3.Dot(sz, new Vector3(Mathf.Abs(axis.x), 0f, Mathf.Abs(axis.z)))) * 1.3f : Mathf.Max(sz.x, sz.z) * 1.08f));
            int across = Mathf.Max(1, Mathf.FloorToInt(room / step));
            int rows = deep > step && !flatAcross ? 2 : 1;   // tools across the counter: one row, on the cloth's middle
            for (int c = 0; c < pieces.Count; c++)
            {
                var (t, _) = pieces[c];
                if (c >= across * rows) { Destroy(t.gameObject); continue; }   // no room: fewer of them
                int col = c % across, line = c / across;
                int inRow = Mathf.Min(across, pieces.Count - line * across);
                var place = at + axis * ((col - (inRow - 1) / 2f) * step)
                               + back * (rows == 2 ? (line - 0.5f) * step : 0f);
                t.position = place;
                var mid = Bounds(t).center;   // a sword's pivot is at its hilt: put its middle on the place
                t.position += new Vector3(place.x - mid.x, 0f, place.z - mid.z);
                StandOn(t, at.y);
                if (!sits(t, at.y)) Destroy(t.gameObject);
            }
        }

        static readonly Dictionary<Material, Material> steeled = new();
        static readonly int SteelColorId = Shader.PropertyToID("_BaseColor");

        // Play starts without reloading the code: the copies made last time are gone by now
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetSteel() => steeled.Clear();

        /// The props kit's tools are bronze; a village smith forges iron and steel: its bright metal
        /// goes steel grey, the darker bronze fittings dark iron (the wood and leather stay).
        static void Steel(GameObject item)
        {
            foreach (var r in item.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty(SteelColorId)) continue;
                    if (!steeled.TryGetValue(m, out var s))
                    {
                        var c = m.GetColor(SteelColorId);
                        Color? to = c.r > 0.8f && c.g > 0.45f && c.g < 0.62f && c.b < 0.25f ? new Color(0.6f, 0.62f, 0.65f)    // the blade, the head
                                  : c.r > 0.66f && c.r < 0.76f && c.g > 0.42f && c.g < 0.52f && c.b < 0.24f ? new Color(0.36f, 0.36f, 0.38f)   // the guard, the fittings
                                  : null;
                        s = null;
                        if (to is { } col)
                        {
                            s = new Material(m) { name = m.name + " steel" };
                            s.SetColor(SteelColorId, col);
                            if (s.HasProperty("_Smoothness")) s.SetFloat("_Smoothness", 0.55f);
                            if (s.HasProperty("_Metallic")) s.SetFloat("_Metallic", 0.6f);
                        }
                        steeled[m] = s;
                    }
                    if (s != null) { mats[i] = s; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        Transform PieceOf(VillageKit kit, string name, bool lying)
        {
            var prefab = kit.Get(name);
            if (prefab == null) return null;
            var holder = new GameObject(name).transform;
            var piece = Instantiate(prefab, holder, false).transform;
            Battle.HeldItems.Tint(piece.gameObject);
            if (lying)   // laid flat: whichever turn leaves it lowest (the kits' models stand various ways)
            {
                var start = piece.localRotation;
                Quaternion best = start;
                float low = float.MaxValue;
                foreach (var turn in new[] { Quaternion.identity, Quaternion.Euler(90f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f) })
                {
                    piece.localRotation = turn * start;
                    float h = Bounds(holder).size.y;
                    if (h < low - 0.001f) { low = h; best = piece.localRotation; }
                }
                piece.localRotation = best;
            }
            return holder;
        }

        /// A ring of home-made sausage lying flat: a thick dark horseshoe, its two ends tied with twine.
        Transform Kolbasa(System.Random rng)
        {
            var holder = new GameObject("Kolbasa").transform;
            var m = new SwampMeshes();
            var p = m.For(-1);
            float R = 0.085f, r = 0.022f;
            var skin = Color.Lerp(new Color(0.42f, 0.16f, 0.11f), new Color(0.55f, 0.27f, 0.16f), (float)rng.NextDouble());
            const int parts = 12;
            float gap = 0.5f;   // radians left open between the ends
            Vector3 At(int k) { float a = gap / 2f + (Mathf.PI * 2f - gap) * k / parts; return new Vector3(Mathf.Cos(a) * R, r, Mathf.Sin(a) * R); }
            for (int k = 0; k < parts; k++)
                m.Log(p, At(k), At(k + 1), r, skin, skin * 0.85f);
            var twine = new Color(0.82f, 0.74f, 0.55f);
            m.Log(p, At(0), At(parts), 0.006f, twine, twine);
            Emit(holder, m, p, "kolbasa");
            return holder;
        }

        /// A little wooden box of eggs bedded in straw.
        Transform EggBox(System.Random rng)
        {
            var holder = new GameObject("Eggs").transform;
            var m = new SwampMeshes();
            var p = m.For(-1);
            float l = 0.3f, w = 0.2f, h = 0.07f, t = 0.012f;
            var wood = new Color(0.58f, 0.42f, 0.26f);
            m.Box(p, new Vector3(0f, t / 2f, 0f), new Vector3(l / 2f, t / 2f, w / 2f), Quaternion.identity, wood * 0.9f);
            m.Box(p, new Vector3(0f, h / 2f, w / 2f - t / 2f), new Vector3(l / 2f, h / 2f, t / 2f), Quaternion.identity, wood);
            m.Box(p, new Vector3(0f, h / 2f, -w / 2f + t / 2f), new Vector3(l / 2f, h / 2f, t / 2f), Quaternion.identity, wood);
            m.Box(p, new Vector3(l / 2f - t / 2f, h / 2f, 0f), new Vector3(t / 2f, h / 2f, w / 2f), Quaternion.identity, wood * 0.95f);
            m.Box(p, new Vector3(-l / 2f + t / 2f, h / 2f, 0f), new Vector3(t / 2f, h / 2f, w / 2f), Quaternion.identity, wood * 0.95f);
            float straw = h * 0.55f;
            m.Box(p, new Vector3(0f, straw / 2f, 0f), new Vector3(l / 2f - t, straw / 2f, w / 2f - t), Quaternion.identity, new Color(0.86f, 0.74f, 0.42f));
            for (int i = 0; i < 4; i++)   // a few wisps sticking out
                m.Box(p, new Vector3(((float)rng.NextDouble() - 0.5f) * l * 0.7f, straw + 0.003f, ((float)rng.NextDouble() - 0.5f) * w * 0.6f),
                      new Vector3(0.03f, 0.002f, 0.004f), Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f), new Color(0.9f, 0.8f, 0.5f));
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                {
                    if (rng.NextDouble() < 0.12) continue;   // one already sold
                    var shell = rng.NextDouble() < 0.4 ? new Color(0.96f, 0.94f, 0.88f) : new Color(0.88f, 0.72f, 0.54f);
                    var c = new Vector3((i - 1f) * 0.085f + ((float)rng.NextDouble() - 0.5f) * 0.01f, straw + 0.012f, (j - 0.5f) * 0.075f);
                    m.Egg(p, c, new Vector3(0.03f, 0.04f, 0.03f), shell);
                }
            Emit(holder, m, p, "eggs");
            return holder;
        }

        /// A slab of salo: white fat with a pink streak of meat through it and a brown rind on top.
        Transform Salo(System.Random rng)
        {
            var holder = new GameObject("Salo").transform;
            var m = new SwampMeshes();
            var p = m.For(-1);
            float l = 0.24f, w = 0.13f, h = 0.09f;
            var fat = new Color(0.95f, 0.92f, 0.86f);
            m.Box(p, new Vector3(0f, h * 0.5f, 0f), new Vector3(l / 2f, h / 2f, w / 2f), Quaternion.identity, fat);
            m.Box(p, new Vector3(0f, h * 0.42f, 0f), new Vector3(l / 2f + 0.002f, h * 0.09f, w / 2f + 0.002f), Quaternion.identity, new Color(0.86f, 0.55f, 0.52f));
            m.Box(p, new Vector3(0f, h + 0.006f, 0f), new Vector3(l / 2f, 0.007f, w / 2f), Quaternion.identity, new Color(0.62f, 0.42f, 0.24f));
            if (rng.NextDouble() < 0.5)   // salted: a dusting of salt and pepper on the cut
                m.Box(p, new Vector3(l / 2f + 0.003f, h * 0.5f, 0f), new Vector3(0.002f, h / 2f, w / 2f), Quaternion.identity, new Color(0.9f, 0.9f, 0.88f));
            Emit(holder, m, p, "salo");
            return holder;
        }

        /// A small thing lying on top of a table: `roll` 90 lays a tool on its side.
        static Material quench;

        /// Water to the brim of a barrel: a dark still disc over its lid, a little inside its staves.
        static void WaterIn(Transform barrel)
        {
            var b = Bounds(barrel);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.name = "Water";
            disc.transform.SetParent(barrel, true);
            disc.transform.position = new Vector3(b.center.x, b.max.y - 0.012f, b.center.z);   // a finger below the staves' rim
            disc.transform.localScale = Vector3.one;
            disc.transform.localScale = new Vector3(b.size.x * 0.7f / barrel.lossyScale.x, 0.004f / barrel.lossyScale.y, b.size.z * 0.7f / barrel.lossyScale.z);
            if (quench == null)
            {
                quench = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Quench water" };
                quench.SetColor("_BaseColor", new Color(0.2f, 0.3f, 0.33f));
                quench.SetFloat("_Smoothness", 0.92f);
            }
            disc.GetComponent<Renderer>().sharedMaterial = quench;
        }

        void OnTop(VillageKit kit, string name, Transform table, Transform parent, Vector3 look, float roll)
        {
            var prefab = kit.Get(name);
            if (prefab == null) return;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(table.position, Quaternion.LookRotation(look) * Quaternion.Euler(0f, 30f, roll));
            Battle.HeldItems.Tint(Instantiate(prefab, holder, false));
            if (name.EndsWith("_Bronze")) Steel(holder.gameObject);   // the smithy's own tools are steel too
            float big = Bounds(holder).size.magnitude;   // a tool for the village's people, not for a giant
            if (big > 0.75f) holder.localScale *= 0.75f / big;
            float top = Bounds(table).max.y;
            // one standing on its point (rolled) is driven into the board a little, as if struck there
            float sink = Mathf.Abs(roll) > 1f ? 0.05f : 0f;
            holder.position += Vector3.up * (top - Bounds(holder).min.y - sink);
        }

        Transform Villager(Transform parent, string kind, string name, Vector3 at, Vector3 look, int seed, string role = null)
        {
            var entry = FolkEntry(role, out var style, out int nth) ?? (people != null ? people.For(kind) ?? people.For("villager") : null);
            if (entry == null) return null;
            var person = Instantiate(entry.model, parent, false).transform;
            person.name = name;
            Battle.UnitModels.Dress(person, entry, seed);
            person.SetPositionAndRotation(at, Quaternion.LookRotation(look) * person.localRotation);
            person.localScale *= peopleScale;
            Battle.UnitModels.KeepProps(person, entry.props);
            if (!person.TryGetComponent<Animator>(out var animator)) animator = person.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = entry.controller;
            animator.applyRootMotion = false;
            animator.Rebind();
            animator.Update(Hash01(seed % 9973, seed / 9973 % 9973) * 2f);   // not everyone breathes in step
            Accessorize(person, entry);
            if (style != null)
            {
                DressFolk(person, style, nth, look);
                PutToWork(person, style.work, look, seed);
            }
            return person;
        }

        // ---------- an orchard's trees ----------

        /// A fruit tree: one of the forest's broadleaf trees, smaller, its crown hung with apples.
        bool FruitTree(Transform parent, Vector3 at, int seed)
        {
            if (people == null || people.nature == null) return false;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            // placed as the forest's trees are (their leaves take the kit's tint), smaller and a little squat
            var go0 = people.nature.Place(PropKind.Tree, parent.InverseTransformPoint(at), seed, parent, 0.75f);
            if (go0 == null) return false;
            var tree = go0.transform;
            tree.name = "Fruit tree";
            tree.localScale = Vector3.Scale(tree.localScale, new Vector3(1.1f + 0.15f * R(), 1f, 1.1f + 0.15f * R()));
            var box = Bounds(tree);
            // the crown: the upper part of the tree; apples on its skin, more on the sunny top and sides
            var crown = new Bounds(new Vector3(box.center.x, box.min.y + box.size.y * 0.68f, box.center.z),
                                   new Vector3(box.size.x * 0.86f, box.size.y * 0.5f, box.size.z * 0.86f));
            var apples = new List<Vector3>();
            int n = 14 + rng.Next(10);
            var leaves = LeafPoints(tree, crown.center.y - crown.extents.y);
            for (int i = 0; i < n; i++)
            {
                var d = new Vector3(R() * 2f - 1f, R() * 1.6f - 0.6f, R() * 2f - 1f).normalized;
                if (leaves.Count == 0)
                {
                    apples.Add(crown.center + Vector3.Scale(d, crown.extents) - tree.position);
                    continue;
                }
                // the leaf farthest out that way, of a handful: on the crown's skin, never in a gap
                Vector3 best = leaves[rng.Next(leaves.Count)];
                float bestOut = float.MinValue;
                for (int k = 0; k < 24; k++)
                {
                    var p = leaves[rng.Next(leaves.Count)];
                    float o = Vector3.Dot(Vector3.Scale(p - crown.center, new Vector3(1f / crown.extents.x, 1f / crown.extents.y, 1f / crown.extents.z)), d);
                    if (o > bestOut) { bestOut = o; best = p; }
                }
                // a little in among the leaves, so it hangs from them rather than sits on them
                apples.Add(Vector3.MoveTowards(best, crown.center, 0.06f) - tree.position);
            }
            var atlas = new ColorAtlas();
            var red = R() < 0.7f;   // a red apple tree, or a yellow one now and then
            var go = new GameObject("Apples");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(tree.position, Quaternion.identity);
            go.AddComponent<MeshFilter>().sharedMesh = Own(PropMesher.BuildFruit(apples, red ? new Color(0.72f, 0.16f, 0.1f) : new Color(0.82f, 0.68f, 0.2f), seed, atlas));
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return true;
        }

        // ---------- a wagon's load ----------

        /// Lay a load on a wagon's bed. The bed is the widest floor of the wagon's own shape (its
        /// upward faces in the lower part, the level with the most area; the model must be readable).
        void Cargo(VillageKit kit, string load, Transform wagon, int seed)
        {
            var box = Bounds(wagon);
            float low = box.min.y + box.size.y * 0.15f, high = box.min.y + box.size.y * 0.65f;
            var tris = new List<(float y, float area, Vector3 a, Vector3 b, Vector3 c)>();
            foreach (var mf in wagon.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh;
                if (m == null || !m.isReadable) continue;
                var v = m.vertices; var t = m.triangles; var tr = mf.transform;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = tr.TransformPoint(v[t[i]]), b = tr.TransformPoint(v[t[i + 1]]), c = tr.TransformPoint(v[t[i + 2]]);
                    var n = Vector3.Cross(b - a, c - a);
                    float area = n.magnitude / 2f;
                    if (area < 1e-5f || n.normalized.y < 0.9f) continue;
                    float y = (a.y + b.y + c.y) / 3f;
                    if (y > low && y < high) tris.Add((y, area, a, b, c));
                }
            }
            if (tris.Count == 0) return;
            float bed = tris.GroupBy(x => Mathf.Round(x.y * 25f)).OrderByDescending(g => g.Sum(x => x.area)).First().Key / 25f;
            var inv = Quaternion.Inverse(wagon.rotation);
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, top = bed;
            foreach (var x in tris)
            {
                if (Mathf.Abs(x.y - bed) > 0.05f) continue;
                top = Mathf.Max(top, x.y);
                foreach (var q in new[] { x.a, x.b, x.c })
                {
                    var l = inv * (q - wagon.position);
                    x0 = Mathf.Min(x0, l.x); x1 = Mathf.Max(x1, l.x); z0 = Mathf.Min(z0, l.z); z1 = Mathf.Max(z1, l.z);
                }
            }
            bed = top;
            // keep off the side boards
            float width = Mathf.Max(0.3f, (x1 - x0) * 0.86f), length = Mathf.Max(0.5f, (z1 - z0) * 0.9f);
            var centre = wagon.position + wagon.rotation * new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            centre.y = bed;

            // feeling down from above: the wagon's own floor under a point, not a wheel, a side board or a gap
            List<MeshCollider> feel = null;   // made at the first feel (only loads of pieces need it)
            bool Floor(Vector3 p) => FloorAt(p) != null;
            RaycastHit? FloorAt(Vector3 p)
            {
                if (feel == null)
                {
                    feel = new List<MeshCollider>();
                    foreach (var mf in wagon.GetComponentsInChildren<MeshFilter>())
                        if (mf.sharedMesh != null && !IsLoad(mf.transform))
                        { var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; feel.Add(c); }
                    Physics.SyncTransforms();
                }
                foreach (var h in Physics.RaycastAll(new Vector3(p.x, box.max.y + 0.5f, p.z), Vector3.down, box.size.y + 1f).OrderBy(h => h.distance))
                {
                    if (!feel.Contains(h.collider as MeshCollider)) continue;
                    // the floor slopes with the wagon (it rests on its shafts); the side boards' tops
                    // and the wheels stand higher than any of it
                    return h.normal.y > 0.8f && h.point.y < box.min.y + box.size.y * 0.6f ? h : null;
                }
                return null;
            }
            bool IsLoad(Transform t)   // a piece of the load (under the "Load ..." holder), not the wagon
            {
                for (; t != null && t != wagon; t = t.parent) if (t.name.StartsWith("Load ")) return true;
                return false;
            }
            bool OnBed(Vector3 p)   // the boards have gaps: a little either way will do
            {
                foreach (var (ex, ez) in new[] { (0f, 0f), (0.05f, 0f), (-0.05f, 0f), (0f, 0.05f), (0f, -0.05f) })
                    if (Floor(new Vector3(p.x + ex, 0f, p.z + ez))) return true;
                return false;
            }
            var holder = new GameObject($"Load {load}").transform;
            holder.SetParent(wagon, true);
            holder.SetPositionAndRotation(centre, wagon.rotation);
            var rng = new System.Random(seed);
            if (load == "hay")
            {
                Sheaves(holder, width, length, rng, at =>
                {
                    foreach (var (ex, ez) in new[] { (0f, 0f), (0.05f, 0f), (-0.05f, 0f), (0f, 0.05f), (0f, -0.05f), (0.1f, 0.1f), (-0.1f, -0.1f) })
                        if (FloorAt(new Vector3(at.x + ex, 0f, at.z + ez)) is { } hit) return hit.point.y;
                    return null;
                });
                if (feel != null) foreach (var c in feel) Destroy(c);
                return;
            }
            var row = kit.LoadFor(load);
            if (row == null || string.IsNullOrEmpty(row.pieces)) return;
            var names = row.pieces.Split(',').Select(s => s.Trim()).Where(s => kit.Get(s) != null).ToArray();
            if (names.Length == 0) return;
            // two across, as many along as fit; a few gaps, so it is not packed like a shop
            float cell = width / 2f;
            int along = Mathf.Max(1, Mathf.FloorToInt(length / cell));
            int k = 0;
            for (int i = 0; i < along; i++)
                for (int side = 0; side < 2; side++)
                {
                    if (rng.NextDouble() < 0.2) continue;
                    var piece = Instantiate(kit.Get(names[k++ % names.Length]), holder, false).transform;
                    Battle.HeldItems.Tint(piece.gameObject);
                    piece.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 30f - 15f + (rng.Next(2) == 0 ? 0f : 90f), 0f);
                    var size = Bounds(piece).size;
                    float fit = Mathf.Min(1f, cell * 0.92f / Mathf.Max(0.01f, Mathf.Max(size.x, size.z)));
                    piece.localScale *= fit;   // the sack's own model comes at x100: keep it
                    piece.localPosition = new Vector3((side - 0.5f) * cell, 0f, (i + 0.5f) / along * length - length / 2f);
                    StandOn(piece, bed);
                    // lying on the floor where it is, tilted with it
                    if (FloorAt(Bounds(piece).center) is { } under)
                    {
                        piece.rotation = Quaternion.FromToRotation(Vector3.up, under.normal) * piece.rotation;
                        StandOn(piece, under.point.y);
                    }
                    // all of it over the wagon's bed (a narrow end by the wheel would leave it in the wheel)
                    bool over = true;
                    for (int go = 0; go < (load == "sacks" ? 4 : 1); go++)
                    {
                    if (go > 0)   // a sack gives: nearer the middle, squeezed a little smaller
                    {
                        piece.localPosition = Vector3.Scale(piece.localPosition, new Vector3(0.8f, 1f, 0.88f));
                        piece.localScale *= 0.93f;
                        StandOn(piece, FloorAt(Bounds(piece).center) is { } below ? below.point.y : bed);
                    }
                    var pb = Bounds(piece);
                    over = true;
                    foreach (var (dx, dz) in new[] { (0f, 0f), (0.32f, 0.32f), (-0.32f, 0.32f), (0.32f, -0.32f), (-0.32f, -0.32f) })
                        if (!OnBed(new Vector3(pb.center.x + dx * pb.size.x, 0f, pb.center.z + dz * pb.size.z))) { over = false; break; }
                    if (over) break;
                    }
                    if (!over) DestroyImmediate(piece.gameObject);
                }
            if (feel != null) foreach (var c in feel) Destroy(c);
        }

        /// Small things people set down by hand: never quite square to the wall.
        static bool Loose(string kind) => kind is "bucket" or "barrel" or "apple barrel" or "crate" or "carrot crate"
                                          or "apple crate" or "sack";

        /// A little turned and a little off the middle of its tile, each its own way (seeded: the same every time).
        void Unsquare(Transform thing, int seed)
        {
            var rng = new System.Random(seed ^ 0x5bd1e995);
            float R() => (float)rng.NextDouble() * 2f - 1f;
            thing.Rotate(0f, R() * 28f, 0f, Space.World);
            var shift = new Vector3(R(), 0f, R()) * 0.18f;
            thing.position += shift;
            StandOn(thing, GroundAt(thing.position));
        }

        // ---------- where the hero starts (the Inspector's «Старт») ----------

        static readonly Dictionary<StartPlace, string> StartBiomes = new()
        {
            [StartPlace.Деревня] = "village", [StartPlace.Луг] = "meadow", [StartPlace.Лес] = "forest",
            [StartPlace.Озеро] = "lake", [StartPlace.Холмы] = "hills", [StartPlace.Болото] = "swamp",
            [StartPlace.Башня] = "tower", [StartPlace.Руины] = "ruins",
        };

        /// The tile the hero starts on: the world file's own start, or the free tile nearest the middle
        /// of the chosen biome's startNumber-th region (by id; round when there are fewer).
        public Vector2Int StartTile()
        {
            var w = World;
            if (startIn == StartPlace.КакВФайлеМира || !StartBiomes.TryGetValue(startIn, out var biome)) return w.Spawn;
            var regions = w.Regions.Where(r => r.Biome == biome).OrderBy(r => r.Id).ToList();
            if (regions.Count == 0)
            {
                Debug.LogWarning($"[Wayfarer] start: no {biome} on this map, starting where the world file says");
                return w.Spawn;
            }
            var region = regions[(startNumber - 1) % regions.Count];
            Debug.Log($"[Wayfarer] start: {biome} {(startNumber - 1) % regions.Count + 1} of {regions.Count} ({region.NameRu})");
            return FootingIn(region.Id) ?? w.Spawn;
        }

        /// A tile of the region one can stand on, outward from its middle ring by ring.
        public Vector2Int? FootingIn(int regionId)
        {
            var w = World;
            if (regionId < 0 || regionId >= w.Regions.Count) return null;
            var region = w.Regions[regionId];
            var c = region.Center;
            for (int k = 0; k < 60; k++)
            for (int dy = -k; dy <= k; dy++)
            for (int dx = -k; dx <= k; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != k) continue;
                int x = c.x + dx, y = c.y + dy;
                if (!w.InBounds(x, y) || w.RegionAt(x, y) != region.Id || !OnFoot(x, y)) continue;
                return new Vector2Int(x, y);
            }
            return null;
        }

        // ---------- beasts that walk about (View/Roamer.cs) ----------

        /// How far a yard's beast wanders from where it stands (metres) and how fast it walks.
        static (float range, float speed) Roaming(string kind) => kind switch
        {
            "cow" or "bull" => (1.8f, 0.45f),
            "horse" or "donkey" => (1.2f, 0.55f),
            "dog" => (3f, 1f),
            _ => (0f, 0f),
        };

        /// A couple of dogs about the village's streets round the green: for the eye only, like the
        /// hens (the world file's own dog keeps to the cowherd).
        void StreetDogs(Transform parent)
        {
            if (people == null || streetDogs <= 0) return;
            var w = World;
            var rng = new System.Random(w.Seed * 31 + 17);
            for (int i = 0, attempt = 0; i < streetDogs && attempt < 200; attempt++)
            {
                int x = w.Spawn.x + rng.Next(-8, 9), y = w.Spawn.y + rng.Next(-8, 9);
                if (!OnFoot(x, y) || w.MaterialAt(x, y).Name != "dirt") continue;   // on the street, not in a yard
                PlaceAnimal(parent, rng.Next(2) == 0 ? "husky" : "shiba", x, y, rng, roam: 7f, roamSpeed: 1.1f);
                i++;
            }
        }

        /// The tile one can stand on nearest to (x, y), ring by ring outward (for travel by the map).
        public Vector2Int? NearestFooting(int x, int y)
        {
            var w = World;
            for (int k = 0; k < 40; k++)
            for (int dy = -k; dy <= k; dy++)
            for (int dx = -k; dx <= k; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != k) continue;
                if (w.InBounds(x + dx, y + dy) && OnFoot(x + dx, y + dy)) return new Vector2Int(x + dx, y + dy);
            }
            return null;
        }

        // ---------- small birds (View/Critter.cs) ----------

        /// May a walking bird be on this tile: walkable, not water nor a doorway.
        bool OnFoot(int x, int y)
        {
            var w = World;
            if (!w.IsWalkable(x, y)) return false;
            var m = w.MaterialAt(x, y).Name;
            return m != "water" && m != "door" && m != "boards";
        }

        bool OnWater(int x, int y) => World.InBounds(x, y) && World.MaterialAt(x, y).Name == "water";

        Vector2Int TileOf(Vector3 world) => new(Mathf.FloorToInt(world.x), Mathf.FloorToInt(World.Height - world.z));

        /// A kit bird at a point: walking about there, or swimming.
        void Bird(Transform parent, VillageKit kit, string name, Vector3 at, bool swims, int seed, System.Random rng)
        {
            var prefab = kit.Get(name);
            if (prefab == null) return;
            var holder = new GameObject($"Bird {name}").transform;
            holder.SetParent(parent, false);
            var critter = holder.gameObject.AddComponent<Critter>();
            critter.swims = swims;
            critter.speed = swims ? 0.3f : 0.45f;
            critter.range = swims ? 6f : 2.5f;
            // the tilt goes on a pivot of its own: the model keeps the turn its file came with
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(holder, false);
            var model = Instantiate(prefab, pivot, false);
            if (swims)
            {
                // sitting in the water (WorldView.BuildWater: the surface is the bed's height less
                // 0.07), its feet taken off and sunk till the cut is a little under the surface
                float sink = NoFeet(model.transform, holder) + 0.02f;
                critter.may = p => { var t = TileOf(p); return OnWater(t.x, t.y); };
                critter.height = p => { var t = TileOf(p); return World.ElevationAt(t.x, t.y) - 0.07f - sink; };
            }
            else
            {
                critter.may = p => { var t = TileOf(p); return OnFoot(t.x, t.y); };
                critter.height = GroundAt;
            }
            at.y = critter.height(at);
            holder.SetPositionAndRotation(at, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            critter.Begin(pivot, seed);
        }

        readonly Dictionary<Mesh, Mesh> footless = new();   // one cut copy per model (Own: gone with the world)

        /// A swimming bird's legs and feet taken off its mesh: the clear water would show them
        /// dangling under it. Where the legs are pieces of their own (not stitched to the body)
        /// every small piece that stays low goes; and every triangle with its middle below the
        /// cut (a third up), for a bird made all in one piece. Returns the cut's height over the
        /// holder, to sink the bird by.
        float NoFeet(Transform model, Transform holder)
        {
            var filters = model.GetComponentsInChildren<MeshFilter>();
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var f in filters)
            {
                var toHolder = holder.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices)
                {
                    float y = toHolder.MultiplyPoint3x4(v).y;
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                }
            }
            if (lo > hi) return 0.06f;   // a mesh that can't be read (Read/Write off in its import): left whole
            float low = lo + (hi - lo) * 0.35f, cut = lo + (hi - lo) * 0.3f;
            foreach (var f in filters)
            {
                var src = f.sharedMesh;
                if (!footless.TryGetValue(src, out var mesh) || mesh == null)
                {
                    var toHolder = holder.worldToLocalMatrix * f.transform.localToWorldMatrix;
                    var verts = src.vertices;
                    // the pieces: vertices joined by triangles, and those at one place (split for flat shading)
                    var parent = new int[verts.Length];
                    for (int i = 0; i < parent.Length; i++) parent[i] = i;
                    int Root(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
                    void Join(int a, int b) { a = Root(a); b = Root(b); if (a != b) parent[a] = b; }
                    var at = new Dictionary<Vector3Int, int>();
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var key = Vector3Int.RoundToInt(verts[i] * 10000f);
                        if (at.TryGetValue(key, out var other)) Join(i, other); else at[key] = i;
                    }
                    for (int sm = 0; sm < src.subMeshCount; sm++)
                    {
                        var tris = src.GetTriangles(sm);
                        for (int t = 0; t < tris.Length; t += 3) { Join(tris[t], tris[t + 1]); Join(tris[t], tris[t + 2]); }
                    }
                    var top = new Dictionary<int, float>();
                    var size = new Dictionary<int, int>();
                    for (int i = 0; i < verts.Length; i++)
                    {
                        int r = Root(i);
                        float y = toHolder.MultiplyPoint3x4(verts[i]).y;
                        top[r] = top.TryGetValue(r, out var tp) ? Mathf.Max(tp, y) : y;
                        size[r] = size.TryGetValue(r, out var n) ? n + 1 : 1;
                    }
                    var gone = new bool[verts.Length];
                    var heights = new float[verts.Length];
                    for (int i = 0; i < verts.Length; i++) heights[i] = toHolder.MultiplyPoint3x4(verts[i]).y;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        int r = Root(i);
                        gone[i] = top[r] < low && size[r] < verts.Length / 6;
                    }
                    mesh = Instantiate(src);
                    mesh.name = src.name + " (swimming)";
                    for (int sm = 0; sm < src.subMeshCount; sm++)
                    {
                        var tris = src.GetTriangles(sm);
                        var kept = new List<int>(tris.Length);
                        for (int t = 0; t < tris.Length; t += 3)
                            if (!gone[tris[t]] && (heights[tris[t]] + heights[tris[t + 1]] + heights[tris[t + 2]]) / 3f >= cut)
                                kept.AddRange(new[] { tris[t], tris[t + 1], tris[t + 2] });
                        mesh.SetTriangles(kept, sm);
                    }
                    footless[src] = Own(mesh);
                }
                f.sharedMesh = mesh;
            }
            return cut;
        }

        /// The village's pond: ducks on it, geese about its shore. Its water is the village's own
        /// (water tiles in a village region); none: nothing.
        void Pond(Transform parent, VillageKit kit)
        {
            var w = World;
            var water = new List<Vector2Int>();
            var shoreTiles = new List<Vector2Int>();
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int r = w.RegionAt(x, y);
                if (r < 0 || r >= w.Regions.Count || w.Regions[r].Biome != "village") continue;
                if (OnWater(x, y))
                {
                    // not right against the bank: room to swim
                    if (OnWater(x - 1, y) && OnWater(x + 1, y) && OnWater(x, y - 1) && OnWater(x, y + 1)) water.Add(new(x, y));
                }
                else if (OnFoot(x, y) && (OnWater(x - 2, y) || OnWater(x + 2, y) || OnWater(x, y - 2) || OnWater(x, y + 2)))
                    shoreTiles.Add(new(x, y));
            }
            var rng = new System.Random(w.Seed * 6151 + 17);
            void Put(List<Vector2Int> tiles, string names, int count, bool swims)
            {
                if (tiles.Count == 0 || string.IsNullOrEmpty(names)) return;
                var list = names.Split(',');
                var taken = new List<Vector2Int>();
                for (int i = 0; i < count; i++)
                {
                    var t = tiles[rng.Next(tiles.Count)];
                    for (int k = 0; k < 14; k++)   // well apart: over the whole water, all round the shore
                    {
                        var other = tiles[rng.Next(tiles.Count)];
                        int Off(Vector2Int a) => taken.Count == 0 ? 0 : taken.Min(o => (o - a).sqrMagnitude);
                        if (Off(other) > Off(t)) t = other;
                    }
                    taken.Add(t);
                    var at = w.ToWorld(t.x + 0.2f + 0.6f * (float)rng.NextDouble(), t.y + 0.2f + 0.6f * (float)rng.NextDouble());
                    Bird(parent, kit, list[i % list.Length].Trim(), at, swims, t.x * 31 + t.y * 17 + i, rng);
                }
            }
            Put(water, kit.pondBirds, kit.pondCount, true);
            Put(shoreTiles, kit.shoreBirds, kit.shoreCount, false);
        }

        /// Points on a tree's leaves (the middles of their triangles, in the world) above `minY`: the
        /// leaves are the cut-out materials, as NatureKit tints them. Empty if the mesh can't be read.
        static List<Vector3> LeafPoints(Transform tree, float minY)
        {
            var points = new List<Vector3>();
            foreach (var r in tree.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                var mesh = f.sharedMesh;
                var mats = r.sharedMaterials;
                var verts = mesh.vertices;
                var m = r.transform.localToWorldMatrix;
                for (int sub = 0; sub < mesh.subMeshCount && sub < mats.Length; sub++)
                {
                    if (mats[sub] == null || mats[sub].renderQueue < (int)UnityEngine.Rendering.RenderQueue.AlphaTest) continue;
                    var tris = mesh.GetTriangles(sub);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        var c = m.MultiplyPoint3x4((verts[tris[i]] + verts[tris[i + 1]] + verts[tris[i + 2]]) / 3f);
                        if (c.y >= minY) points.Add(c);
                    }
                }
            }
            return points;
        }

        static Bounds Bounds(Transform t)
        {
            Bounds? all = null;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
                if (all == null) all = r.bounds;
                else { var a = all.Value; a.Encapsulate(r.bounds); all = a; }
            return all ?? new Bounds(t.position, Vector3.zero);
        }
    }
}
