using System;
using System.Collections.Generic;
using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// The village dressed for the winter feast: barrels, crates and benches by the houses, red
    /// banners and lanterns on their walls, and on a free green by the middle of the village a fir
    /// with baubles and a star, market stalls, a table with mugs and candle stands. Only to look at:
    /// nothing here blocks the way or changes the game, and it stands where no one and nothing is.
    public sealed partial class WorldView
    {
        [Header("Праздник в деревне")]
        [Tooltip("Деревня украшена к празднику: ёлка, ярмарка, флаги и фонари на домах, бочки и ящики у стен.")]
        [SerializeField] bool festival = true;
        [Tooltip("Размер вещей (бочки, прилавки, скамейки) рядом с жителями.")]
        [Range(0.2f, 1.2f)] [SerializeField] float festivalScale = 0.55f;
        [Tooltip("Сколько вещей у домов: 0 — нет, 1 — как задумано, 2 — вдвое больше.")]
        [Range(0f, 2f)] [SerializeField] float festivalClutter = 1f;
        [Tooltip("Размер ёлки.")]
        [Range(0.5f, 2.5f)] [SerializeField] float festiveTreeSize = 1.3f;
        [Tooltip("Цвета ёлочных шаров.")]
        [SerializeField] Color[] baubleColors =
        {
            new(0.85f, 0.12f, 0.10f), new(1f, 0.78f, 0.25f), new(0.25f, 0.45f, 0.85f), new(0.92f, 0.92f, 0.95f),
        };
        [Tooltip("Насколько шары и звезда светятся.")]
        [Range(0f, 6f)] [SerializeField] float baubleGlow = 2.5f;
        [Tooltip("Огоньки: фонари на домах, подсвечники и ёлка светят вокруг себя (видно ночью).")]
        [SerializeField] bool festiveLights = true;
        [Tooltip("Цвет огоньков.")]
        [SerializeField] Color flameColor = new(1f, 0.66f, 0.32f);
        [Tooltip("Яркость огоньков.")]
        [Range(0f, 8f)] [SerializeField] float flameBrightness = 2.5f;
        [Tooltip("Как далеко светит огонёк (в клетках).")]
        [Range(0.5f, 8f)] [SerializeField] float flameReach = 2.5f;

        static readonly string[] ByTheWall = { "Barrel", "Barrel_Apples", "Crate_Wooden", "FarmCrate_Apple", "FarmCrate_Carrot", "Bucket_Wooden_1", "Pot_1", "Bench" };
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void BuildFestival(PropKind[] model)
        {
            var w = World;
            if (!festival || people == null || people.village == null || people.village.Count == 0) return;
            var villages = new HashSet<int>();
            foreach (var r in w.Regions) if (r.Biome == "village") villages.Add(r.Id);
            if (villages.Count == 0) return;

            // tiles where someone or something is: people (2x2), find-spots (2x2), items, passages, start and goal
            var taken = new HashSet<int>();
            void Take(int x, int y, int size = 1)
            {
                for (int dy = -1; dy <= size; dy++)   // and a tile of room around
                for (int dx = -1; dx <= size; dx++)
                    if (w.InBounds(x + dx, y + dy)) taken.Add(w.Index(x + dx, y + dy));
            }
            foreach (var n in w.Npcs) Take(n.Tile.x, n.Tile.y, 2);
            foreach (var s in w.Spots) Take(s.Tile.x, s.Tile.y, 2);
            foreach (var it in w.Items) Take(it.Tile.x, it.Tile.y, 2);
            foreach (var d in w.Doors) Take(d.Tile.x, d.Tile.y, 2);
            Take(w.Spawn.x, w.Spawn.y, 2);
            Take(w.Goal.x, w.Goal.y, 2);
            int grass = w.MaterialId("grass"), flowers = w.MaterialId("flowers");
            bool Green(int x, int y) => w.InBounds(x, y) && villages.Contains(w.RegionAt(x, y)) && !taken.Contains(w.Index(x, y))
                                        && (w.Tiles[w.Index(x, y)] == grass || w.Tiles[w.Index(x, y)] == flowers);

            float Ground(float tx, float ty) => Footing(tx, ty);

            foreach (var b in FindBuildings(w, model))
            {
                if (b.Kind != PropKind.House) continue;
                int x0 = Mathf.RoundToInt(b.Min.x), x1 = Mathf.RoundToInt(b.Max.x);              // tiles [x0, x1)
                int y0 = Mathf.RoundToInt(w.Height - b.Max.y), y1 = Mathf.RoundToInt(w.Height - b.Min.y);
                if (!villages.Contains(w.RegionAt(Mathf.Clamp((x0 + x1) / 2, 0, w.Width - 1), Mathf.Clamp((y0 + y1) / 2, 0, w.Height - 1)))) continue;
                var rng = new System.Random(b.Seed);
                DressHouse(b, x0, y0, rng);
                if (festivalClutter <= 0f) continue;

                // things standing against the walls, on the free green around the house
                var spots = new List<(int x, int y, Vector3 outward)>();
                for (int x = x0; x < x1; x++)
                {
                    spots.Add((x, y0 - 1, Vector3.forward));   // the north wall (tile y grows down, world z up)
                    spots.Add((x, y1, Vector3.back));
                }
                for (int y = y0; y < y1; y++)
                {
                    spots.Add((x0 - 1, y, Vector3.left));
                    spots.Add((x1, y, Vector3.right));
                }
                int want = Mathf.RoundToInt((2 + rng.Next(3)) * festivalClutter);
                for (int i = spots.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (spots[i], spots[j]) = (spots[j], spots[i]); }
                foreach (var (x, y, outward) in spots)
                {
                    if (want <= 0) break;
                    if (!Green(x, y)) continue;
                    taken.Add(w.Index(x, y));
                    want--;
                    var thing = ByTheWall[rng.Next(ByTheWall.Length)];
                    // hugging the wall, turned to face away from it (a bench along it)
                    float tx = x + 0.5f - outward.x * 0.22f, ty = y + 0.5f + outward.z * 0.22f;
                    float jitter = thing == "Bench" ? 0f : (float)rng.NextDouble() * 50f - 25f;
                    Put(thing, w.ToWorld(tx, ty, Ground(tx, ty)), Quaternion.LookRotation(outward) * Quaternion.Euler(0f, jitter, 0f),
                        festivalScale * (0.9f + 0.2f * (float)rng.NextDouble()), x, y);
                }
            }

            foreach (var r in w.Regions)
                if (r.Biome == "village") Fair(r, Green);
        }

        /// Where a festive thing on tile (x, y) goes: its region's view under the fog of war, else one holder.
        Transform FestiveParent(int x, int y)
        {
            int key = views != null ? tileGroup[World.Index(x, y)] : -1;
            return key >= 0 ? views[key].Full.transform : Holder(root, "Festival");
        }

        /// A village thing of the props kit, by name, at a place, turned and sized; null if there is none.
        GameObject Put(string name, Vector3 at, Quaternion turn, float scale, int x, int y)
        {
            var src = people.Village(name);
            if (src == null) return null;
            var holder = new GameObject(name).transform;   // the model inside keeps its own turn and scale
            holder.SetParent(FestiveParent(x, y), false);
            holder.SetPositionAndRotation(at, turn);
            holder.localScale = Vector3.one * scale;
            Battle.HeldItems.Tint(Instantiate(src, holder, false));
            return holder.gameObject;
        }

        /// A red banner on a gable end and a lantern on a long wall of a house.
        void DressHouse(PropMesher.Building b, int x0, int y0, System.Random rng)
        {
            var put = (Func<string, Vector3, Quaternion, float, int, int, GameObject>)Put;
            // as the house is built: a kit house (KitHouse) is bigger than PropMesher's box
            bool kit = kitHouses && VillageKit.Load() != null;
            float inset = kit ? 0.06f : 0.12f, wallH = 1.05f;
            if (kit)   // the kit's walls are 3 m, scaled as KitHouse scales the house to its tiles
            {
                float fx = b.Max.x - b.Min.x - 2f * inset, fz = b.Max.y - b.Min.y - 2f * inset;
                wallH = 3f * Mathf.Min(Mathf.Max(fx, fz) / 6f, Mathf.Min(fx, fz) / 4f) - 0.1f;
            }
            float g = b.Ground + b.Lift;
            float wx0 = b.Min.x + inset, wx1 = b.Max.x - inset, wz0 = b.Min.y + inset, wz1 = b.Max.y - inset;
            bool ridgeX = wx1 - wx0 >= wz1 - wz0;
            var mid = new Vector3((wx0 + wx1) / 2f, g, (wz0 + wz1) / 2f);
            // the banner hangs from a pole out of a gable end, the side toward the camera's left or right
            var gable = ridgeX ? (rng.Next(2) == 0 ? Vector3.left : Vector3.right) : Vector3.back;
            var wallAt = mid + Vector3.Scale(gable, new Vector3((wx1 - wx0) / 2f, 0f, (wz1 - wz0) / 2f));
            put(rng.Next(2) == 0 ? "Banner_1" : "Banner_2", wallAt + Vector3.up * wallH * 0.82f,
                Quaternion.LookRotation(Vector3.Cross(gable, Vector3.up), Vector3.up), festivalScale * 0.55f, x0, y0);
            // a lantern on the long wall that faces the camera (south, -z), off its middle
            var face = ridgeX ? Vector3.back : (rng.Next(2) == 0 ? Vector3.left : Vector3.right);
            var along = Vector3.Cross(Vector3.up, face);
            float half = ridgeX ? (wx1 - wx0) / 2f : (wz1 - wz0) / 2f, depth = ridgeX ? (wz1 - wz0) / 2f : (wx1 - wx0) / 2f;
            // a kit house: on a corner post between the door and a window, at head height
            var lampAt = mid + face * depth + along * half * (rng.Next(2) == 0 ? 1f : -1f) * (kit ? 0.33f : 0.45f)
                         + Vector3.up * wallH * (kit ? 0.55f : 0.3f);
            var lamp = put("Lantern_Wall", lampAt, Quaternion.LookRotation(face), festivalScale * 0.6f, x0, y0);
            if (lamp != null) Flame(lamp.transform, new Vector3(0f, 0.33f, 0.82f), 0.16f, 1f);   // in the glass at the arm's end
        }

        /// The feast green: a free patch of grass nearest the middle of the village, with the fir in
        /// its middle, stalls to either side, a table with mugs behind and candle stands round it.
        void Fair(Region region, Func<int, int, bool> green)
        {
            var put = (Func<string, Vector3, Quaternion, float, int, int, GameObject>)Put;
            var w = World;
            const int R = 2;   // the green is (2R+1) tiles square
            bool Fits(int cx, int cy)
            {
                for (int dy = -R; dy <= R; dy++)
                for (int dx = -R; dx <= R; dx++)
                    if (!green(cx + dx, cy + dy)) return false;
                return true;
            }
            int bx = -1, by = -1;
            for (int ring = 0; ring <= 14 && bx < 0; ring++)
                for (int dy = -ring; dy <= ring && bx < 0; dy++)
                for (int dx = -ring; dx <= ring && bx < 0; dx++)
                    if ((Mathf.Abs(dx) == ring || Mathf.Abs(dy) == ring) && Fits(region.Center.x + dx, region.Center.y + dy))
                    {
                        bx = region.Center.x + dx;
                        by = region.Center.y + dy;
                    }
            if (bx < 0) { Debug.Log($"[Wayfarer] no free green for the feast in {region.NameEn}"); return; }

            float cx = bx + 0.5f, cy = by + 0.5f;
            Vector3 At(float dx, float dy) => w.ToWorld(cx + dx, cy + dy, Footing(cx + dx, cy + dy));
            Quaternion Facing(float dx, float dy)   // looking at the fir
            {
                var v = At(0, 0) - At(dx, dy);
                v.y = 0f;
                return Quaternion.LookRotation(v);
            }
            var rng = new System.Random(region.Id * 7919 + w.Seed);

            // the fir, with baubles and a star
            var kit = Kit;
            var center = At(0, 0);
            var fir = kit != null && kit.Has(PropKind.Pine)
                ? kit.Place(PropKind.Pine, center, region.Id * 31 + 7, FestiveParent(bx, by), natureScale * festiveTreeSize) : null;
            if (fir != null) Decorate(fir.transform, rng);

            float s = festivalScale;
            put("Stall_Empty", At(-R, 0.3f), Facing(-R, 0.3f), s, bx - R, by);
            put("Stall_Cart_Empty", At(R, 0.3f), Facing(R, 0.3f), s, bx + R, by);
            put("FarmCrate_Apple", At(-R + 0.75f, 0.9f), Facing(-R, 0.9f), s, bx - R, by);
            put("FarmCrate_Carrot", At(R - 0.75f, 0.9f), Facing(R, 0.9f), s, bx + R, by);
            // the table behind the fir (north, away from the camera), benches along it, mugs on it
            var table = At(0, -R + 0.2f);
            put("Table_Large", table, Quaternion.identity, s, bx, by - R);
            put("Bench", At(0, -R - 0.35f), Quaternion.identity, s, bx, by - R);
            put("Bench", At(0, -R + 0.75f), Quaternion.Euler(0f, 180f, 0f), s, bx, by - R);
            for (int i = 0; i < 4; i++)
            {
                var mug = table + new Vector3(-0.55f + i * 0.37f + ((float)rng.NextDouble() - 0.5f) * 0.12f, 0.815f * s, ((float)rng.NextDouble() - 0.5f) * 0.25f);
                put("Mug", mug, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), s, bx, by - R);
            }
            put("Cauldron", At(R - 0.4f, -R + 0.4f), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), s, bx + R, by - R);
            foreach (var (dx, dy) in new[] { (-1.3f, 1.3f), (1.3f, 1.3f), (-1.3f, -1.0f), (1.3f, -1.0f) })
            {
                var stand = put("CandleStick_Stand", At(dx, dy), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), s, bx, by);
                if (stand != null) Flame(stand.transform, new Vector3(0f, 1.36f, 0f), 0.1f, 0.7f);   // over the candles
            }
        }

        /// Baubles on the fir's cone, a star on its top: small glowing balls.
        void Decorate(Transform fir, System.Random rng)
        {
            var renderers = fir.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float height = bounds.size.y, radius = Mathf.Min(bounds.extents.x, bounds.extents.z);
            var foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            float ball = height * 0.028f;
            var materials = new Material[baubleColors.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = Glowing(baubleColors[i], baubleGlow);
            int count = 26;
            for (int i = 0; i < count; i++)
            {
                // from a fifth up to near the top, on the cone's skin
                float k = 0.2f + 0.65f * (i + (float)rng.NextDouble()) / count;
                float a = i * 2.39996f + (float)rng.NextDouble() * 0.5f;   // round and round (the golden angle)
                float r = radius * (1f - k) * 1.05f;
                var p = foot + new Vector3(Mathf.Cos(a) * r, height * k, Mathf.Sin(a) * r);
                Ball(fir, p, ball * (0.8f + 0.4f * (float)rng.NextDouble()), materials.Length > 0 ? materials[i % materials.Length] : null);
            }
            Ball(fir, foot + Vector3.up * (height * 0.99f), ball * 2.6f, Glowing(new Color(1f, 0.82f, 0.3f), baubleGlow * 2f));
            if (festiveLights)   // the baubles' glow on the snow round the fir, and the star's
            {
                Glow(fir, foot + new Vector3(0f, height * 0.35f, 0f), new Color(1f, 0.6f, 0.4f), 1.4f, radius * 3f + 1.5f);
                Glow(fir, foot + new Vector3(0f, height * 1.02f, 0f), new Color(1f, 0.82f, 0.4f), 1.2f, 2f);
            }
        }

        Material flameMat;

        /// A small flame (a glowing ball) at a point of a thing (in its own units) and its light round it.
        void Flame(Transform thing, Vector3 local, float size, float strength)
        {
            flameMat ??= Glowing(flameColor, 4f);
            var at = thing.TransformPoint(local);
            Ball(thing, at, size * thing.lossyScale.x, flameMat);
            if (festiveLights) Glow(thing, at, flameColor, flameBrightness * strength, flameReach * strength);
        }

        void Glow(Transform parent, Vector3 at, Color color, float intensity, float range)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
        }

        void Ball(Transform parent, Vector3 at, float size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Bauble";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * size / Mathf.Max(1e-4f, parent.lossyScale.x);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Material Glowing(Color c, float glow)
        {
            var m = Own(MakeMaterial(c));
            m.SetFloat("_Smoothness", 0.8f);
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor(EmissionId, c * glow);
            }
            return m;
        }
    }
}
