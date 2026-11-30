using System.Collections.Generic;
using UnityEngine;
using Wayfarer.View;

namespace Wayfarer.Battle
{
    /// Scenery around the battle board, by the biome the battle happens in: a few houses, fences
    /// and a tree behind a village fight, a wall of trees around a forest one, boulders and pines
    /// in the hills... Built from the world map's models (PropMesher). Nothing tall stands on the
    /// side the camera looks from, so the board stays in plain view.
    public static class BattleBackdrop
    {
        public static readonly string[] Biomes = { "meadow", "village", "forest", "hills", "swamp", "lake", "ruins", "tower" };

        /// The battle's biome: the export's board.biome if it has one, else a guess from the scenario.
        public static string BiomeOf(BattleJson doc)
        {
            var b = doc.board != null ? doc.board.biome : null;
            if (!string.IsNullOrEmpty(b)) return b;
            var s = (doc.scenario ?? "") + " " + (doc.source ?? "");
            if (s.Contains("troll")) return "hills";
            if (s.Contains("guards") || s.Contains("robbers")) return "village";
            if (s.Contains("brigand")) return "meadow";
            if (s.Contains("wolf") || s.Contains("bear")) return "forest";
            return "meadow";
        }

        /// The world map's default colours for the models (WorldView's Inspector defaults).
        public static PropPalette Palette(Color rock, Color moss) => new()
        {
            Leaves = new Color(0.33f, 0.62f, 0.25f), Needles = new Color(0.16f, 0.40f, 0.26f), BushLeaves = new Color(0.40f, 0.64f, 0.28f),
            Trunk = new Color(0.42f, 0.29f, 0.18f), DeadWood = new Color(0.50f, 0.44f, 0.36f), Variation = 0.12f,
            Rock = rock, Moss = moss, Wall = new Color(0.66f, 0.62f, 0.56f), FenceWood = new Color(0.55f, 0.40f, 0.25f),
            HouseWall = new Color(0.90f, 0.84f, 0.70f), Roof = new Color(0.72f, 0.30f, 0.20f),
            TowerStone = new Color(0.55f, 0.52f, 0.60f), TowerRoof = new Color(0.28f, 0.25f, 0.55f),
            Star = new Color(1f, 0.82f, 0.30f), Opening = new Color(0.16f, 0.18f, 0.26f),
            FortressStone = new Color(0.64f, 0.62f, 0.64f), FortressRoof = new Color(0.46f, 0.26f, 0.20f),
        };

        /// The ground around the board in this biome.
        public static Color Ground(string biome, Color grass) => biome switch
        {
            "forest" => grass * 0.82f,
            "swamp" => new Color(0.36f, 0.42f, 0.24f),
            "hills" => Color.Lerp(grass, new Color(0.55f, 0.53f, 0.47f), 0.35f),
            "ruins" or "tower" => Color.Lerp(grass, new Color(0.62f, 0.6f, 0.55f), 0.4f),
            _ => grass,
        };

        /// Placements around a width x height board (board cells, y down; world z = height - y).
        public static void Build(string biome, int width, int height, int seed, float density,
                                 List<PropMesher.Placement> props, List<PropMesher.Building> buildings,
                                 out Vector3? water)
        {
            water = null;
            var rng = new System.Random(seed * 7919 + biome.GetHashCode());
            float R() => (float)rng.NextDouble();
            const int ring = 14;

            // a few houses behind a village fight (the far side, past y < 0), side by side
            if (biome == "village")
            {
                float x = -2f;
                while (x < width + 1f)
                {
                    float w = 2f + R(), d = 2f + R();
                    float z = height + 2.5f + R() * 2f;
                    buildings.Add(new(PropKind.House, new Vector2(x, z), new Vector2(x + w, z + d), 0f, 0f, Vector3.back, rng.Next()));
                    x += w + 2f + R() * 3f;
                }
            }
            // a pond alongside a lake fight
            if (biome == "lake") water = new Vector3(width + 7f, 0f, height * 0.5f);

            for (int y = -ring; y < height + ring; y++)
            for (int x = -ring; x < width + ring; x++)
            {
                if (x >= -1 && x <= width && y >= -1 && y <= height) continue;   // the board and a free cell round it
                float dx = Mathf.Max(0f, Mathf.Max(-1 - x, x - width)), dy = Mathf.Max(0f, Mathf.Max(-1 - y, y - height));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                bool near = y > height;                    // the camera's side: only low things
                bool far = y < -1;
                var at = new Vector3(x + 0.5f + (R() - 0.5f) * 0.6f, -0.02f, height - y - 0.5f + (R() - 0.5f) * 0.6f);
                if (water.HasValue && Vector3.Distance(at, water.Value) < 5.5f) continue;   // the pond itself
                bool inHouse = false;   // nor in a house, nor right against its walls
                foreach (var h in buildings)
                    if (at.x > h.Min.x - 0.8f && at.x < h.Max.x + 0.8f && at.z > h.Min.y - 0.8f && at.z < h.Max.y + 0.8f) inHouse = true;
                if (inHouse) continue;
                // thicker further out, but the near side thins out instead (it is between the camera and the board)
                float chance = density * (near ? 0.12f : Mathf.Lerp(0.35f, 0.9f, Mathf.Clamp01(dist / 6f)));
                if (R() > chance) continue;
                var kind = Pick(biome, near, far, R(), R());
                if (kind == PropKind.None) continue;
                props.Add(new(kind, at, rng.Next(), kind == PropKind.Rock ? 3 + rng.Next(5) : kind == PropKind.StoneWall ? 1 | (rng.Next(4) << 1) : 0));
            }

            // a fence along the near side of a village or a meadow
            if (biome is "village" or "meadow")
                for (int x = -1; x <= width; x++)
                    props.Add(new(PropKind.Fence, new Vector3(x + 0.5f, -0.02f, -1.6f), rng.Next(), x < width ? 1 : 0));
        }

        static PropKind Pick(string biome, bool near, bool far, float a, float b)
        {
            if (near)   // low things only
                return biome switch
                {
                    "hills" or "ruins" or "tower" => a < 0.6f ? PropKind.Rubble : PropKind.Bush,
                    "swamp" => a < 0.3f ? PropKind.DeadTree : PropKind.Bush,
                    _ => a < 0.75f ? PropKind.Bush : PropKind.Rubble,
                };
            return biome switch
            {
                "forest" => a < 0.45f ? PropKind.Tree : a < 0.8f ? PropKind.Pine : PropKind.Bush,
                "hills" => a < 0.45f ? PropKind.Rock : a < 0.75f ? PropKind.Pine : PropKind.Bush,
                "swamp" => a < 0.4f ? PropKind.DeadTree : a < 0.7f ? PropKind.Bush : PropKind.Tree,
                "lake" => a < 0.45f ? PropKind.Tree : a < 0.7f ? PropKind.Bush : PropKind.Pine,
                "ruins" => a < 0.4f ? PropKind.StoneWall : a < 0.6f ? PropKind.Rubble : a < 0.8f ? PropKind.DeadTree : PropKind.Bush,
                "tower" => a < 0.5f ? PropKind.Rock : PropKind.Rubble,
                "village" => far && b < 0.5f ? PropKind.None : a < 0.4f ? PropKind.Tree : PropKind.Bush,   // room for the houses
                _ => a < 0.25f ? PropKind.Tree : a < 0.75f ? PropKind.Bush : PropKind.Rock,   // meadow
            };
        }
    }
}
