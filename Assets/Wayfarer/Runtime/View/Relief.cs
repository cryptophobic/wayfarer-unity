using System;
using System.Collections.Generic;
using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Settings of the visual relief (WorldView fills them from its Inspector fields).
    [Serializable]
    public struct ReliefSettings
    {
        public float MountainHeight;   // the tower's plateau above the plain
        public float SlopeWidth;       // tiles from the plateau's edge to the foot of the mountain
        public float SlopeShape;       // 1 = straight slopes, 2 = steep near the top and gentle at the foot
        public float Roughness;        // 0..1: how much the slope width wanders around the mountain
        public float PlateauBumps;     // small hills on the plateau
        public float GroundNoise;      // gentle rolling of all the land
        public float ValleyWidth;      // tiles over which the land sinks to the water's level
        public float RidgeStep;        // rock masses rise this much per tile in from their edge
        public float RidgeMax;         // the highest a rock mountain gets
        public float RidgeJag;         // 0..1: uneven peaks along a ridge
    }

    /// Heights for the world, made up in Unity from the regions' biomes: the generator does not
    /// export any, and the game rules do not use them, so they are only a look. Deterministic: the
    /// same world always gets the same relief. Rules so far: the tower region is a plateau on top of a
    /// mountain; every body of water lies flat at the lowest point of its shore.
    public static class Relief
    {
        /// ridge: if given (one per tile), gets how much each tile was raised by the rock mountains.
        public static void Fill(WorldData w, ReliefSettings s, int waterId, int rockId = -1, float[] ridge = null)
        {
            if (ridge != null) Array.Clear(ridge, 0, ridge.Length);
            Array.Clear(w.Elevation, 0, w.Elevation.Length);
            float ox = w.Seed * 0.731f % 100f, oy = w.Seed * 0.377f % 100f;   // noise offset per world

            if (s.GroundNoise > 0f)
                for (int y = 0; y < w.Height; y++)
                for (int x = 0; x < w.Width; x++)
                    w.Elevation[w.Index(x, y)] = s.GroundNoise * Mathf.PerlinNoise(ox + x * 0.05f, oy + y * 0.05f);

            Mountain(w, s, ox, oy);
            Ridges(w, s, rockId, ox, oy, ridge);
            Valleys(w, waterId, s.ValleyWidth, Plateau(w, 2));
            Knolls(w);
            FlattenWater(w, waterId);
        }

        /// A windmill stands on a knoll, open to the wind: the ground rises gently to a flat top
        /// under it (the world file says where it stands; how the ground lies is ours).
        static void Knolls(WorldData w)
        {
            const float height = 2.5f, top = 1.5f, foot = 10f;   // metres up; tiles of flat top past its walls; tiles to the foot
            foreach (var p in w.Props)
            {
                if (p.kind != "windmill") continue;
                float cx = p.x + p.w / 2f, cy = p.y + p.h / 2f, r0 = Mathf.Max(p.w, p.h) / 2f + top, r1 = r0 + foot;
                for (int y = Mathf.FloorToInt(cy - r1); y <= Mathf.CeilToInt(cy + r1); y++)
                for (int x = Mathf.FloorToInt(cx - r1); x <= Mathf.CeilToInt(cx + r1); x++)
                {
                    if (x < 0 || y < 0 || x >= w.Width || y >= w.Height) continue;
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    if (d >= r1) continue;
                    float k = d <= r0 ? 1f : Mathf.SmoothStep(1f, 0f, (d - r0) / foot);
                    int i = w.Index(x, y);
                    w.Elevation[i] = Mathf.Max(w.Elevation[i], w.Elevation[i] + height * k);
                }
            }
        }

        /// Masses of rock become mountains: the ground under them rises with the distance in from
        /// the mass's edge, so a broad mass is a ridge with peaks along its middle and a thin one a
        /// low bank; noise makes some peaks higher than others.
        static void Ridges(WorldData w, ReliefSettings s, int rockId, float ox, float oy, float[] ridge)
        {
            if (rockId < 0 || s.RidgeStep <= 0f) return;
            var depth = new int[w.Tiles.Length];
            var queue = new Queue<Vector2Int>();
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            var mass = MassWithPockets(w, rockId, 16);
            bool Rock(int x, int y) => w.InBounds(x, y) && mass[w.Index(x, y)];
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                if (!Rock(x, y)) continue;
                foreach (var d in dirs)
                    if (!Rock(x + d.x, y + d.y)) { depth[w.Index(x, y)] = 1; queue.Enqueue(new(x, y)); break; }
            }
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                int next = depth[w.Index(p.x, p.y)] + 1;
                foreach (var d in dirs)
                {
                    var n = p + d;
                    if (!Rock(n.x, n.y) || depth[w.Index(n.x, n.y)] != 0) continue;
                    depth[w.Index(n.x, n.y)] = next;
                    queue.Enqueue(n);
                }
            }
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int d = depth[w.Index(x, y)];
                if (d == 0) continue;
                float jag = 1f + s.RidgeJag * (Mathf.PerlinNoise(ox + 70f + x * 0.21f, oy + 70f + y * 0.21f) * 2f - 1f);
                float h = Mathf.Min(s.RidgeMax, s.RidgeStep * Mathf.Pow(d - 0.4f, 0.9f) * jag);
                w.Elevation[w.Index(x, y)] += Mathf.Max(0f, h);
                if (ridge != null) ridge[w.Index(x, y)] = Mathf.Max(0f, h);
            }
        }

        /// Rock tiles plus the small pockets of other ground they enclose (up to `pocket` tiles, not
        /// touching the map's edge): a pocket is part of the mountain, not a crater in it.
        static bool[] MassWithPockets(WorldData w, int rockId, int pocket)
        {
            var mass = new bool[w.Tiles.Length];
            for (int i = 0; i < mass.Length; i++) mass[i] = w.Tiles[i] == rockId;
            var seen = new bool[mass.Length];
            var group = new List<int>();
            var queue = new Queue<Vector2Int>();
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int start = w.Index(x, y);
                if (mass[start] || seen[start]) continue;
                group.Clear();
                bool enclosed = true;
                seen[start] = true;
                queue.Enqueue(new(x, y));
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    group.Add(w.Index(p.x, p.y));
                    foreach (var d in dirs)
                    {
                        var n = p + d;
                        if (!w.InBounds(n.x, n.y)) { enclosed = false; continue; }
                        int j = w.Index(n.x, n.y);
                        if (mass[j] || seen[j]) continue;
                        seen[j] = true;
                        queue.Enqueue(n);
                    }
                }
                if (enclosed && group.Count <= pocket)
                    foreach (int i in group) mass[i] = true;
            }
            return mass;
        }

        /// The tower's plateau and the belt of `margin` tiles around it (where the fortress wall stands).
        static bool[] Plateau(WorldData w, int margin)
        {
            var towerRegions = new HashSet<int>();
            foreach (var r in w.Regions) if (r.Biome == "tower") towerRegions.Add(r.Id);
            var mask = new bool[w.Tiles.Length];
            if (towerRegions.Count == 0) return mask;
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                if (!towerRegions.Contains(w.RegionAt(x, y))) continue;
                for (int dy = -margin; dy <= margin; dy++)
                for (int dx = -margin; dx <= margin; dx++)
                    if (w.InBounds(x + dx, y + dy)) mask[w.Index(x + dx, y + dy)] = true;
            }
            return mask;
        }

        /// Water lies in valleys: the land sinks smoothly toward it over `width` tiles, so a lake on
        /// a mountainside gets a hollow instead of a pit with sheer banks. The plateau and its rim
        /// (`keep`) do not sink: the wall stays on top and the drop to the water is a cliff.
        static void Valleys(WorldData w, int waterId, float width, bool[] keep)
        {
            if (waterId < 0 || width <= 0f) return;
            int reach = Mathf.CeilToInt(width);
            var dist = new int[w.Tiles.Length];
            Array.Fill(dist, int.MaxValue);
            var queue = new Queue<Vector2Int>();
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
                if (w.Tiles[w.Index(x, y)] == waterId) { dist[w.Index(x, y)] = 0; queue.Enqueue(new(x, y)); }
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                int next = dist[w.Index(p.x, p.y)] + 1;
                if (next > reach) continue;
                foreach (var d in dirs)
                {
                    var n = p + d;
                    if (!w.InBounds(n.x, n.y) || dist[w.Index(n.x, n.y)] <= next) continue;
                    dist[w.Index(n.x, n.y)] = next;
                    queue.Enqueue(n);
                }
            }
            for (int i = 0; i < dist.Length; i++)
                if (dist[i] <= reach && !keep[i]) w.Elevation[i] *= Mathf.SmoothStep(0f, 1f, dist[i] / width);
        }

        static void Mountain(WorldData w, ReliefSettings s, float ox, float oy)
        {
            var towerRegions = new HashSet<int>();
            foreach (var r in w.Regions) if (r.Biome == "tower") towerRegions.Add(r.Id);
            if (towerRegions.Count == 0 || s.MountainHeight <= 0f) return;

            bool Top(int x, int y) => w.InBounds(x, y) && towerRegions.Contains(w.RegionAt(x, y));
            var edge = new List<Vector2Int>();   // plateau tiles on its rim
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
                if (Top(x, y) && (!Top(x + 1, y) || !Top(x - 1, y) || !Top(x, y + 1) || !Top(x, y - 1)))
                    edge.Add(new(x, y));

            float reach = s.SlopeWidth * (1f + s.Roughness) + 1f;
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int i = w.Index(x, y);
                if (Top(x, y))
                {
                    w.Elevation[i] += s.MountainHeight + s.PlateauBumps * (Mathf.PerlinNoise(ox + x * 0.15f, oy + y * 0.15f) - 0.5f);
                    continue;
                }
                float best = float.MaxValue;
                foreach (var e in edge)
                {
                    float dx = e.x - x, dy = e.y - y;
                    if (Mathf.Abs(dx) > reach || Mathf.Abs(dy) > reach) continue;
                    best = Mathf.Min(best, dx * dx + dy * dy);
                }
                if (best == float.MaxValue) continue;
                // the slope is wider here and narrower there, so the mountain is not a perfect cone
                float width = s.SlopeWidth * (1f + s.Roughness * (Mathf.PerlinNoise(ox + 40f + x * 0.06f, oy + 40f + y * 0.06f) * 2f - 1f));
                float t = Mathf.Sqrt(best) / Mathf.Max(1f, width);
                if (t >= 1f) continue;
                w.Elevation[i] += s.MountainHeight * Mathf.Pow(1f - t, Mathf.Max(0.5f, s.SlopeShape));
            }
        }

        /// Water cannot slope: every connected body lies at the lowest height of its tiles and shore.
        static void FlattenWater(WorldData w, int waterId)
        {
            if (waterId < 0) return;
            var seen = new bool[w.Tiles.Length];
            var body = new List<int>();
            var queue = new Queue<Vector2Int>();
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int start = w.Index(x, y);
                if (seen[start] || w.Tiles[start] != waterId) continue;
                body.Clear();
                float level = float.MaxValue;
                seen[start] = true;
                queue.Enqueue(new(x, y));
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    int i = w.Index(p.x, p.y);
                    body.Add(i);
                    level = Mathf.Min(level, w.Elevation[i]);
                    foreach (var d in dirs)
                    {
                        var n = p + d;
                        if (!w.InBounds(n.x, n.y)) continue;
                        int j = w.Index(n.x, n.y);
                        if (w.Tiles[j] != waterId) { level = Mathf.Min(level, w.Elevation[j]); continue; }
                        if (seen[j]) continue;
                        seen[j] = true;
                        queue.Enqueue(n);
                    }
                }
                foreach (int i in body) w.Elevation[i] = level;
            }
        }

        /// Heights at tile corners ((Width+1) x (Height+1), corner (cx, cy) is the top-left of tile
        /// (cx, cy)): the average of the tiles around, except at water, where the corner takes the
        /// water's level, so the shore slopes down into it.
        public static float[] Corners(WorldData w, int waterId)
        {
            int cw = w.Width + 1;
            var corners = new float[cw * (w.Height + 1)];
            for (int cy = 0; cy <= w.Height; cy++)
            for (int cx = 0; cx <= w.Width; cx++)
            {
                float sum = 0f, water = float.MaxValue;
                int n = 0;
                for (int dy = -1; dy <= 0; dy++)
                for (int dx = -1; dx <= 0; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (!w.InBounds(x, y)) continue;
                    float h = w.ElevationAt(x, y);
                    if (w.Tiles[w.Index(x, y)] == waterId) water = Mathf.Min(water, h);
                    sum += h; n++;
                }
                corners[cy * cw + cx] = water < float.MaxValue ? water : sum / Mathf.Max(1, n);
            }
            return corners;
        }

        /// Ground height at a point in continuous tile coordinates (y down), between the corners.
        public static float Surface(WorldData w, float[] corners, float tx, float ty)
        {
            if (corners == null) return 0f;
            int cw = w.Width + 1;
            tx = Mathf.Clamp(tx, 0f, w.Width - 0.001f);
            ty = Mathf.Clamp(ty, 0f, w.Height - 0.001f);
            int x = (int)tx, y = (int)ty;
            float fx = tx - x, fy = ty - y;
            float a = corners[y * cw + x], b = corners[y * cw + x + 1];
            float c = corners[(y + 1) * cw + x], d = corners[(y + 1) * cw + x + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
    }
}
