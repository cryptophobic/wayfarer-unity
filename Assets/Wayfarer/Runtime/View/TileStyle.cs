using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// How one tile material looks. Matched by material NAME, not id, so the generator may
    /// reorder or add materials; an unknown name is drawn magenta and logged.
    [Serializable]
    public class TileStyle
    {
        public string material;
        public Color color = Color.magenta;
        [Tooltip("Height of the block above the ground; 0 = flat ground, negative = sunk (water).")]
        public float height;

        public TileStyle(string material, Color color, float height)
        {
            this.material = material; this.color = color; this.height = height;
        }

        static Color C(int hex) => new(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

        // Placeholder look: flat ground, blockers as boxes. Replace with meshes/props later.
        public static List<TileStyle> Defaults() => new()
        {
            new("grass",      C(0x476b35), 0f),
            new("flowers",    C(0x57733b), 0f),
            new("dirt",       C(0x9c7a4d), 0f),
            new("sand",       C(0xdcc98c), 0f),
            new("floor",      C(0x9e9a8f), 0f),
            new("boards",     C(0x8c6234), 0.05f),
            new("mud",        C(0x615238), -0.05f),
            new("reeds",      C(0x5c7338), 0.15f),
            new("door",       C(0x74502a), 0f),
            new("tower door", C(0xd0a634), 0f),
            new("water",      C(0x3573bf), -0.3f),
            new("tree",       C(0x2e6b2e), 1.4f),
            new("pine",       C(0x1a5233), 1.8f),
            new("oak",        C(0x2a5f2a), 1.8f),
            new("dead tree",  C(0x66543f), 1.0f),
            new("bush",       C(0x3f8038), 0.6f),
            new("rock",       C(0x7f7f85), 1.2f),
            new("stone wall", C(0xa09a94), 1.6f),
            new("rubble",     C(0x8c857a), 0.4f),
            new("fence",      C(0x9a7347), 0.7f),
            new("house",      C(0xbf5a40), 2.0f),
            new("tower",      C(0x736b80), 6.0f),
        };
    }
}
