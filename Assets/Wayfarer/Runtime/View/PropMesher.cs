using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wayfarer.View
{
    /// What a tile becomes instead of a box. House and Tower are built per building (a group of
    /// tiles), the rest per tile.
    public enum PropKind
    {
        None, Tree, Pine, DeadTree, Bush, Rock, Rubble, Fence, StoneWall, House, Tower, Pebbles, Reeds, Boulder, Grass, Flowers, Mushrooms,
        // a laid-out village's (append only: the nature kit stores kinds as numbers)
        Barn, Byre, Shed, Smithy, Well, Haystack,
        // the swamp's own (WorldSwamp.cs): a twisted tree standing in the water
        SwampTree,
        // the oak wood at a fat village's gate (Python: TerrainBuilder._oakwood)
        Oak,
    }

    /// Colours of the procedural props; WorldView fills it from its Inspector fields.
    public struct PropPalette
    {
        public Color Leaves, Needles, BushLeaves, Trunk, DeadWood;
        public Color Rock, Moss, Wall, FenceWood;
        public Color HouseWall, Roof, TowerStone, TowerRoof, Star, Opening;
        public Color FortressStone, FortressRoof;
        public float Variation;   // 0..0.3: how much neighbouring things differ in shade
        public bool KitHouses;    // houses come from the village kit (KitHouse): only their foundations here
    }

    /// Simple low-poly models built in code, so the map shows trees, rocks and houses instead of
    /// boxes before any art is imported. Every model of a chunk goes into one mesh, coloured through
    /// a ColorAtlas (like the terrain), so thousands of them cost a few draw calls. Flat-shaded on purpose.
    public static class PropMesher
    {
        /// The fence tiles a fence tile may run its rails to (only "forward" ones: each run is drawn once):
        /// the next tile east or south, a diagonal, and the two-tile jumps over a region border's step.
        public static readonly Vector2Int[] FenceLinks =
        {
            new(1, 0), new(0, 1), new(1, 1), new(-1, 1),
            new(2, 0), new(0, 2), new(2, 1), new(1, 2), new(-1, 2), new(-2, 1), new(2, 2), new(-2, 2),
        };

        /// A fence's Links: Woodpile — a woodpile over a square of four fence tiles (its Position the
        /// square's middle); NoPost — the tile's rails without its post (it is under the woodpile).
        /// ShortEnd << i: run i ends at a woodpile's side, not at the tile under it.
        public const int Woodpile = 1 << 30, NoPost = 1 << 29, ShortEnd = 1 << 12;

        public readonly struct Placement
        {
            public readonly PropKind Kind;
            public readonly Vector3 Position;
            public readonly int Seed;
            /// Per kind: Fence — bit i: a rail run to the fence tile at FenceLinks[i] (tile offsets, y down);
            /// Rock — how many of the 8 neighbours are rock too (bigger boulders inside a mass);
            /// StoneWall — bit 0 a ruin, the rest how many courses still stand.
            public readonly int Links;
            public Placement(PropKind kind, Vector3 position, int seed, int links = 0)
            {
                Kind = kind; Position = position; Seed = seed; Links = links;
            }
        }

        /// A building over a group of tiles: Min/Max are its corners in world X/Z, it stands on a
        /// foundation from Ground up by Lift (zero on flat land), Door the direction its door faces (zero: any).
        public readonly struct Building
        {
            public readonly PropKind Kind;
            public readonly Vector2 Min, Max;
            public readonly float Ground, Lift;   // lowest ground under it; how much higher the highest is
            public readonly Vector3 Door;
            public readonly int Seed;
            public Building(PropKind kind, Vector2 min, Vector2 max, float ground, float lift, Vector3 door, int seed)
            {
                Kind = kind; Min = min; Max = max; Ground = ground; Lift = lift; Door = door; Seed = seed;
            }
        }

        /// A piece of the fortress wall: a Segment runs from A to B, a Pillar joins segments at A,
        /// a Tower stands at A. Bottom/Top are absolute heights (the bottom is sunk into the slope).
        public readonly struct WallPiece
        {
            public enum Part { Segment, Pillar, Tower }
            public readonly Part Kind;
            public readonly Vector3 A, B;
            public readonly float Bottom, Top;
            public readonly int Seed;
            public WallPiece(Part kind, Vector3 a, Vector3 b, float bottom, float top, int seed)
            {
                Kind = kind; A = a; B = b; Bottom = bottom; Top = top; Seed = seed;
            }
        }

        /// The fortress wall along the plateau's rim: crenellated segments, pillars at the joints,
        /// square towers with pyramid roofs.
        public static Mesh BuildFortress(List<WallPiece> pieces, PropPalette palette, ColorAtlas atlas)
        {
            var b = new Builder(atlas);
            const float thick = 0.42f;
            foreach (var p in pieces)
            {
                var rng = new System.Random(p.Seed);
                float R() => (float)rng.NextDouble();
                var stone = Quantize(palette.FortressStone, (R() * 2f - 1f) * palette.Variation * 0.5f);
                float h = p.Top - p.Bottom;
                switch (p.Kind)
                {
                    case WallPiece.Part.Segment:
                    {
                        var d = p.B - p.A;
                        d.y = 0f;
                        float len = d.magnitude;
                        if (len < 0.01f) break;
                        var look = Quaternion.LookRotation(d);
                        var mid = (p.A + p.B) / 2f;
                        b.Box(new Vector3(mid.x, p.Bottom + h / 2f, mid.z), new Vector3(thick, h, len), look, stone);
                        int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.3f));
                        for (int i = 0; i < n; i += 2)   // merlons with gaps between them
                        {
                            var at = Vector3.Lerp(p.A, p.B, (i + 0.5f) / n);
                            b.Box(new Vector3(at.x, p.Top + 0.11f, at.z), new Vector3(thick + 0.04f, 0.22f, len / n * 0.95f), look, stone);
                        }
                        break;
                    }
                    case WallPiece.Part.Pillar:
                        b.Box(new Vector3(p.A.x, p.Bottom + (h + 0.06f) / 2f, p.A.z), new Vector3(thick + 0.1f, h + 0.06f, thick + 0.1f),
                              Quaternion.identity, Quantize(stone, -0.05f));
                        break;
                    case WallPiece.Part.Tower:
                    {
                        const float size = 1.0f;
                        float top = p.Top + 0.9f;
                        var rot = Quaternion.Euler(0f, R() * 10f - 5f, 0f);
                        b.Box(new Vector3(p.A.x, (p.Bottom + top) / 2f, p.A.z), new Vector3(size, top - p.Bottom, size), rot, stone);
                        b.Box(new Vector3(p.A.x, top + 0.04f, p.A.z), new Vector3(size + 0.14f, 0.08f, size + 0.14f), rot, Quantize(stone, -0.12f));
                        // dark arrow slits on all four sides
                        for (int k = 0; k < 4; k++)
                        {
                            var dir = rot * (Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward);
                            b.Box(p.A + dir * (size / 2f + 0.01f) + Vector3.up * (top - 0.45f - p.A.y),
                                  new Vector3(0.1f, 0.3f, 0.04f), Quaternion.LookRotation(dir), palette.Opening);
                        }
                        // pyramid roof
                        var roofAt = new Vector3(p.A.x, 0f, p.A.z);
                        b.Cone(roofAt, rot * Quaternion.Euler(0f, 45f, 0f), 4, size * 0.82f, top + 0.08f, top + 1.0f,
                               Quantize(palette.FortressRoof, (R() * 2f - 1f) * palette.Variation));
                        break;
                    }
                }
            }
            return b.ToMesh();
        }

        /// Which model a tile material becomes; None keeps the box.
        public static PropKind For(string material) => material switch
        {
            "tree" => PropKind.Tree,
            "pine" => PropKind.Pine,
            "oak" => PropKind.Oak,
            "dead tree" => PropKind.DeadTree,
            "bush" => PropKind.Bush,
            "rock" => PropKind.Rock,
            "rubble" => PropKind.Rubble,
            "fence" => PropKind.Fence,
            "stone wall" => PropKind.StoneWall,
            "house" => PropKind.House,
            "tower" => PropKind.Tower,
            "barn" => PropKind.Barn,
            "byre" => PropKind.Byre,
            "shed" => PropKind.Shed,
            "smithy" => PropKind.Smithy,
            "well" => PropKind.Well,
            "haystack" => PropKind.Haystack,
            _ => PropKind.None,
        };

        /// Kinds that stand as one thing over several tiles (FindBuildings joins their tiles).
        public static bool IsBuilding(PropKind k) =>
            k is PropKind.House or PropKind.Tower or PropKind.Barn or PropKind.Byre or PropKind.Shed or PropKind.Smithy
                or PropKind.Well or PropKind.Haystack;

        /// Buildings with walls and a roof (KitHouse builds them from the village kit).
        public static bool HasRoof(PropKind k) =>
            k is PropKind.House or PropKind.Barn or PropKind.Byre or PropKind.Shed or PropKind.Smithy;

        public static Mesh Build(List<Placement> props, List<Building> buildings, PropPalette palette, ColorAtlas atlas)
        {
            var b = new Builder(atlas);
            foreach (var p in props) Prop(b, p, palette);
            foreach (var h in buildings)
            {
                if (HasRoof(h.Kind)) House(b, h, palette);
                else if (h.Kind == PropKind.Tower) Tower(b, h, palette);
                else if (h.Kind == PropKind.Well) Well(b, h, palette);
                else if (h.Kind == PropKind.Haystack) Haystack(b, h);
            }
            return b.ToMesh();
        }

        // ---------- per tile ----------

        static void Prop(Builder b, Placement p, PropPalette palette)
        {
            var rng = new System.Random(p.Seed);
            float R() => (float)rng.NextDouble();
            var rot = Quaternion.Euler(0f, R() * 360f, 0f);
            float s = 0.85f + 0.4f * R();
            Color Shade(Color c) => Quantize(c, (R() * 2f - 1f) * palette.Variation);
            var at = p.Position;
            switch (p.Kind)
            {
                case PropKind.Tree:
                case PropKind.Oak:   // without the nature kit: a bigger tree
                {
                    if (p.Kind == PropKind.Oak) s *= 1.6f;
                    var leaves = Shade(palette.Leaves);
                    b.Prism(at, rot, 6, 0.09f * s, 0.06f * s, 0.55f * s, palette.Trunk);
                    b.Blob(at + rot * new Vector3(0f, 0.95f, 0f) * s, new Vector3(0.55f, 0.5f, 0.55f) * s, leaves, rng);
                    b.Blob(at + rot * new Vector3(0.18f, 1.25f, 0.05f) * s, new Vector3(0.35f, 0.32f, 0.35f) * s,
                           Quantize(leaves, 0.08f), rng);
                    break;
                }
                case PropKind.Pine:
                {
                    var needles = Shade(palette.Needles);
                    s *= 1.1f;
                    b.Prism(at, rot, 5, 0.07f * s, 0.05f * s, 0.35f * s, palette.Trunk);
                    b.Cone(at, rot, 7, 0.52f * s, 0.25f * s, 0.95f * s, needles);
                    b.Cone(at, rot, 7, 0.40f * s, 0.70f * s, 1.35f * s, Quantize(needles, 0.05f));
                    b.Cone(at, rot, 7, 0.27f * s, 1.10f * s, 1.75f * s, Quantize(needles, 0.1f));
                    break;
                }
                case PropKind.DeadTree:
                {
                    var wood = Shade(palette.DeadWood);
                    b.Prism(at, rot, 5, 0.08f * s, 0.04f * s, 1.1f * s, wood);
                    var up = at + Vector3.up * 0.6f * s;
                    b.Prism(up, rot * Quaternion.Euler(0f, 0f, 50f), 4, 0.04f * s, 0.02f * s, 0.45f * s, wood);
                    b.Prism(up + Vector3.up * 0.2f * s, rot * Quaternion.Euler(0f, 0f, -45f), 4, 0.035f * s, 0.015f * s, 0.4f * s, wood);
                    break;
                }
                case PropKind.Bush:
                {
                    var leaves = Shade(palette.BushLeaves);
                    b.Blob(at + Vector3.up * 0.22f * s, new Vector3(0.42f, 0.3f, 0.42f) * s, leaves, rng);
                    b.Blob(at + rot * new Vector3(0.22f, 0.18f, 0.1f) * s, new Vector3(0.26f, 0.22f, 0.26f) * s,
                           Quantize(leaves, 0.07f), rng);
                    break;
                }
                case PropKind.Rock:
                {
                    // inside a rock mass the boulders are big and tall (a ridge), at its edge small
                    float inner = Mathf.Clamp01((p.Links - 2) / 6f);
                    float h = Mathf.Lerp(0.45f, 1.15f, inner) * (0.8f + 0.4f * R());
                    float r = Mathf.Lerp(0.5f, 0.68f, inner) * s;
                    var stone = Shade(palette.Rock);
                    b.Blob(at + Vector3.up * h * 0.3f, new Vector3(r, h * 0.75f, r * (0.8f + 0.3f * R())), stone, rng, 0.35f);
                    if (R() < 0.45f)   // a smaller stone leaning on it
                        b.Blob(at + rot * new Vector3(0.35f, 0.1f, 0.2f) * s, new Vector3(0.28f, 0.22f, 0.25f) * s,
                               Quantize(stone, -0.08f), rng, 0.35f);
                    if (R() < 0.25f)   // moss on top
                        b.Blob(at + Vector3.up * h * 0.8f, new Vector3(r * 0.55f, 0.08f, r * 0.5f), Shade(palette.Moss), rng, 0.3f);
                    break;
                }
                case PropKind.Pebbles:   // a few small stones at the edge of a road or a beach
                {
                    int n = 2 + rng.Next(3);
                    for (int i = 0; i < n; i++)
                    {
                        var off = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.45f;
                        float r = 0.045f + 0.07f * R();
                        var stone = Quantize(Color.Lerp(palette.Rock, Color.white, 0.12f), (R() * 2f - 1f) * 0.12f);
                        b.Blob(at + off + Vector3.up * r * 0.25f, new Vector3(r, r * 0.6f, r * (0.8f + 0.3f * R())), stone, rng, 0.4f);
                    }
                    break;
                }
                case PropKind.Reeds:   // a clump of thin leaning blades, some with a brown head
                {
                    var green = Quantize(Color.Lerp(palette.BushLeaves, new Color(0.62f, 0.62f, 0.3f), 0.35f), (R() * 2f - 1f) * 0.1f);
                    int n = 6 + rng.Next(5);
                    for (int i = 0; i < n; i++)
                    {
                        var off = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.32f;
                        float h = (0.38f + 0.3f * R()) * s;
                        var lean = Quaternion.Euler((R() - 0.5f) * 26f, R() * 360f, (R() - 0.5f) * 26f);
                        var blade = Quantize(green, (R() * 2f - 1f) * 0.08f);
                        b.Prism(at + off, lean, 3, 0.022f, 0.004f, h, blade);
                        if (R() < 0.3f)   // a cattail head
                            b.Prism(at + off + lean * Vector3.up * h * 0.72f, lean, 5, 0.03f, 0.028f, 0.11f, Quantize(palette.Trunk, -0.05f));
                    }
                    break;
                }
                case PropKind.Rubble:
                {
                    int n = 3 + rng.Next(3);
                    for (int i = 0; i < n; i++)
                    {
                        var off = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.75f;
                        float r = 0.1f + 0.12f * R();
                        b.Blob(at + off + Vector3.up * r * 0.3f, new Vector3(r, r * 0.7f, r * 0.9f), Shade(palette.Rock), rng, 0.4f);
                    }
                    break;
                }
                case PropKind.Fence when p.Links == Woodpile:
                    WoodpileAt(b, at, palette, rng, rot);
                    break;
                case PropKind.Fence:
                {
                    var wood = Shade(palette.FenceWood);
                    if ((p.Links & NoPost) == 0)
                        b.Box(at + Vector3.up * 0.32f, new Vector3(0.1f, 0.64f, 0.1f), Quaternion.Euler(0f, R() * 20f - 10f, 0f), wood);
                    for (int i = 0; i < FenceLinks.Length; i++)
                    {
                        if ((p.Links & (1 << i)) == 0) continue;
                        var d = new Vector3(FenceLinks[i].x, 0f, -FenceLinks[i].y);   // tile y runs to -z
                        var look = Quaternion.LookRotation(d);
                        var dn = d.normalized;
                        // a woodpile at either end: the run stops at its side, on a post of its own
                        float s0 = (p.Links & NoPost) != 0 ? 0.62f : 0f, s1 = (p.Links & (ShortEnd << i)) != 0 ? 0.62f : 0f;
                        var from = at + dn * s0;
                        var span = d - dn * (s0 + s1);
                        float len = span.magnitude;
                        if (len < 0.1f) continue;
                        foreach (float y in new[] { 0.24f, 0.48f })
                            b.Box(from + span * 0.5f + Vector3.up * (y + (R() - 0.5f) * 0.04f), new Vector3(0.05f, 0.07f, len + 0.02f), look,
                                  Quantize(wood, 0.05f));
                        if (s0 > 0f) b.Box(from + Vector3.up * 0.32f, new Vector3(0.1f, 0.64f, 0.1f), Quaternion.Euler(0f, R() * 20f - 10f, 0f), wood);
                        if (s1 > 0f) b.Box(from + span + Vector3.up * 0.32f, new Vector3(0.1f, 0.64f, 0.1f), Quaternion.Euler(0f, R() * 20f - 10f, 0f), wood);
                        if (len > 1.6f)   // a long span gets a post of its own in the middle
                            b.Box(from + span * 0.5f + Vector3.up * 0.32f, new Vector3(0.09f, 0.64f, 0.09f), Quaternion.Euler(0f, R() * 20f - 10f, 0f), wood);
                    }
                    break;
                }
                case PropKind.StoneWall when (p.Links & 1) != 0:
                    Ruin(b, p, palette, rng, rot);
                    break;
                case PropKind.StoneWall:
                {
                    // three courses of two blocks, split the other way on every course, like masonry
                    float y = 0f;
                    for (int course = 0; course < 3; course++)
                    {
                        float hgt = 0.34f + 0.06f * R();
                        bool alongX = (course + p.Seed) % 2 == 0;
                        for (int k = 0; k < 2; k++)
                        {
                            float off = (k == 0 ? -0.25f : 0.25f) + (R() - 0.5f) * 0.05f;
                            var c = at + new Vector3(alongX ? off : (R() - 0.5f) * 0.05f, y + hgt / 2f, alongX ? (R() - 0.5f) * 0.05f : off);
                            var size = alongX ? new Vector3(0.47f, hgt, 0.95f) : new Vector3(0.95f, hgt, 0.47f);
                            b.Box(c, size, Quaternion.Euler(0f, R() * 4f - 2f, 0f), Shade(palette.Wall));
                        }
                        y += hgt;
                    }
                    break;
                }
            }
        }

        /// A ruined piece of wall: as many courses as still stand (Links >> 1), the top one often
        /// missing a block, stones shifted and tilted, a fallen block and rubble at the foot, moss.
        /// A woodpile over a square of two by two tiles: split logs stacked in courses, four, three,
        /// two, along one side or the other, their cut ends pale.
        static void WoodpileAt(Builder b, Vector3 at, PropPalette palette, System.Random rng, Quaternion rot)
        {
            float R() => (float)rng.NextDouble();
            bool alongX = rng.Next(2) == 0;
            var along = alongX ? Vector3.right : Vector3.forward;
            var across = alongX ? Vector3.forward : Vector3.right;
            var lie = Quaternion.FromToRotation(Vector3.up, along);
            const float r = 0.13f;
            const int sides = 6;
            int[] courses = { 5, 4, 3, 2 };
            for (int c = 0; c < courses.Length; c++)
                for (int i = 0; i < courses[c]; i++)
                {
                    float off = (i - (courses[c] - 1) / 2f) * r * 2.05f;
                    float len = 1.55f + 0.25f * R();
                    var mid = at + across * off + Vector3.up * (r + c * r * 1.75f) + along * (R() - 0.5f) * 0.12f;
                    var start = mid - along * len / 2f;
                    var bark = Quantize(palette.FenceWood * (0.62f + 0.12f * R()), 0.04f);
                    float rr = r * (0.88f + 0.2f * R());
                    b.Prism(start, lie, sides, rr, rr, len, bark);
                    // the cut ends
                    var cutColour = Quantize(new Color(0.78f, 0.64f, 0.44f) * (0.9f + 0.1f * R()), 0.04f);
                    foreach (var (centre, outward) in new[] { (start, -along), (start + along * len, along) })
                        for (int k = 0; k < sides; k++)
                        {
                            float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                            var d0 = lie * new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * rr;
                            var d1 = lie * new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * rr;
                            b.Tri(centre, centre + d0, centre + d1, centre - outward, cutColour);
                        }
                }
        }

        /// Where the blocks fallen off the ruined walls lie (world), so nothing else is put on them.
        public static readonly List<Vector3> Fallen = new();

        static void Ruin(Builder b, Placement p, PropPalette palette, System.Random rng, Quaternion rot)
        {
            float R() => (float)rng.NextDouble();
            Color Stone() => Quantize(palette.Wall, (R() * 2f - 1f) * palette.Variation - 0.05f * R());
            var at = p.Position;
            int courses = p.Links >> 1;
            float y = 0f;
            if (courses == 0)   // only the footing is left
                b.Box(at + Vector3.up * 0.07f, new Vector3(0.9f, 0.14f, 0.9f), Quaternion.Euler(0f, R() * 8f - 4f, 0f), Stone());
            for (int course = 0; course < courses; course++)
            {
                float hgt = 0.32f + 0.08f * R();
                bool alongX = (course + p.Seed) % 2 == 0;
                bool top = course == courses - 1;
                int skip = top && R() < 0.45f ? rng.Next(2) : -1;   // a block gone from the top course
                for (int k = 0; k < 2; k++)
                {
                    if (k == skip) continue;
                    float off = (k == 0 ? -0.25f : 0.25f) + (R() - 0.5f) * 0.1f;
                    float side = (R() - 0.5f) * 0.12f;
                    var c = at + new Vector3(alongX ? off : side, y + hgt / 2f, alongX ? side : off);
                    var size = alongX ? new Vector3(0.46f, hgt, 0.93f) : new Vector3(0.93f, hgt, 0.46f);
                    // the higher, the looser the stones sit
                    float loose = top ? 7f : 2.5f;
                    var tilt = Quaternion.Euler((R() - 0.5f) * loose, R() * 10f - 5f, (R() - 0.5f) * loose);
                    b.Box(c, size, tilt, Stone());
                    if (top && R() < 0.3f)   // moss on what is left on top: a few low cushions toward one edge, muted
                    {
                        var moss = Color.Lerp(palette.Moss, palette.Wall * 0.55f, 0.35f);
                        int n = 2 + rng.Next(2);
                        var edge = new Vector3((R() - 0.5f) * size.x * 0.6f, 0f, (R() - 0.5f) * size.z * 0.6f);
                        for (int q = 0; q < n; q++)
                        {
                            float r = 0.07f + R() * 0.08f;
                            var spot = edge + new Vector3((R() - 0.5f) * 0.18f, 0f, (R() - 0.5f) * 0.18f);
                            b.Blob(c + spot + Vector3.up * (hgt / 2f - 0.005f), new Vector3(r, 0.025f, r * (0.7f + 0.4f * R())),
                                   Quantize(moss, (R() * 2f - 1f) * palette.Variation), rng, 0.3f);
                        }
                    }
                }
                y += hgt;
            }
            if (R() < 0.35f)   // a block fallen off, lying askew by the wall
            {
                var dir = rot * Vector3.forward;
                Fallen.Add(at + dir * 0.55f);
                b.Box(at + dir * 0.55f + Vector3.up * 0.12f, new Vector3(0.42f, 0.3f, 0.6f),
                      rot * Quaternion.Euler(R() * 30f - 15f, R() * 40f, 20f + R() * 25f), Stone());
            }
            int pebbles = rng.Next(4);
            for (int i = 0; i < pebbles; i++)
            {
                var off = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 1.1f;
                float r = 0.07f + 0.08f * R();
                b.Blob(at + off + Vector3.up * r * 0.3f, new Vector3(r, r * 0.7f, r * 0.9f), Stone(), rng, 0.4f);
            }
        }

        // ---------- buildings ----------

        static void House(Builder b, Building h, PropPalette palette)
        {
            var rng = new System.Random(h.Seed);
            float R() => (float)rng.NextDouble();
            const float inset = 0.12f, wallH = 1.05f, roofH = 0.75f, over = 0.18f;
            float x0 = h.Min.x + inset, x1 = h.Max.x - inset, z0 = h.Min.y + inset, z1 = h.Max.y - inset, g = h.Ground + h.Lift;
            var center = new Vector3((x0 + x1) / 2f, g, (z0 + z1) / 2f);
            Foundation(b, h, x0, x1, z0, z1, palette.Wall);
            if (palette.KitHouses) return;
            var wall = Quantize(palette.HouseWall, (R() * 2f - 1f) * palette.Variation * 0.5f);
            var roof = Quantize(palette.Roof, (R() * 2f - 1f) * palette.Variation);
            b.Box(center + Vector3.up * wallH / 2f, new Vector3(x1 - x0, wallH, z1 - z0), Quaternion.identity, wall);

            // gable roof, ridge along the longer side
            bool ridgeX = x1 - x0 >= z1 - z0;
            float eave = g + wallH - 0.05f, ridge = g + wallH + roofH;
            var inside = center + Vector3.up * wallH;
            var gableUv = wall;
            if (ridgeX)
            {
                float zc = center.z;
                b.Quad(new(x0 - over, eave, z0 - over), new(x1 + over, eave, z0 - over), new(x1 + over, ridge, zc), new(x0 - over, ridge, zc), inside, roof);
                b.Quad(new(x0 - over, eave, z1 + over), new(x1 + over, eave, z1 + over), new(x1 + over, ridge, zc), new(x0 - over, ridge, zc), inside, Quantize(roof, -0.1f));
                b.Tri(new(x0, g + wallH, z0), new(x0, g + wallH, z1), new(x0, ridge - 0.04f, zc), inside, gableUv);
                b.Tri(new(x1, g + wallH, z0), new(x1, g + wallH, z1), new(x1, ridge - 0.04f, zc), inside, gableUv);
            }
            else
            {
                float xc = center.x;
                b.Quad(new(x0 - over, eave, z0 - over), new(x0 - over, eave, z1 + over), new(xc, ridge, z1 + over), new(xc, ridge, z0 - over), inside, roof);
                b.Quad(new(x1 + over, eave, z0 - over), new(x1 + over, eave, z1 + over), new(xc, ridge, z1 + over), new(xc, ridge, z0 - over), inside, Quantize(roof, -0.1f));
                b.Tri(new(x0, g + wallH, z0), new(x1, g + wallH, z0), new(xc, ridge - 0.04f, z0), inside, gableUv);
                b.Tri(new(x0, g + wallH, z1), new(x1, g + wallH, z1), new(xc, ridge - 0.04f, z1), inside, gableUv);
            }

            // chimney, a door and two windows on the long side facing south (-z) or east (+x)
            var chim = new Vector3(Mathf.Lerp(x0, x1, ridgeX ? 0.75f : 0.3f), ridge - 0.1f, Mathf.Lerp(z0, z1, ridgeX ? 0.3f : 0.75f));
            b.Box(chim, new Vector3(0.18f, 0.55f, 0.18f), Quaternion.identity, Quantize(palette.Wall, -0.1f));
            Vector3 face = ridgeX ? new Vector3(center.x, g, z0) : new Vector3(x1, g, center.z);
            var outward = ridgeX ? Vector3.back : Vector3.right;
            var along = ridgeX ? Vector3.right : Vector3.forward;
            var look = Quaternion.LookRotation(outward);
            float len = ridgeX ? x1 - x0 : z1 - z0;
            b.Box(face + outward * 0.02f + Vector3.up * 0.33f, new Vector3(0.32f, 0.62f, 0.06f), look, palette.Trunk);
            foreach (float k in new[] { -0.32f, 0.32f })
                b.Box(face + along * (k * len) + outward * 0.02f + Vector3.up * 0.68f, new Vector3(0.24f, 0.22f, 0.05f), look, palette.Opening);
        }

        static void Tower(Builder b, Building h, PropPalette palette)
        {
            float g = h.Ground + h.Lift;
            var c = new Vector3((h.Min.x + h.Max.x) / 2f, g, (h.Min.y + h.Max.y) / 2f);
            float r = Mathf.Min(h.Max.x - h.Min.x, h.Max.y - h.Min.y) * 0.45f;
            Foundation(b, h, c.x - r, c.x + r, c.z - r, c.z + r, Quantize(palette.TowerStone, -0.15f));
            const float bodyH = 4.6f, merlonH = 0.35f;
            const int sides = 14;
            var stone = palette.TowerStone;
            b.Prism(c, Quaternion.identity, sides, r, r * 0.88f, bodyH, stone);
            b.Disc(c + Vector3.up * bodyH, r * 0.88f, sides, Quantize(stone, -0.1f));
            // a band of darker stone and the battlement
            b.Prism(c + Vector3.up * (bodyH - 0.25f), Quaternion.identity, sides, r * 0.92f, r * 0.92f, 0.25f, Quantize(stone, -0.15f));
            for (int i = 0; i < sides; i += 2)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / sides;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                b.Box(c + dir * r * 0.88f + Vector3.up * (bodyH + merlonH / 2f), new Vector3(r * 0.32f, merlonH, 0.22f),
                      Quaternion.LookRotation(dir), stone);
            }
            // roof and the star on the spire
            float roofBase = bodyH + 0.55f, tip = roofBase + r * 2.2f;
            b.Prism(c + Vector3.up * bodyH, Quaternion.identity, 8, 0.12f, 0.12f, 0.6f, Quantize(stone, -0.2f));
            b.Cone(c, Quaternion.Euler(0f, 11f, 0f), sides, r * 0.78f, roofBase, tip, palette.TowerRoof);
            b.Prism(c + Vector3.up * tip, Quaternion.identity, 4, 0.04f, 0.03f, 0.45f, palette.Star);
            b.Star(c + Vector3.up * (tip + 0.55f), 0.28f, palette.Star);

            // door toward the tower door tile, windows spiralling up
            var door = h.Door.sqrMagnitude > 0f ? h.Door.normalized : Vector3.back;
            var look = Quaternion.LookRotation(door);
            b.Box(c + door * (r - 0.02f) + Vector3.up * 0.5f, new Vector3(0.55f, 1f, 0.12f), look, palette.Trunk);
            b.Box(c + door * (r - 0.04f) + Vector3.up * 1.02f, new Vector3(0.6f, 0.12f, 0.14f), look, Quantize(stone, -0.2f));
            for (int i = 0; i < 4; i++)
            {
                var dir = Quaternion.Euler(0f, 70f + i * 95f, 0f) * door;
                float y = 1.6f + i * 0.75f;
                float rr = Mathf.Lerp(r, r * 0.88f, y / bodyH);
                b.Box(c + dir * (rr - 0.02f) + Vector3.up * y, new Vector3(0.22f, 0.38f, 0.1f), Quaternion.LookRotation(dir), palette.Opening);
            }
        }

        /// Stone under a building on a slope, from the lowest ground up to where its floor is.
        static void Foundation(Builder b, Building h, float x0, float x1, float z0, float z1, Color color)
        {
            if (h.Lift < 0.02f) return;
            float bottom = h.Ground - 0.1f, top = h.Ground + h.Lift + 0.02f;
            b.Box(new Vector3((x0 + x1) / 2f, (bottom + top) / 2f, (z0 + z1) / 2f),
                  new Vector3(x1 - x0 + 0.1f, top - bottom, z1 - z0 + 0.1f), Quaternion.identity, color);
        }

        /// Lighter/darker in a few steps, so the atlas does not fill up with near-identical colours.
        static Color Quantize(Color c, float k)
        {
            k = Mathf.Round(k * 20f) / 20f;
            return new Color(Mathf.Clamp01(c.r * (1f + k)), Mathf.Clamp01(c.g * (1f + k)), Mathf.Clamp01(c.b * (1f + k)), 1f);
        }

        // ---------- items ----------

        static readonly Color Wood = new(0.58f, 0.40f, 0.23f), DarkWood = new(0.36f, 0.24f, 0.14f), LightWood = new(0.80f, 0.66f, 0.44f),
                              Iron = new(0.62f, 0.64f, 0.68f), Gold = new(1f, 0.80f, 0.30f), Cloth = new(0.84f, 0.78f, 0.64f),
                              Apple = new(0.82f, 0.16f, 0.12f), Leaf = new(0.36f, 0.62f, 0.26f), WaterTop = new(0.30f, 0.56f, 0.82f),
                              Crust = new(0.80f, 0.54f, 0.26f), RopeColor = new(0.74f, 0.62f, 0.42f), Flame = new(1f, 0.62f, 0.16f),
                              Glow = new(1f, 0.88f, 0.50f), Sack = new(0.56f, 0.40f, 0.24f);

        /// A small low-poly model of a quest item (the generator's names: "apple", "bucket of water",
        /// "key 2"...), standing at the origin on y = 0; an unknown name gets a crate.
        public static Mesh BuildItem(string name, int seed, ColorAtlas atlas)
        {
            var b = new Builder(atlas);
            var rng = new System.Random(seed);
            var id = Quaternion.identity;
            var flat = Quaternion.Euler(0f, 0f, -90f);                // a post lying along +x
            void Lying(float x0, float y, float z, int n, float r0, float r1, float len, Color c) =>
                b.Prism(new Vector3(x0, y, z), flat, n, r0, r1, len, c);
            switch (name.StartsWith("key") ? "key" : name)
            {
                case "apple":
                    b.Blob(new Vector3(0f, 0.11f, 0f), new Vector3(0.12f, 0.11f, 0.12f), Apple, rng, 0.08f);
                    b.Prism(new Vector3(0f, 0.2f, 0f), id, 4, 0.012f, 0.01f, 0.06f, DarkWood);
                    b.Blob(new Vector3(0.035f, 0.245f, 0f), new Vector3(0.045f, 0.012f, 0.025f), Leaf, rng, 0.1f);
                    break;
                case "bucket":
                case "bucket of water":
                    b.Prism(Vector3.zero, id, 10, 0.15f, 0.19f, 0.3f, Wood);
                    b.Disc(new Vector3(0f, name == "bucket" ? 0.29f : 0.25f, 0f), name == "bucket" ? 0.185f : 0.18f, 10,
                           name == "bucket" ? DarkWood : WaterTop);
                    foreach (float y in new[] { 0.05f, 0.23f })
                        b.Prism(new Vector3(0f, y, 0f), id, 10, 0.158f + y * 0.133f, 0.16f + (y + 0.03f) * 0.133f, 0.03f, Iron);
                    for (int i = 0; i <= 8; i++)   // the handle, an arc of small links
                    {
                        float a = Mathf.PI * i / 8f;
                        b.Box(new Vector3(Mathf.Cos(a) * 0.19f, 0.3f + Mathf.Sin(a) * 0.14f, 0f), Vector3.one * 0.028f, id, Iron);
                    }
                    break;
                case "key":
                    for (int i = 0; i < 10; i++)   // the bow, a ring
                    {
                        float a = Mathf.PI * 2f * i / 10f;
                        b.Box(new Vector3(-0.16f + Mathf.Cos(a) * 0.08f, 0.025f, Mathf.Sin(a) * 0.08f), new Vector3(0.05f, 0.05f, 0.05f),
                              Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Gold);
                    }
                    b.Box(new Vector3(0.06f, 0.025f, 0f), new Vector3(0.3f, 0.045f, 0.045f), id, Gold);
                    b.Box(new Vector3(0.17f, 0.025f, 0.055f), new Vector3(0.045f, 0.045f, 0.07f), id, Gold);
                    b.Box(new Vector3(0.1f, 0.025f, 0.045f), new Vector3(0.035f, 0.045f, 0.05f), id, Gold);
                    break;
                case "rag":
                    b.Blob(new Vector3(0f, 0.03f, 0f), new Vector3(0.18f, 0.03f, 0.13f), Cloth, rng, 0.3f);
                    b.Blob(new Vector3(0.08f, 0.05f, 0.05f), new Vector3(0.09f, 0.035f, 0.08f), Cloth * 0.9f, rng, 0.3f);
                    b.Blob(new Vector3(-0.07f, 0.045f, -0.04f), new Vector3(0.07f, 0.03f, 0.06f), Cloth * 0.95f, rng, 0.3f);
                    break;
                case "rope":
                    for (int layer = 0; layer < 2; layer++)
                    for (int i = 0; i < 14 - layer * 4; i++)
                    {
                        float a = Mathf.PI * 2f * i / (14 - layer * 4), r = 0.13f - layer * 0.04f;
                        b.Blob(new Vector3(Mathf.Cos(a) * r, 0.04f + layer * 0.05f, Mathf.Sin(a) * r), new Vector3(0.05f, 0.04f, 0.05f),
                               RopeColor * (layer == 0 ? 1f : 1.06f), rng, 0.1f);
                    }
                    break;
                case "stick":
                    Lying(-0.28f, 0.035f, 0f, 5, 0.035f, 0.022f, 0.56f, Wood);
                    b.Prism(new Vector3(0.05f, 0.04f, 0f), Quaternion.Euler(-60f, 0f, -90f), 4, 0.018f, 0.01f, 0.16f, Wood);
                    break;
                case "axe":
                    Lying(-0.25f, 0.03f, 0f, 6, 0.026f, 0.022f, 0.5f, Wood);
                    b.Box(new Vector3(0.2f, 0.04f, 0.05f), new Vector3(0.1f, 0.05f, 0.16f), id, Iron);
                    break;
                case "sword":
                    b.Box(new Vector3(0.12f, 0.02f, 0f), new Vector3(0.46f, 0.02f, 0.07f), id, Iron);
                    b.Box(new Vector3(-0.13f, 0.03f, 0f), new Vector3(0.04f, 0.04f, 0.2f), id, Gold);
                    Lying(-0.27f, 0.025f, 0f, 6, 0.022f, 0.022f, 0.13f, DarkWood);
                    b.Blob(new Vector3(-0.29f, 0.03f, 0f), Vector3.one * 0.035f, Gold, rng, 0.05f);
                    break;
                case "torch":
                    Lying(-0.22f, 0.03f, 0f, 5, 0.025f, 0.03f, 0.4f, Wood);
                    b.Blob(new Vector3(0.2f, 0.05f, 0f), new Vector3(0.07f, 0.06f, 0.06f), Cloth * 0.7f, rng, 0.2f);
                    b.Blob(new Vector3(0.24f, 0.08f, 0f), new Vector3(0.04f, 0.05f, 0.04f), Flame, rng, 0.2f);
                    break;
                case "lantern":
                    b.Box(new Vector3(0f, 0.13f, 0f), new Vector3(0.12f, 0.17f, 0.12f), id, Glow);
                    foreach (var (x, z) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                        b.Box(new Vector3(x * 0.065f, 0.13f, z * 0.065f), new Vector3(0.025f, 0.2f, 0.025f), id, DarkWood);
                    b.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.16f, 0.04f, 0.16f), id, DarkWood);
                    b.Cone(Vector3.zero, Quaternion.Euler(0f, 45f, 0f), 4, 0.11f, 0.23f, 0.3f, DarkWood);
                    b.Box(new Vector3(0f, 0.33f, 0f), new Vector3(0.06f, 0.03f, 0.015f), id, Iron);
                    break;
                case "bread":
                    b.Blob(new Vector3(0f, 0.07f, 0f), new Vector3(0.18f, 0.07f, 0.1f), Crust, rng, 0.08f);
                    for (int i = -1; i <= 1; i++)
                        b.Box(new Vector3(i * 0.07f, 0.135f, 0f), new Vector3(0.02f, 0.01f, 0.09f), Quaternion.Euler(0f, 25f, 0f), Crust * 1.2f);
                    break;
                case "shovel":
                    Lying(-0.3f, 0.03f, 0f, 6, 0.025f, 0.022f, 0.5f, Wood);
                    b.Box(new Vector3(-0.31f, 0.03f, 0f), new Vector3(0.04f, 0.04f, 0.12f), id, Wood);
                    b.Box(new Vector3(0.28f, 0.02f, 0f), new Vector3(0.18f, 0.02f, 0.16f), id, Iron);
                    break;
                case "flute":
                    Lying(-0.2f, 0.025f, 0f, 6, 0.022f, 0.022f, 0.4f, LightWood);
                    for (int i = 0; i < 5; i++)
                        b.Box(new Vector3(-0.05f + i * 0.045f, 0.047f, 0f), new Vector3(0.015f, 0.004f, 0.015f), id, DarkWood);
                    break;
                case "purse of gold":
                    b.Blob(new Vector3(0f, 0.1f, 0f), new Vector3(0.12f, 0.1f, 0.12f), Sack, rng, 0.12f);
                    b.Blob(new Vector3(0f, 0.21f, 0f), new Vector3(0.05f, 0.04f, 0.05f), Sack * 0.85f, rng, 0.1f);
                    for (int i = 0; i < 4; i++)
                        b.Prism(new Vector3(0.12f + i * 0.04f, 0f, -0.06f + i * 0.04f), id, 8, 0.035f, 0.035f, 0.015f + i * 0.008f, Gold);
                    break;
                case "flour":
                    b.Blob(new Vector3(0f, 0.16f, 0f), new Vector3(0.15f, 0.17f, 0.13f), Cloth * 1.08f, rng, 0.1f);
                    b.Blob(new Vector3(0f, 0.33f, 0f), new Vector3(0.05f, 0.04f, 0.05f), DarkWood, rng, 0.1f);
                    b.Blob(new Vector3(0.16f, 0.02f, 0.06f), new Vector3(0.07f, 0.025f, 0.06f), Color.white * 0.95f, rng, 0.2f);
                    break;
                default:   // something the models do not know yet: a crate
                    b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(0.28f, 0.28f, 0.28f), id, Wood);
                    b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(0.3f, 0.06f, 0.3f), id, DarkWood);
                    break;
            }
            return b.ToMesh();
        }

        // ---------- obstacles ----------

        static readonly Color Bark = new(0.42f, 0.29f, 0.18f), Foliage = new(0.30f, 0.52f, 0.22f), Thorn = new(0.20f, 0.30f, 0.14f),
                              Berry = new(0.62f, 0.10f, 0.16f), Web = new(0.93f, 0.93f, 0.90f), Stone = new(0.56f, 0.55f, 0.52f),
                              Dark = new(0.06f, 0.06f, 0.07f), TrollSkin = new(0.48f, 0.60f, 0.36f), GiantSkin = new(0.92f, 0.72f, 0.58f),
                              Tunic = new(0.40f, 0.30f, 0.50f), Ember = new(1f, 0.82f, 0.30f);

        /// A rough low-poly model of a passage obstacle (the generator's names: "fallen tree",
        /// "hungry troll"...), standing at the origin on y = 0, across the passage along x (about two
        /// tiles wide). An unknown name gets a pile of crates.
        public static Mesh BuildObstacle(string name, int seed, ColorAtlas atlas)
        {
            var b = new Builder(atlas);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var id = Quaternion.identity;
            var alongX = Quaternion.Euler(0f, 0f, -90f);   // a post lying along +x
            switch (name)
            {
                case "fallen tree":
                    b.Prism(new Vector3(-1.1f, 0.18f, 0f), alongX, 8, 0.2f, 0.15f, 2.3f, Bark);
                    b.Blob(new Vector3(-1.15f, 0.25f, 0f), new Vector3(0.18f, 0.35f, 0.35f), Bark * 0.85f, rng, 0.35f);   // roots
                    b.Prism(new Vector3(0.3f, 0.3f, 0f), Quaternion.Euler(40f, 0f, -50f), 5, 0.06f, 0.03f, 0.6f, Bark);
                    b.Prism(new Vector3(0.7f, 0.25f, 0f), Quaternion.Euler(-35f, 0f, -60f), 5, 0.05f, 0.03f, 0.5f, Bark);
                    b.Blob(new Vector3(1.25f, 0.4f, 0.1f), new Vector3(0.45f, 0.35f, 0.45f), Foliage, rng);
                    b.Blob(new Vector3(0.9f, 0.55f, -0.25f), new Vector3(0.3f, 0.25f, 0.3f), Foliage * 0.9f, rng);
                    break;
                case "bramble thicket":
                    for (int i = 0; i < 6; i++)
                    {
                        var c = new Vector3(-0.9f + i * 0.36f, 0.3f + R() * 0.15f, (R() - 0.5f) * 0.4f);
                        b.Blob(c, new Vector3(0.35f, 0.32f + R() * 0.12f, 0.35f), Thorn * (0.9f + 0.2f * R()), rng, 0.3f);
                        for (int k = 0; k < 3; k++)   // thorns
                        {
                            var dir = Quaternion.Euler(R() * 360f, R() * 360f, 0f);
                            b.Cone(c + dir * Vector3.up * 0.25f, dir, 4, 0.03f, 0f, 0.14f, new Color(0.45f, 0.38f, 0.25f));
                        }
                        if (R() < 0.6f) b.Blob(c + new Vector3(0.15f, 0.2f, 0.2f), Vector3.one * 0.04f, Berry, rng, 0.1f);
                    }
                    break;
                case "giant cobweb":
                {
                    b.Prism(new Vector3(-1f, 0f, 0f), id, 5, 0.07f, 0.05f, 1.8f, Bark);
                    b.Prism(new Vector3(1f, 0f, 0f), id, 5, 0.07f, 0.05f, 1.8f, Bark);
                    var hub = new Vector3(0f, 0.95f, 0f);
                    for (int i = 0; i < 8; i++)   // spokes
                    {
                        float a = i * Mathf.PI / 4f;
                        var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        b.Box(hub + d * 0.45f, new Vector3(0.9f, 0.015f, 0.015f), Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg), Web);
                    }
                    foreach (float r in new[] { 0.25f, 0.5f, 0.75f })   // rings, as straight threads between spokes
                        for (int i = 0; i < 8; i++)
                        {
                            float a0 = i * Mathf.PI / 4f, a1 = (i + 1) * Mathf.PI / 4f;
                            var p0 = hub + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * r;
                            var p1 = hub + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * r;
                            var d = p1 - p0;
                            b.Box((p0 + p1) / 2f, new Vector3(d.magnitude, 0.012f, 0.012f),
                                  Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Web);
                        }
                    b.Blob(hub + new Vector3(0.2f, 0.15f, -0.03f), new Vector3(0.09f, 0.07f, 0.07f), Dark, rng, 0.1f);   // the spider
                    break;
                }
                case "dark tunnel":
                    b.Box(new Vector3(-0.8f, 0.7f, 0f), new Vector3(0.4f, 1.4f, 0.6f), Quaternion.Euler(0f, 0f, 4f), Stone);
                    b.Box(new Vector3(0.8f, 0.7f, 0f), new Vector3(0.4f, 1.4f, 0.6f), Quaternion.Euler(0f, 0f, -4f), Stone * 0.95f);
                    b.Box(new Vector3(0f, 1.5f, 0f), new Vector3(2.1f, 0.35f, 0.7f), id, Stone * 0.9f);
                    b.Box(new Vector3(0f, 0.65f, 0.2f), new Vector3(1.25f, 1.3f, 0.1f), id, Dark);   // the black mouth
                    for (int i = 0; i < 4; i++)
                        b.Blob(new Vector3(-1.1f + i * 0.73f, 1.75f, (R() - 0.5f) * 0.3f), new Vector3(0.35f, 0.25f, 0.35f), Stone, rng, 0.3f);
                    break;
                case "roaring bonfire":
                    for (int i = 0; i < 8; i++)   // a ring of stones
                    {
                        float a = i * Mathf.PI / 4f;
                        b.Blob(new Vector3(Mathf.Cos(a) * 0.55f, 0.08f, Mathf.Sin(a) * 0.55f), new Vector3(0.13f, 0.1f, 0.13f), Stone, rng, 0.3f);
                    }
                    for (int i = 0; i < 4; i++)   // logs leaning together
                        b.Prism(new Vector3(Mathf.Cos(i * 1.57f) * 0.4f, 0f, Mathf.Sin(i * 1.57f) * 0.4f),
                                Quaternion.Euler(0f, -i * 90f, 0f) * Quaternion.Euler(0f, 0f, 45f), 5, 0.06f, 0.05f, 0.6f, Bark);
                    b.Cone(Vector3.zero, id, 6, 0.4f, 0.1f, 1.2f, Flame);
                    b.Cone(new Vector3(0.12f, 0f, 0.05f), Quaternion.Euler(0f, 30f, 0f), 5, 0.25f, 0.2f, 1.45f, Ember);
                    b.Cone(new Vector3(-0.15f, 0f, -0.05f), Quaternion.Euler(0f, 60f, 0f), 5, 0.2f, 0.15f, 0.95f, Ember);
                    break;
                case "hungry troll":   // sitting across the road, hands on the belly, a club by its side
                    b.Blob(new Vector3(0f, 0.65f, 0f), new Vector3(0.62f, 0.6f, 0.5f), TrollSkin, rng, 0.08f);
                    b.Blob(new Vector3(0f, 1.4f, 0.05f), new Vector3(0.32f, 0.3f, 0.3f), TrollSkin * 1.05f, rng, 0.1f);
                    b.Blob(new Vector3(0f, 1.36f, -0.28f), new Vector3(0.1f, 0.12f, 0.12f), TrollSkin * 0.9f, rng, 0.1f);   // the nose
                    b.Box(new Vector3(-0.11f, 1.5f, -0.24f), new Vector3(0.06f, 0.05f, 0.02f), id, Dark);
                    b.Box(new Vector3(0.11f, 1.5f, -0.24f), new Vector3(0.06f, 0.05f, 0.02f), id, Dark);
                    b.Blob(new Vector3(-0.75f, 0.6f, -0.1f), new Vector3(0.18f, 0.45f, 0.18f), TrollSkin * 0.95f, rng, 0.1f);   // arms
                    b.Blob(new Vector3(0.75f, 0.6f, -0.1f), new Vector3(0.18f, 0.45f, 0.18f), TrollSkin * 0.95f, rng, 0.1f);
                    b.Blob(new Vector3(-0.35f, 0.18f, -0.45f), new Vector3(0.22f, 0.18f, 0.3f), TrollSkin * 0.9f, rng, 0.1f);  // feet
                    b.Blob(new Vector3(0.35f, 0.18f, -0.45f), new Vector3(0.22f, 0.18f, 0.3f), TrollSkin * 0.9f, rng, 0.1f);
                    b.Box(new Vector3(0f, 0.45f, -0.05f), new Vector3(1.0f, 0.25f, 0.85f), id, new Color(0.45f, 0.33f, 0.2f));   // loincloth
                    b.Prism(new Vector3(1.1f, 0.12f, 0.2f), Quaternion.Euler(0f, 20f, -80f), 6, 0.08f, 0.16f, 0.9f, Bark);   // club
                    break;
                case "rockfall":
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -0.9f + R() * 1.8f, s = 0.2f + R() * 0.3f;
                        b.Blob(new Vector3(x, s * (0.5f + (1f - Mathf.Abs(x)) * 1.2f), (R() - 0.5f) * 0.6f), new Vector3(s, s * 0.8f, s), Stone * (0.85f + 0.25f * R()), rng, 0.35f);
                    }
                    break;
                case "sheer cliff":
                    for (int i = 0; i < 5; i++)
                    {
                        float h = 1.4f + R() * 0.9f;
                        b.Blob(new Vector3(-1f + i * 0.5f, h * 0.5f, (R() - 0.5f) * 0.2f), new Vector3(0.35f, h * 0.55f, 0.4f), Stone * (0.85f + 0.2f * R()), rng, 0.25f);
                    }
                    break;
                case "sleeping giant":   // lying along the road block, snoring
                    b.Blob(new Vector3(0f, 0.4f, 0f), new Vector3(0.85f, 0.38f, 0.45f), Tunic, rng, 0.08f);
                    b.Blob(new Vector3(-1.1f, 0.38f, 0f), new Vector3(0.32f, 0.3f, 0.3f), GiantSkin, rng, 0.08f);
                    b.Blob(new Vector3(-1.15f, 0.62f, 0f), new Vector3(0.3f, 0.12f, 0.3f), Bark, rng, 0.15f);   // hair
                    b.Blob(new Vector3(-1.3f, 0.3f, 0f), new Vector3(0.12f, 0.14f, 0.18f), GiantSkin * 0.95f, rng, 0.1f);   // nose up
                    b.Blob(new Vector3(0.95f, 0.22f, 0.18f), new Vector3(0.35f, 0.18f, 0.15f), new Color(0.35f, 0.3f, 0.45f), rng, 0.1f);   // legs
                    b.Blob(new Vector3(0.95f, 0.22f, -0.18f), new Vector3(0.35f, 0.18f, 0.15f), new Color(0.35f, 0.3f, 0.45f), rng, 0.1f);
                    b.Blob(new Vector3(1.35f, 0.3f, 0.2f), new Vector3(0.12f, 0.2f, 0.1f), Bark, rng, 0.1f);   // boots
                    b.Blob(new Vector3(1.35f, 0.3f, -0.2f), new Vector3(0.12f, 0.2f, 0.1f), Bark, rng, 0.1f);
                    b.Blob(new Vector3(0.05f, 0.8f, 0f), new Vector3(0.28f, 0.12f, 0.2f), GiantSkin, rng, 0.1f);   // hands on the belly
                    break;
                case "locked gate":
                case "bolted gate":
                    b.Prism(new Vector3(-1.05f, 0f, 0f), id, 6, 0.1f, 0.09f, 1.5f, Bark);
                    b.Prism(new Vector3(1.05f, 0f, 0f), id, 6, 0.1f, 0.09f, 1.5f, Bark);
                    for (int i = 0; i < 7; i++)   // planks
                        b.Box(new Vector3(-0.9f + i * 0.3f, 0.65f, 0f), new Vector3(0.26f, 1.2f + (i % 2) * 0.08f, 0.06f), id, Wood * (0.92f + 0.12f * R()));
                    foreach (float y in new[] { 0.3f, 1.0f })
                        b.Box(new Vector3(0f, y, -0.05f), new Vector3(2.05f, 0.12f, 0.05f), id, DarkWood);
                    if (name == "locked gate")
                    {
                        b.Box(new Vector3(0f, 0.65f, -0.07f), new Vector3(0.14f, 0.16f, 0.06f), id, Gold);   // the lock
                        b.Box(new Vector3(0f, 0.76f, -0.07f), new Vector3(0.08f, 0.08f, 0.03f), id, Iron);
                    }
                    else   // barred from the far side: a beam across it there
                        b.Box(new Vector3(0f, 0.7f, 0.08f), new Vector3(2.2f, 0.14f, 0.1f), Quaternion.Euler(0f, 0f, 3f), DarkWood);
                    break;
                default:
                    b.Box(new Vector3(-0.4f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 0.5f), Quaternion.Euler(0f, 8f, 0f), Wood);
                    b.Box(new Vector3(0.3f, 0.2f, 0.1f), new Vector3(0.4f, 0.4f, 0.4f), Quaternion.Euler(0f, -12f, 0f), Wood * 0.9f);
                    break;
            }
            return b.ToMesh();
        }

        // ---------- the village's yard things ----------

        static readonly Color WellStone = new(0.58f, 0.55f, 0.50f), DeepWater = new(0.05f, 0.09f, 0.10f);

        /// A draw well: a hollow ring of stone with a coping on top, the shaft dark inside with the
        /// water down in it, two posts with a windlass and a bucket, a little board roof.
        static void Well(Builder b, Building h, PropPalette palette)
        {
            var rng = new System.Random(h.Seed);
            float R() => (float)rng.NextDouble();
            var c = new Vector3((h.Min.x + h.Max.x) / 2f, h.Ground, (h.Min.y + h.Max.y) / 2f);
            var id = Quaternion.identity;
            float lift = h.Lift, top = 0.72f + lift;
            const int n = 12;
            const float outer = 0.74f, inner = 0.52f;
            Vector3 Dir(int i) => new(Mathf.Cos(i * Mathf.PI * 2f / n), 0f, Mathf.Sin(i * Mathf.PI * 2f / n));
            Vector3 Dir8(int i) => new(Mathf.Cos(i * Mathf.PI / 4f), 0f, Mathf.Sin(i * Mathf.PI / 4f));
            for (int i = 0; i < n; i++)
            {
                Vector3 d0 = Dir(i), d1 = Dir(i + 1), mid = (d0 + d1).normalized;
                var stone = Quantize(WellStone * (0.9f + 0.2f * R()), 0.04f);
                // the outside, from below the ground up to the coping
                b.Quad(c + d0 * outer + Vector3.down * 0.2f, c + d0 * outer + Vector3.up * top, c + d1 * outer + Vector3.up * top,
                       c + d1 * outer + Vector3.down * 0.2f, c, stone);
                // the inside, darker the deeper, facing the middle
                var shaft = Color.Lerp(WellStone * 0.55f, DeepWater, 0.35f);
                b.Quad(c + d0 * inner + Vector3.up * (lift + 0.1f), c + d0 * inner + Vector3.up * top, c + d1 * inner + Vector3.up * top,
                       c + d1 * inner + Vector3.up * (lift + 0.1f), c + mid * 3f, shaft);
                // the coping: a flat stone across the wall's top, a little proud of both faces
                float up = top + 0.06f + 0.02f * R();
                Vector3 o0 = c + d0 * (outer + 0.05f), o1 = c + d1 * (outer + 0.05f), i0 = c + d0 * (inner - 0.04f), i1 = c + d1 * (inner - 0.04f);
                var cap = Quantize(WellStone * (1.05f + 0.1f * R()), 0.04f);
                b.Quad(i0 + Vector3.up * up, o0 + Vector3.up * up, o1 + Vector3.up * up, i1 + Vector3.up * up, c + Vector3.down, cap);
                b.Quad(o0 + Vector3.up * top, o0 + Vector3.up * up, o1 + Vector3.up * up, o1 + Vector3.up * top, c, cap * 0.9f);
                b.Quad(i0 + Vector3.up * top, i0 + Vector3.up * up, i1 + Vector3.up * up, i1 + Vector3.up * top, c + mid * 3f, cap * 0.8f);
            }
            // the water: a dark disc just above the ground (below it the ground would hide it), the
            // shaft's dark walls make it read as deep
            b.Disc(c + Vector3.up * (lift + 0.12f), inner + 0.01f, n, DeepWater);
            foreach (float side in new[] { -1f, 1f })
                b.Box(c + new Vector3(side * 0.66f, (1.7f + lift) / 2f + 0.3f, 0f), new Vector3(0.11f, 1.7f + lift - 0.6f, 0.11f), id, DarkWood);
            b.Prism(c + new Vector3(-0.66f, 1.3f + lift, 0f), Quaternion.Euler(0f, 0f, -90f), 6, 0.06f, 0.06f, 1.32f, Wood);   // the windlass
            b.Prism(c + new Vector3(0f, 0.67f + lift, 0f), id, 4, 0.012f, 0.012f, 0.63f, RopeColor);
            // the bucket, half way down: open at the top, so its far wall shows from inside too
            var pail = c + new Vector3(0f, 0.42f + lift, 0f);
            b.Prism(pail, id, 8, 0.11f, 0.13f, 0.15f, Wood);
            for (int i = 0; i < 8; i++)
            {
                Vector3 d0 = Dir8(i), d1 = Dir8(i + 1);
                b.Quad(pail + d0 * 0.105f + Vector3.up * 0.01f, pail + d0 * 0.125f + Vector3.up * 0.15f, pail + d1 * 0.125f + Vector3.up * 0.15f,
                       pail + d1 * 0.105f + Vector3.up * 0.01f, pail + Vector3.up * 0.08f + (d0 + d1) * 2f, Wood * 0.7f);
            }
            b.Disc(pail + Vector3.up * 0.11f, 0.118f, 8, Color.Lerp(DeepWater, WaterTop, 0.35f));   // water drawn up in it
            b.Prism(pail + Vector3.up * 0.04f, id, 8, 0.133f, 0.133f, 0.025f, DarkWood);   // its hoops
            b.Prism(pail + Vector3.up * 0.115f, id, 8, 0.128f, 0.128f, 0.02f, DarkWood);
            for (int i = 0; i < 6; i++)   // the bail, an arc from side to side up to the rope
            {
                float a0 = Mathf.PI * i / 6f, a1 = Mathf.PI * (i + 1) / 6f;
                Vector3 p0 = pail + new Vector3(Mathf.Cos(a0) * 0.125f, 0.15f + Mathf.Sin(a0) * 0.1f, 0f);
                Vector3 p1 = pail + new Vector3(Mathf.Cos(a1) * 0.125f, 0.15f + Mathf.Sin(a1) * 0.1f, 0f);
                b.Box((p0 + p1) / 2f, new Vector3((p1 - p0).magnitude, 0.012f, 0.012f), Quaternion.FromToRotation(Vector3.right, p1 - p0), DarkWood);
            }
            var roof = new Color(0.42f, 0.34f, 0.26f);   // weathered grey-brown boards, not tiles
            foreach (float side in new[] { -1f, 1f })   // two pitches over the windlass
                b.Box(c + new Vector3(0f, 1.86f + lift, side * 0.32f), new Vector3(1.6f, 0.05f, 0.76f), Quaternion.Euler(side * 30f, 0f, 0f),
                      Quantize(roof, R() * 0.06f));
        }

        static readonly Color Hay = new(0.62f, 0.54f, 0.36f);

        /// A haystack the way it is stacked in a field: wide and ragged at the foot, then a straight cone
        /// in rough courses to a point, so the rain runs off; the top course old greyer hay (the cap),
        /// two pairs of sticks crossed over it to hold it down, the stack pole out of the top, loose
        /// wisps on the ground round the foot.
        static void Haystack(Builder b, Building h)
        {
            var rng = new System.Random(h.Seed);
            float R() => (float)rng.NextDouble();
            var c = new Vector3((h.Min.x + h.Max.x) / 2f, h.Ground + h.Lift - 0.1f, (h.Min.y + h.Max.y) / 2f);
            float r = Mathf.Min(h.Max.x - h.Min.x, h.Max.y - h.Min.y) * 0.44f;
            const int n = 12;
            // the profile, from the ground up: (radius, height) as parts of r; each course juts a little
            // over the one above it (the step), the sides straight, not bellied
            var prof = new[]
            {
                (1.08f, 0f), (1.14f, 0.12f), (1.04f, 0.32f),            // the trodden, spread foot
                (1.0f, 0.62f), (0.9f, 0.66f), (0.86f, 0.98f), (0.76f, 1.02f), (0.72f, 1.34f),
                (0.62f, 1.38f), (0.58f, 1.7f),                          // courses of hay, stepping in
                (0.5f, 1.74f), (0.3f, 2.1f), (0.12f, 2.34f), (0f, 2.42f), // the cap
            };
            const int cap = 10;   // rings from here up are the cap
            var lump = new float[n];
            for (int i = 0; i < n; i++) lump[i] = 0.92f + 0.16f * R();
            float lean = (R() - 0.5f) * 0.08f;   // a stack never stands quite straight
            Vector3 P(int ring, int i)
            {
                var (rr, hh) = prof[ring];
                float a = i * Mathf.PI * 2f / n;
                float k = rr * r * (ring == prof.Length - 1 ? 1f : lump[(i + ring) % n]);
                return c + new Vector3(Mathf.Cos(a) * k + lean * hh * r, hh * r, Mathf.Sin(a) * k);
            }
            for (int ring = 0; ring < prof.Length - 1; ring++)
            {
                // the faces turn away from the axis at their own height: a course's ledge faces up
                // (one point for the whole stack turned the ledges below it face down, and the grass
                // showed through them)
                float mid = (prof[ring].Item2 + prof[ring + 1].Item2) * 0.5f * r;
                var inside = c + new Vector3(lean * mid, mid - 0.05f, 0f);
                var hay = ring >= cap ? Quantize(new Color(0.46f, 0.42f, 0.33f) * (0.92f + 0.1f * R()), 0.03f)
                                      : Quantize(Hay * (0.74f + 0.03f * Mathf.Min(ring, 7) + 0.06f * R()), 0.03f);
                for (int i = 0; i < n; i++)
                {
                    if (ring == prof.Length - 2) b.Tri(P(ring, i), P(ring, i + 1), P(ring + 1, 0), inside, hay);
                    else b.Quad(P(ring, i), P(ring, i + 1), P(ring + 1, i + 1), P(ring + 1, i), inside, hay);
                }
            }
            var top = P(prof.Length - 1, 0);
            // two pairs of sticks crossed over the cap, from low on its sides to just past the top
            float turn = R() * Mathf.PI;
            for (int pair = 0; pair < 2; pair++)
                foreach (float side in new[] { -1f, 1f })
                {
                    float a = turn + pair * Mathf.PI / 2f;
                    var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * side;
                    var foot = c + outward * (prof[cap].Item1 * r + 0.06f) + Vector3.up * (prof[cap].Item2 * r - 0.05f) + Vector3.right * lean * prof[cap].Item2 * r;
                    var end = top + Vector3.up * 0.12f - outward * 0.22f;
                    var dir = end - foot;
                    b.Prism(foot, Quaternion.FromToRotation(Vector3.up, dir), 4, 0.03f, 0.025f, dir.magnitude, DarkWood);
                }
            b.Prism(top - Vector3.up * r * 0.4f, Quaternion.Euler((R() - 0.5f) * 10f, 0f, (R() - 0.5f) * 10f), 4, 0.04f, 0.03f, r * 0.85f, DarkWood);   // the stack pole
            // loose wisps on the ground round the foot, light and flat
            int wisps = 7 + rng.Next(4);
            for (int k = 0; k < wisps; k++)
            {
                float a = R() * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var across = new Vector3(-outward.z, 0f, outward.x);
                var at = c + outward * r * 1.02f + Vector3.up * 0.11f;   // just over the ground, under the foot's hem
                float len = r * (0.18f + 0.18f * R()), wide = 0.18f + 0.12f * R();
                var tip = at + outward * len + across * (R() - 0.5f) * 0.2f;
                b.Tri(at - across * wide, at + across * wide, tip, at - Vector3.up, Quantize(Hay * (0.9f + 0.1f * R()), 0.03f));
            }
        }

        /// Kitchen-garden beds, one per tile: a ridge of dug earth along x (or z) with a crop on it:
        /// 0 cabbages, 1 carrot tops, 2 onions, 3 beans up their sticks.
        public static Mesh BuildGarden(List<(Vector3 at, bool alongX, int crop, int seed)> beds, ColorAtlas atlas)
        {
            var b = new Builder(atlas);
            var id = Quaternion.identity;
            foreach (var (at, alongX, crop, seed) in beds)
            {
                var rng = new System.Random(seed);
                float R() => (float)rng.NextDouble();
                // dug by hand: each bed a touch off line, wider or narrower, higher or lower than the next,
                // the row wandering slowly across the garden (noise along it, so neighbours agree)
                var along = alongX ? Vector3.right : Vector3.forward;
                var across = alongX ? Vector3.forward : Vector3.right;
                float s = alongX ? at.x : at.z, row = alongX ? at.z : at.x;
                float drift = (Mathf.PerlinNoise(s * 0.21f, row * 0.7f + 3.1f) - 0.5f) * 0.22f;
                var turn = Quaternion.AngleAxis((Mathf.PerlinNoise(s * 0.35f + 7f, row) - 0.5f) * 9f, Vector3.up);
                var mid = at + across * drift;
                float wide = 0.42f + 0.14f * R(), tall = 0.07f + 0.06f * R();
                b.Box(mid + Vector3.up * (tall * 0.4f), turn * (alongX ? new Vector3(1.04f, tall, wide) : new Vector3(wide, tall, 1.04f)),
                      turn, Soil * (1.0f + 0.25f * R()));
                along = turn * along;
                across = turn * across;
                int n = crop switch { 0 => 3, 1 => 5, 2 => 6, _ => 2 };
                for (int i = 0; i < n; i++)
                {
                    if (R() < 0.12f) continue;   // a gap: eaten, or never came up
                    if (R() < 0.1f)              // a weed instead
                    {
                        b.Cone(mid + along * (R() - 0.5f) + across * (R() - 0.5f) * wide + Vector3.up * 0.05f, id, 3, 0.04f, 0f, 0.15f + 0.1f * R(),
                               Leaf * (0.6f + 0.3f * R()));
                        continue;
                    }
                    var p = mid + along * ((i + 0.5f + (R() - 0.5f) * 0.4f) / n - 0.5f) + across * (R() - 0.5f) * 0.1f + Vector3.up * (tall * 0.8f);
                    var green = Leaf * (0.75f + 0.3f * R());
                    switch (crop)
                    {
                        case 0:
                            b.Blob(p + Vector3.up * 0.06f, new Vector3(0.13f, 0.1f, 0.13f) * (0.8f + 0.4f * R()), green, rng, 0.2f);
                            break;
                        case 1:
                            for (int k = 0; k < 3; k++)
                                b.Cone(p + new Vector3((R() - 0.5f) * 0.06f, 0f, (R() - 0.5f) * 0.06f), id, 3, 0.03f, 0f, 0.18f + 0.08f * R(), green);
                            break;
                        case 2:
                            for (int k = 0; k < 2; k++)
                                b.Cone(p + new Vector3((R() - 0.5f) * 0.05f, 0f, (R() - 0.5f) * 0.05f), id, 3, 0.02f, 0f, 0.28f + 0.1f * R(),
                                       new Color(0.42f, 0.58f, 0.40f) * (0.85f + 0.2f * R()));
                            break;
                        default:   // a bean stick with leaves up it
                            b.Prism(p, Quaternion.Euler((R() - 0.5f) * 8f, 0f, (R() - 0.5f) * 8f), 4, 0.02f, 0.015f, 0.95f, Wood * 0.8f);
                            for (int k = 0; k < 4; k++)
                                b.Blob(p + new Vector3((R() - 0.5f) * 0.12f, 0.25f + 0.17f * k, (R() - 0.5f) * 0.12f), Vector3.one * 0.07f, green, rng, 0.25f);
                            break;
                    }
                }
            }
            return b.ToMesh();
        }

        // ---------- find-spots ----------

        static readonly Color Soil = new(0.30f, 0.21f, 0.14f), Burlap = new(0.70f, 0.60f, 0.43f);

        /// A find-spot's own model, standing on y = 0 at real size (a tile is about a metre), or null
        /// when it has none yet (the crate stands in). A scarecrow stands in its kitchen garden: rows
        /// of dug earth with cabbages and carrot tops round it.
        /// Fruit on a tree: a small lumpy ball at each point, its shade a little different.
        public static Mesh BuildFruit(List<Vector3> at, Color color, int seed, ColorAtlas atlas)
        {
            var b = new Builder(atlas);
            var rng = new System.Random(seed);
            foreach (var p in at)
            {
                float r = 0.07f + 0.02f * (float)rng.NextDouble();
                b.Blob(p, new Vector3(r, r * 0.95f, r), Quantize(color * (0.85f + 0.25f * (float)rng.NextDouble()), 0.04f), rng, 0.1f);
            }
            return b.ToMesh();
        }

        /// A wagon's load of hay over a bed `width` x `length` (x across, z along), heaped higher in the
        /// middle, loose and lumpy, from y 0 (the bed) up.
        public static Mesh BuildHayLoad(float width, float length, int seed, ColorAtlas atlas)
        {
            var b = new Builder(atlas);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            // the haystack's hay (the same colour, a little lighter on top): forkfuls in layers,
            // flat and smaller up the heap, and loose wisps lying over it
            float tall = 0.55f * Mathf.Clamp(width, 0.6f, 1.6f);
            for (int layer = 0; layer < 3; layer++)
            {
                float shrink = 1f - layer * 0.22f;
                int n = Mathf.Max(3, Mathf.RoundToInt(length * shrink / 0.35f));
                for (int i = 0; i < n; i++)
                    for (int side = -1; side <= 1; side++)
                    {
                        if (layer == 2 && side != 0) continue;
                        float z = ((i + 0.5f) / n - 0.5f) * length * shrink + (R() - 0.5f) * 0.12f;
                        float x = side * width * 0.3f * shrink + (R() - 0.5f) * 0.08f;
                        float y = tall * (0.12f + layer * 0.3f);
                        var hay = Quantize(Hay * (0.78f + 0.08f * layer + 0.08f * R()), 0.03f);
                        b.Blob(new Vector3(x, y, z), new Vector3(width * 0.27f * shrink, tall * 0.2f, length * shrink / n * 0.85f), hay, rng, 0.3f);
                    }
            }
            for (int k = 0; k < 14; k++)   // wisps: thin flat strands, every way, sticking out
            {
                float a = R() * Mathf.PI;
                var dir = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a));
                var at = new Vector3((R() - 0.5f) * width * 0.8f, tall * (0.35f + 0.5f * R()), (R() - 0.5f) * length * 0.85f);
                b.Box(at, new Vector3(0.1f, 0.02f, 0.35f + 0.25f * R()), Quaternion.LookRotation(dir) * Quaternion.Euler(R() * 30f - 15f, 0f, 0f),
                      Quantize(Hay * (0.9f + 0.1f * R()), 0.03f));
            }
            return b.ToMesh();
        }

        public static Mesh BuildSpot(string name, int seed, ColorAtlas atlas, bool garden = true)
        {
            if (name != "scarecrow") return null;
            var b = new Builder(atlas);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var id = Quaternion.identity;
            var flat = Quaternion.Euler(0f, 0f, -90f);   // a post lying along +x

            // the garden: four beds along x, the scarecrow in the gap between the middle two
            // (none when it stands in a garden or a field already)
            foreach (float z in garden ? new[] { -0.78f, -0.36f, 0.36f, 0.78f } : new float[0])
            {
                b.Box(new Vector3(0f, 0.035f, z), new Vector3(1.75f, 0.11f, 0.26f), Quaternion.Euler(0f, (R() - 0.5f) * 4f, 0f), Soil * (0.9f + 0.2f * R()));
                bool cabbage = R() < 0.5f;
                for (float x = -0.72f; x <= 0.73f; x += cabbage ? 0.29f : 0.18f)
                {
                    var at = new Vector3(x + (R() - 0.5f) * 0.05f, 0.09f, z + (R() - 0.5f) * 0.06f);
                    if (R() < 0.12f) continue;   // eaten, or not come up
                    var green = Leaf * (0.75f + 0.35f * R());
                    if (cabbage)
                        b.Blob(at + Vector3.up * 0.04f, new Vector3(0.08f, 0.065f, 0.08f) * (0.8f + 0.4f * R()), green, rng, 0.2f);
                    else   // carrot tops: a few thin leaves
                        for (int k = 0; k < 3; k++)
                            b.Cone(at + new Vector3((R() - 0.5f) * 0.04f, 0f, (R() - 0.5f) * 0.04f), id, 3, 0.02f, 0f, 0.12f + 0.06f * R(), green);
                }
            }

            // the scarecrow: a post and a crossbar, an old shirt, a sack for a head, a straw hat
            var shirt = R() < 0.5f ? new Color(0.52f, 0.27f, 0.20f) : new Color(0.36f, 0.40f, 0.46f);
            b.Prism(Vector3.zero, id, 5, 0.045f, 0.04f, 1.75f, DarkWood);
            b.Prism(new Vector3(-0.55f, 1.32f, 0f), flat, 4, 0.035f, 0.035f, 1.1f, Wood);
            b.Prism(new Vector3(0f, 0.8f, 0f), Quaternion.Euler(0f, 45f, 0f), 4, 0.2f, 0.27f, 0.62f, shirt);   // the body, wider at the shoulders
            b.Prism(new Vector3(0f, 1.42f, 0f), Quaternion.Euler(0f, 45f, 0f), 4, 0.27f, 0.1f, 0.06f, shirt);  // the shoulders' top
            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = side < 0 ? -0.5f : 0.16f;
                b.Prism(new Vector3(x0, 1.3f, 0f), flat, 5, 0.085f, 0.075f, 0.34f, shirt * 0.92f);   // a sleeve
                for (int k = 0; k < 4; k++)   // straw out of the cuff
                    b.Cone(new Vector3(side * (0.52f + 0.03f * k), 1.3f, (R() - 0.5f) * 0.1f), Quaternion.Euler(0f, R() * 360f, 0f),
                           3, 0.03f, 0.02f, -0.12f - 0.06f * R(), Straw);
            }
            b.Prism(new Vector3(0f, 0.86f, 0f), id, 6, 0.215f, 0.215f, 0.05f, RopeColor * 0.8f);   // a rope belt
            for (int k = 0; k < 7; k++)   // straw out of the hem
            {
                float a = k * Mathf.PI * 2f / 7f;
                b.Cone(new Vector3(Mathf.Cos(a) * 0.17f, 0.82f, Mathf.Sin(a) * 0.17f), id, 3, 0.035f, 0f, -0.16f - 0.08f * R(), Straw);
            }
            b.Blob(new Vector3(0f, 1.6f, 0f), new Vector3(0.15f, 0.17f, 0.15f), Burlap, rng, 0.12f);   // the sack head
            b.Box(new Vector3(-0.05f, 1.63f, 0.14f), new Vector3(0.03f, 0.03f, 0.03f), id, DarkWood);     // stitched eyes
            b.Box(new Vector3(0.05f, 1.63f, 0.14f), new Vector3(0.03f, 0.03f, 0.03f), id, DarkWood);
            var tilt = Quaternion.Euler((R() - 0.5f) * 14f, 0f, (R() - 0.5f) * 14f);
            b.Prism(new Vector3(0f, 1.71f, 0f), tilt, 10, 0.3f, 0.29f, 0.025f, Straw * 0.9f);   // the brim
            b.Disc(new Vector3(0f, 1.71f, 0f), 0.3f, 10, Straw * 0.8f, down: true);
            b.Cone(new Vector3(0f, 1.72f, 0f), tilt, 8, 0.16f, 0f, 0.24f, Straw);                 // the crown
            return b.ToMesh();
        }

        // ---------- accessories ----------

        static readonly Color Straw = new(0.90f, 0.78f, 0.45f), Veil = new(0.93f, 0.91f, 0.86f), Netting = new(0.70f, 0.70f, 0.66f),
                              Leather = new(0.46f, 0.30f, 0.18f), Feather = new(0.95f, 0.95f, 0.92f);

        /// Something a person wears or carries (see UnitModels.Entry.accessories), built at the
        /// origin, its front toward +z. size: for hats the width of the head, for the rest the height
        /// of the person; held things stand on y = 0 and go up, a hat's brim lies on y = 0.
        public static Mesh BuildAccessory(string kind, float size, ColorAtlas atlas, int variant = 0)
        {
            var b = new Builder(atlas);
            var rng = new System.Random(kind.GetHashCode());
            var id = Quaternion.identity;
            float s = size;
            switch (kind)
            {
                case "straw hat":
                case "veil hat":
                {
                    var c = kind == "straw hat" ? Straw : Veil;
                    b.Disc(Vector3.zero, 0.78f * s, 14, c);
                    b.Disc(Vector3.down * 0.004f * s, 0.78f * s, 14, c * 0.85f, down: true);   // the brim seen from below
                    b.Prism(Vector3.zero, id, 12, 0.46f * s, 0.4f * s, 0.32f * s, c);
                    b.Disc(Vector3.up * 0.32f * s, 0.4f * s, 12, c);
                    b.Prism(Vector3.up * 0.02f * s, id, 12, 0.465f * s, 0.46f * s, 0.07f * s, Leather);
                    if (kind == "veil hat")   // a veil of thin strips, open at the front for the face
                        for (int i = 0; i < 16; i++)
                        {
                            float a = i * Mathf.PI * 2f / 16f;
                            if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < 45f) continue;   // +z is the front
                            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            b.Box(d * 0.62f * s + Vector3.down * 0.3f * s, new Vector3(0.05f * s, 0.6f * s, 0.01f * s),
                                  Quaternion.LookRotation(d), Netting);
                        }
                    break;
                }
                case "crook":   // a shepherd's staff with a hook
                {
                    b.Prism(Vector3.zero, id, 6, 0.022f * s, 0.02f * s, 1.0f * s, Wood);
                    var top = Vector3.up * 1.0f * s;
                    for (int i = 0; i <= 8; i++)
                    {
                        float a = Mathf.PI * i / 8f;   // over the top and down at the front
                        var p = top + new Vector3(0f, Mathf.Sin(a) * 0.09f * s, (1f - Mathf.Cos(a)) * 0.09f * s);
                        b.Box(p, Vector3.one * 0.04f * s, Quaternion.Euler(-a * Mathf.Rad2Deg, 0f, 0f), Wood);
                    }
                    break;
                }
                case "staff":   // a plain long stick, knobbed at the top
                    b.Prism(Vector3.zero, Quaternion.Euler(2f, 0f, 1f), 6, 0.016f * s, 0.02f * s, 0.98f * s, Wood);
                    b.Box(new Vector3(-0.017f, 0.98f, 0.034f) * s, Vector3.one * 0.045f * s, Quaternion.Euler(30f, 20f, 40f), Wood);
                    break;
                case "pitchfork":
                    b.Prism(Vector3.zero, id, 6, 0.02f * s, 0.02f * s, 0.95f * s, Wood);
                    b.Box(Vector3.up * 0.95f * s, new Vector3(0.18f * s, 0.03f * s, 0.03f * s), id, Iron);
                    for (int i = -1; i <= 1; i++)
                        b.Prism(new Vector3(i * 0.08f * s, 0.95f * s, 0f), id, 4, 0.012f * s, 0.006f * s, 0.16f * s, Iron);
                    break;
                case "net":   // a frog catcher's net on a pole
                {
                    b.Prism(Vector3.zero, id, 6, 0.018f * s, 0.016f * s, 0.95f * s, LightWood);
                    var hoop = Vector3.up * 1.05f * s;
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI * 2f / 12f;
                        var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        b.Box(hoop + d * 0.11f * s, new Vector3(0.03f * s, 0.06f * s, 0.02f * s), Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg), LightWood);
                    }
                    b.Cone(hoop + Vector3.back * 0.02f * s, Quaternion.Euler(-90f, 0f, 0f), 10, 0.1f * s, 0f, 0.18f * s, Veil * 0.9f);
                    break;
                }
                case "basket":
                case "herb basket":
                    b.Prism(Vector3.zero, id, 10, 0.08f * s, 0.1f * s, 0.1f * s, Straw * 0.85f);
                    if (kind == "herb basket")   // bunches of herbs sticking out, green and a little heather
                    {
                        b.Disc(Vector3.up * 0.095f * s, 0.095f * s, 10, new Color(0.36f, 0.46f, 0.2f));
                        for (int i = 0; i < 7; i++)
                        {
                            float a = i * 2.4f;
                            var herb = i % 3 == 2 ? new Color(0.55f, 0.38f, 0.52f) : new Color(0.38f + i * 0.02f, 0.5f, 0.22f);
                            b.Box(new Vector3(Mathf.Cos(a) * 0.05f * s, 0.13f * s, Mathf.Sin(a) * 0.05f * s), new Vector3(0.012f, 0.05f, 0.012f) * s,
                                  Quaternion.Euler(Mathf.Cos(a) * 20f, 0f, Mathf.Sin(a) * 20f), herb);
                        }
                    }
                    else
                    {
                        // what is in it, by whose it is: under a cloth, apples, bread, eggs, greens
                        var top = Vector3.up * 0.095f * s;
                        var vr = new System.Random(variant);
                        float V() => (float)vr.NextDouble();
                        switch ((variant & 0x7fffffff) % 5)
                        {
                            case 0:
                                b.Disc(top, 0.095f * s, 10, new Color(0.74f, 0.68f, 0.56f));   // a linen cloth over it
                                break;
                            case 1:   // apples heaped, red and a few green
                                b.Disc(top - Vector3.up * 0.01f * s, 0.095f * s, 10, new Color(0.45f, 0.36f, 0.22f));
                                for (int i = 0; i < 7; i++)
                                {
                                    float a = i * 2.4f, r = i == 0 ? 0f : 0.055f;
                                    var c = i % 4 == 3 ? new Color(0.55f, 0.66f, 0.25f) : new Color(0.68f + V() * 0.1f, 0.16f, 0.12f);
                                    b.Prism(top + new Vector3(Mathf.Cos(a) * r, (i == 0 ? 0.015f : -0.005f), Mathf.Sin(a) * r) * s, id, 6, 0.024f * s, 0.024f * s, 0.035f * s, c);
                                }
                                break;
                            case 2:   // two loaves on a cloth
                                b.Disc(top, 0.095f * s, 10, new Color(0.74f, 0.68f, 0.56f));
                                for (int i = 0; i < 2; i++)
                                    b.Box(top + new Vector3((i - 0.5f) * 0.07f, 0.012f, 0f) * s, new Vector3(0.06f, 0.04f, 0.13f) * s,
                                          Quaternion.Euler(0f, 15f + i * 20f, 0f), new Color(0.66f, 0.45f, 0.24f) * (0.9f + i * 0.1f));
                                break;
                            case 3:   // eggs in straw
                                b.Disc(top - Vector3.up * 0.005f * s, 0.095f * s, 10, new Color(0.78f, 0.68f, 0.38f));
                                for (int i = 0; i < 6; i++)
                                {
                                    float a = i * 1.05f + V() * 0.3f, r = 0.045f;
                                    b.Prism(top + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r) * s, Quaternion.Euler(V() * 30f, 0f, 0f), 6, 0.016f * s, 0.012f * s, 0.03f * s,
                                            i % 3 == 0 ? new Color(0.8f, 0.62f, 0.45f) : new Color(0.92f, 0.88f, 0.8f));
                                }
                                break;
                            default:   // greens: a bunch of spring onions and carrots, their tops out
                                b.Disc(top, 0.095f * s, 10, new Color(0.36f, 0.5f, 0.24f));
                                for (int i = 0; i < 3; i++)   // carrots lying aslant, their ends and tops out
                                {
                                    var at = top + new Vector3(-0.045f + i * 0.02f, 0.012f, -0.03f + i * 0.03f) * s;
                                    b.Prism(at, Quaternion.Euler(0f, 0f, 70f + i * 8f), 6, 0.016f * s, 0.004f * s, 0.09f * s, new Color(0.9f, 0.45f, 0.12f));
                                    for (int k = 0; k < 3; k++)
                                        b.Box(at + new Vector3(-0.01f, 0.03f, (k - 1) * 0.008f) * s, new Vector3(0.006f, 0.07f, 0.006f) * s,
                                              Quaternion.Euler((k - 1) * 18f, 0f, 25f), new Color(0.35f, 0.58f, 0.22f));
                                }
                                for (int i = 0; i < 3; i++)   // the onions upright
                                    b.Box(top + new Vector3(0.04f, 0.04f, (i - 1) * 0.025f) * s, new Vector3(0.012f, 0.1f, 0.012f) * s,
                                          Quaternion.Euler((i - 1) * 12f, 0f, -20f), new Color(0.42f, 0.62f, 0.3f));
                                break;
                        }
                    }
                    for (int i = 0; i <= 8; i++)
                    {
                        float a = Mathf.PI * i / 8f;
                        b.Box(new Vector3(Mathf.Cos(a) * 0.1f * s, 0.1f * s + Mathf.Sin(a) * 0.1f * s, 0f), Vector3.one * 0.02f * s, id, Straw * 0.75f);
                    }
                    break;
                case "quiver":   // on the back, arrows sticking out
                    b.Prism(Vector3.zero, id, 8, 0.055f * s, 0.06f * s, 0.32f * s, Leather);
                    for (int i = 0; i < 4; i++)
                    {
                        var p = new Vector3((i % 2 - 0.5f) * 0.05f * s, 0.3f * s, (i / 2 - 0.5f) * 0.05f * s);
                        b.Prism(p, id, 4, 0.006f * s, 0.006f * s, 0.14f * s, LightWood);
                        b.Box(p + Vector3.up * 0.13f * s, new Vector3(0.03f * s, 0.05f * s, 0.005f * s), Quaternion.Euler(0f, i * 45f, 0f), Feather);
                    }
                    break;
                default:
                    return null;
            }
            return b.ToMesh();
        }

        // ---------- geometry ----------

        sealed class Builder
        {
            readonly ColorAtlas atlas;
            readonly List<Vector3> verts = new();
            readonly List<Vector3> normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<int> tris = new();

            public Builder(ColorAtlas atlas) => this.atlas = atlas;

            /// One flat-shaded triangle, turned to face away from `inside`.
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color color)
            {
                var uv = atlas.UV(color);
                var n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { (b, c) = (c, b); n = -n; }
                n.Normalize();
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color color)
            {
                Tri(a, b, c, inside, color);
                Tri(a, c, d, inside, color);
            }

            /// A box without its bottom (it stands on the ground).
            public void Box(Vector3 center, Vector3 size, Quaternion rot, Color color)
            {
                var e = size / 2f;
                Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * e.x, y * e.y, z * e.z);
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), center, color);      // top
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), center, color);   // sides
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), center, color);
                Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), center, color);
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), center, color);
            }

            /// A tapered n-sided post from `at` along the rotated up axis (trunks, branches, the tower). No caps.
            public void Prism(Vector3 at, Quaternion rot, int n, float r0, float r1, float h, Color color)
            {
                var axis = rot * Vector3.up;
                var mid = at + axis * h * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                    var d0 = rot * new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var d1 = rot * new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 b0 = at + d0 * r0, b1 = at + d1 * r0, t0 = at + axis * h + d0 * r1, t1 = at + axis * h + d1 * r1;
                    Quad(b0, t0, t1, b1, mid, color);
                }
            }

            /// A flat n-gon facing up (the tower's top).
            /// down: facing down instead (the underside of a hat's brim).
            public void Disc(Vector3 center, float r, int n, Color color, bool down = false)
            {
                var below = center + (down ? Vector3.up : Vector3.down);
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                    Tri(center, center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r,
                        center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r, below, color);
                }
            }

            /// A cone standing on the ground point `at`: base at height y0, tip at y1 (pine layers, roofs).
            public void Cone(Vector3 at, Quaternion rot, int n, float r, float y0, float y1, Color color)
            {
                var bottom = at + Vector3.up * y0;
                var tip = at + Vector3.up * y1;
                var mid = at + Vector3.up * (y0 + (y1 - y0) * 0.3f);
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                    var p0 = bottom + rot * new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r;
                    var p1 = bottom + rot * new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
                    Tri(p0, tip, p1, mid, color);
                    Tri(p0, p1, bottom, mid, color);
                }
            }

            /// A five-pointed star standing upright, thick enough to catch the light.
            public void Star(Vector3 center, float r, Color color)
            {
                const float depth = 0.06f;
                var pts = new Vector3[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                    float rr = i % 2 == 0 ? r : r * 0.45f;
                    pts[i] = new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0f);
                }
                foreach (float side in new[] { -1f, 1f })
                {
                    var face = center + new Vector3(0f, 0f, side * depth);
                    for (int i = 0; i < 10; i++)
                        Tri(face, face + pts[i], face + pts[(i + 1) % 10], center - new Vector3(0f, 0f, side * depth * 2f), color);
                }
                for (int i = 0; i < 10; i++)
                {
                    var a = center + pts[i]; var c = center + pts[(i + 1) % 10];
                    Quad(a + Vector3.back * depth, c + Vector3.back * depth, c + Vector3.forward * depth, a + Vector3.forward * depth, center, color);
                }
            }

            static readonly float T = (1f + Mathf.Sqrt(5f)) / 2f;
            static readonly Vector3[] Ico =
            {
                new(-1, T, 0), new(1, T, 0), new(-1, -T, 0), new(1, -T, 0),
                new(0, -1, T), new(0, 1, T), new(0, -1, -T), new(0, 1, -T),
                new(T, 0, -1), new(T, 0, 1), new(-T, 0, -1), new(-T, 0, 1),
            };
            static readonly int[] IcoFaces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };

            /// A lumpy low-poly ball (crowns, bushes, boulders): an icosahedron with its corners
            /// pushed in or out by up to `jitter`.
            public void Blob(Vector3 center, Vector3 size, Color color, System.Random rng, float jitter = 0.15f)
            {
                var p = new Vector3[Ico.Length];
                for (int i = 0; i < Ico.Length; i++)
                {
                    float k = 1f + jitter * ((float)rng.NextDouble() * 2f - 1f);
                    p[i] = center + Vector3.Scale(Ico[i].normalized * k, size);
                }
                for (int f = 0; f < IcoFaces.Length; f += 3)
                    Tri(p[IcoFaces[f]], p[IcoFaces[f + 1]], p[IcoFaces[f + 2]], center, color);
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
