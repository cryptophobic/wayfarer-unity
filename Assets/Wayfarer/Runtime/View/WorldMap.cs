using System;
using System.Collections.Generic;
using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// The map in the menu: a picture of the world, one pixel per tile, in muted colours of our
    /// places, shaded by the relief (light from the north-west). Only what the hero knows: regions
    /// it has been to in full, the ones next door faded, the walls between them; the rest left out.
    static class WorldMap
    {
        // muted, a little like a painted map; keyed by the tile material's name
        static readonly Dictionary<string, Color> Colors = new()
        {
            ["grass"] = new(0.56f, 0.63f, 0.39f), ["flowers"] = new(0.62f, 0.66f, 0.43f),
            ["dirt"] = new(0.77f, 0.67f, 0.49f), ["sand"] = new(0.83f, 0.77f, 0.59f),
            ["floor"] = new(0.72f, 0.66f, 0.55f), ["boards"] = new(0.66f, 0.54f, 0.40f),
            ["mud"] = new(0.47f, 0.42f, 0.31f), ["reeds"] = new(0.51f, 0.57f, 0.37f),
            ["door"] = new(0.77f, 0.67f, 0.49f), ["tower door"] = new(0.77f, 0.67f, 0.49f),
            ["water"] = new(0.38f, 0.54f, 0.60f),
            ["tree"] = new(0.33f, 0.45f, 0.28f), ["pine"] = new(0.26f, 0.38f, 0.28f),
            ["oak"] = new(0.30f, 0.42f, 0.25f),
            ["dead tree"] = new(0.45f, 0.42f, 0.32f), ["bush"] = new(0.41f, 0.52f, 0.31f),
            ["rock"] = new(0.58f, 0.57f, 0.52f), ["stone wall"] = new(0.52f, 0.50f, 0.46f),
            ["rubble"] = new(0.57f, 0.54f, 0.48f), ["fence"] = new(0.58f, 0.47f, 0.33f),
            ["house"] = new(0.68f, 0.37f, 0.28f), ["tower"] = new(0.85f, 0.74f, 0.45f),
            // the six lands and the dungeons
            ["tall grass"] = new(0.50f, 0.62f, 0.36f),
            ["dry grass"] = new(0.70f, 0.68f, 0.44f),
            ["barren"] = new(0.66f, 0.60f, 0.48f),
            ["peat"] = new(0.36f, 0.31f, 0.25f),
            ["ash"] = new(0.50f, 0.49f, 0.47f),
            ["gravel"] = new(0.66f, 0.63f, 0.57f),
            ["scree"] = new(0.60f, 0.58f, 0.54f),
            ["heather"] = new(0.60f, 0.50f, 0.62f),
            ["fern"] = new(0.42f, 0.58f, 0.36f),
            ["moss"] = new(0.48f, 0.60f, 0.42f),
            ["fruit tree"] = new(0.42f, 0.55f, 0.30f),
            ["burnt tree"] = new(0.28f, 0.26f, 0.24f),
            ["stump"] = new(0.48f, 0.40f, 0.30f),
            ["cliff"] = new(0.44f, 0.42f, 0.42f),
            ["cut stone"] = new(0.68f, 0.66f, 0.62f),
            ["palisade"] = new(0.56f, 0.44f, 0.30f),
            ["tent"] = new(0.80f, 0.77f, 0.66f),
            ["wreck"] = new(0.42f, 0.34f, 0.26f),
            ["grave"] = new(0.52f, 0.49f, 0.45f),
            ["standing stone"] = new(0.56f, 0.56f, 0.58f),
            ["spring"] = new(0.38f, 0.60f, 0.70f),
            ["cave floor"] = new(0.44f, 0.40f, 0.38f),
            ["cave wall"] = new(0.22f, 0.20f, 0.24f),
            ["cave mouth"] = new(0.10f, 0.09f, 0.11f),
            ["hatch"] = new(0.48f, 0.36f, 0.22f),
            ["ladder"] = new(0.62f, 0.46f, 0.26f),
            ["dungeon floor"] = new(0.50f, 0.48f, 0.52f),
            ["dungeon wall"] = new(0.34f, 0.32f, 0.38f),
            ["cellar door"] = new(0.48f, 0.36f, 0.22f),
            ["stairs down"] = new(0.24f, 0.23f, 0.26f),
            ["mine entrance"] = new(0.12f, 0.11f, 0.13f),
        };

        /// `known(region)`: 0 unknown, 1 heard of (next door), 2 been there.
        public static Texture2D Paint(WorldData w, Func<int, int> known)
        {
            // what is known of every cell: its region's, or for a wall cell the best of the cells around
            var cell = new int[w.CellWidth * w.CellHeight];
            for (int cy = 0; cy < w.CellHeight; cy++)
            for (int cx = 0; cx < w.CellWidth; cx++)
            {
                int r = w.CellRegion[cy * w.CellWidth + cx];
                int k = 0;
                if (r != WorldData.Wall) k = known(r);
                else
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if (nx < 0 || ny < 0 || nx >= w.CellWidth || ny >= w.CellHeight) continue;
                        int n = w.CellRegion[ny * w.CellWidth + nx];
                        if (n != WorldData.Wall) k = Mathf.Max(k, known(n));
                    }
                cell[cy * w.CellWidth + cx] = k;
            }

            var palette = new Color[w.Materials.Length];
            for (int m = 0; m < palette.Length; m++)
                palette[m] = Colors.TryGetValue(w.Materials[m].Name, out var c) ? c : Colors["grass"];

            var px = new Color32[w.Width * w.Height];
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int k = cell[(y / w.CellSize) * w.CellWidth + x / w.CellSize];
                int row = w.Height - 1 - y;   // tile y runs south, texture rows north
                if (k == 0) { px[row * w.Width + x] = new Color32(0, 0, 0, 0); continue; }
                var c = palette[w.Tiles[w.Index(x, y)]];
                // the relief: lit where the ground rises to the south-east, i.e. faces the north-west
                float h(int ax, int ay) => w.ElevationAt(Mathf.Clamp(ax, 0, w.Width - 1), Mathf.Clamp(ay, 0, w.Height - 1));
                float slope = (h(x + 1, y) - h(x - 1, y)) + (h(x, y + 1) - h(x, y - 1));
                c *= Mathf.Clamp(1f + 0.22f * slope, 0.7f, 1.2f);
                c *= 0.97f + 0.06f * Hash(x, y);
                if (k == 1) c = Color.Lerp(c, new Color(0.30f, 0.34f, 0.28f), 0.55f);   // heard of: faded
                c.a = 1f;
                px[row * w.Width + x] = c;
            }
            var tex = new Texture2D(w.Width, w.Height, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "World map" };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h & 0xffff) / 65535f;
        }
    }
}
