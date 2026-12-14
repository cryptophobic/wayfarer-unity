using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// The ruins' find-spots drawn as what they are: an altar, a crypt, a caved-in cellar, an old
    /// library, an armoury, a dry well, a heap of rubble, an old chest, what is left of a chapel. Masonry in the ruin walls'
    /// stone (made here, like the walls), with books, blades, a shield and candles from the village
    /// kit. Only for the eye: the spot's place and what it hides come from the world file.
    public sealed partial class WorldView
    {
        static readonly string[] RuinSpots =
            { "altar", "crypt", "collapsed_cellar", "old_library", "armory", "dry_well", "rubble", "chest", "chapel" };

        [Header("Руины: сухой родник")]
        [Tooltip("Цвет пересохшей земли вокруг запечатанного родника.")]
        [SerializeField] Color parchedGround = new(0.66f, 0.6f, 0.5f);
        [Tooltip("Как далеко (в клетках карты) от родника земля пересохшая.")]
        [Range(0f, 24f)] [SerializeField] float parchedReach = 12f;

        List<Vector2> springs;

        /// The ground round a sealed spring: drained to a pale dust near it, its own colour back by
        /// `parchedReach`; grass there dries up too.
        Color Parched(Color c, int x, int y)
        {
            float near = ParchedAmount(x, y);
            return near <= 0f ? c : Color.Lerp(c, parchedGround * (0.95f + 0.1f * Hash01(x, y)), near * 0.85f);
        }

        /// How dried out the ground is here by a sealed spring, 0..1.
        float ParchedAmount(int x, int y)
        {
            if (springs == null)
            {
                springs = new List<Vector2>();
                foreach (var p in World.Props)
                    if (p.kind == "sealed spring") springs.Add(new Vector2(p.x + p.w / 2f, p.y + p.h / 2f));
            }
            if (springs.Count == 0 || parchedReach <= 0f) return 0f;
            float near = 0f;
            foreach (var s in springs)
            {
                float d = Vector2.Distance(s, new Vector2(x + 0.5f, y + 0.5f));
                if (d > parchedReach + 3f) continue;
                float n = Mathf.PerlinNoise(x * 0.3f + 5.1f, y * 0.3f + 9.7f) * 2.5f;   // a ragged edge
                // dead to about half the reach, its own colour back by the whole of it
                near = Mathf.Max(near, 1f - Mathf.SmoothStep(0f, 1f, (d + n - parchedReach * 0.5f) / (parchedReach * 0.5f)));
            }
            return near;
        }

        /// The sanctuary's own things from the world file (ruins.py): the sealed spring, the altar
        /// that looks at it.
        bool RuinProp(Transform parent, Wayfarer.World.PropJson prop, Vector3 at, Vector3 look, int seed)
        {
            if (prop.kind is not ("sealed spring" or "altar" or "chapel ruin")) return false;
            var holder = new GameObject(prop.kind).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            float top = 0f;
            if (prop.kind == "altar") RuinSpot("altar", new Vector2Int(prop.x, prop.y), holder, ref top, Quaternion.LookRotation(look), own: true);
            else if (prop.kind == "chapel ruin") RuinSpot("chapel", new Vector2Int(prop.x, prop.y), holder, ref top, Quaternion.LookRotation(-look), own: true);
            else SealedSpring(holder, prop, seed);
            return true;
        }

        bool RuinSpot(string name, Vector2Int tile, Transform holder, ref float top, Quaternion? facing = null, bool own = false)
        {
            if (System.Array.IndexOf(RuinSpots, name) < 0) return false;
            var w = World;
            string laidOut = name switch { "altar" => "altar", "chapel" => "chapel ruin", _ => null };
            if (laidOut != null && !own)
                foreach (var a in w.Props)   // the sanctuary's own thing stands here already: the spot is only its name
                    if (a.kind == laidOut && Mathf.Abs(a.x - tile.x) <= 5 && Mathf.Abs(a.y - tile.y) <= 5) { top = 0.2f; return true; }
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(tile.x * 131 + tile.y * 7 + w.Seed);
            float R() => (float)rng.NextDouble();
            var turn = facing ?? Quaternion.Euler(0f, 90f * rng.Next(4) + (R() - 0.5f) * 16f, 0f);
            if (facing != null) R();
            holder.rotation = Quaternion.identity;
            var stone = Palette().Wall;
            Color Stone(float k = 1f) => stone * (k * (0.9f + 0.18f * R()));
            var dark = new Color(0.10f, 0.09f, 0.08f);
            var moss = new Color(0.33f, 0.43f, 0.20f);
            var wood = new Color(0.40f, 0.29f, 0.19f);
            var iron = new Color(0.25f, 0.25f, 0.27f);
            var kit = VillageKit.Load();
            void Block(Vector3 c, Vector3 half, float tiltY = 0f, Color? col = null) =>
                m.Box(p, turn * c, half, turn * Quaternion.Euler((R() - 0.5f) * 4f, tiltY + (R() - 0.5f) * 6f, (R() - 0.5f) * 4f), col ?? Stone());
            void Moss(Vector3 c, float r)   // a few low cushions of moss, muted, sitting into the stone
            {
                for (int q = 0; q < 3; q++)
                {
                    float rr = r * (0.35f + 0.35f * R());
                    var off = new Vector3((R() - 0.5f) * r, -0.006f, (R() - 0.5f) * r);
                    m.Box(p, turn * (c + off), new Vector3(rr, 0.01f, rr * (0.6f + 0.5f * R())),
                          turn * Quaternion.Euler(0f, R() * 90f, 0f), Color.Lerp(moss, stone * 0.55f, 0.35f) * (0.85f + 0.3f * R()));
                }
            }
            void Stones(int n, float r, float size)   // loose stones about it
            {
                for (int k = 0; k < n; k++)
                {
                    float a = R() * Mathf.PI * 2f, d = r * (0.7f + 0.5f * R()), s = size * (0.5f + 0.7f * R());
                    m.Box(p, turn * new Vector3(Mathf.Cos(a) * d, s * 0.4f, Mathf.Sin(a) * d), new Vector3(s, s * 0.7f, s * 0.8f),
                          Quaternion.Euler(R() * 30f, R() * 180f, R() * 30f), Stone(0.95f));
                }
            }
            Transform Piece(string model, Vector3 local, Vector3 euler, float size)
            {
                var src = kit != null ? kit.Get(model) : null;
                if (src == null) return null;
                var t = Instantiate(src, holder, false).transform;
                Battle.HeldItems.Tint(t.gameObject);
                t.localRotation = turn * Quaternion.Euler(euler) * src.transform.localRotation;   // the kit's own turn (its files lie Z-up) kept
                var b = Bounds(t);
                t.localScale *= size / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.y, b.size.z));   // the kit's pieces come scaled (x100): keep that
                t.position = holder.position + turn * local;
                b = Bounds(t);
                t.position += Vector3.up * (holder.position.y + local.y - b.min.y);
                return t;
            }

            switch (name)
            {
                case "altar":
                {
                    // two worn steps, a block, a slab on top; a candle at each end, a book lying open
                    Block(new Vector3(0f, 0.07f, 0f), new Vector3(0.75f, 0.07f, 0.55f), 0f, Stone(0.9f));
                    Block(new Vector3(0f, 0.2f, 0.02f), new Vector3(0.62f, 0.07f, 0.44f));
                    Block(new Vector3(0f, 0.5f, 0.02f), new Vector3(0.45f, 0.24f, 0.28f));
                    Block(new Vector3(0f, 0.78f, 0.02f), new Vector3(0.58f, 0.05f, 0.36f), 0f, Stone(1.05f));
                    Block(new Vector3(0.62f, 0.12f, -0.4f), new Vector3(0.1f, 0.07f, 0.08f), 25f);   // a chip off the step
                    Moss(new Vector3(-0.35f, 0.15f, 0.38f), 0.14f);
                    Moss(new Vector3(0.3f, 0.84f, 0.12f), 0.08f);
                    foreach (float x in new[] { -0.44f, 0.44f })
                    {
                        m.Box(p, turn * new Vector3(x, 0.89f, 0.12f), new Vector3(0.035f, 0.06f, 0.035f), turn, new Color(0.88f, 0.84f, 0.72f));
                        m.Box(p, turn * new Vector3(x, 0.97f, 0.12f), new Vector3(0.015f, 0.025f, 0.015f), turn, new Color(1f, 0.78f, 0.35f));
                    }
                    Piece("Book_5", new Vector3(0.05f, 0.83f, -0.04f), new Vector3(0f, 18f, 0f), 0.32f);
                    top = 1.05f;
                    break;
                }
                case "crypt":
                {
                    // a low vault in the ground: its stone box, the lid slid half off, the dark mouth, steps down
                    Block(new Vector3(-0.55f, 0.18f, 0f), new Vector3(0.12f, 0.18f, 0.62f));
                    Block(new Vector3(0.55f, 0.18f, 0f), new Vector3(0.12f, 0.18f, 0.62f));
                    Block(new Vector3(0f, 0.18f, 0.55f), new Vector3(0.45f, 0.18f, 0.1f));
                    m.Box(p, turn * new Vector3(0f, 0.02f, -0.1f), new Vector3(0.44f, 0.02f, 0.5f), turn, dark);
                    for (int k = 0; k < 3; k++)   // steps going down into the dark
                        m.Box(p, turn * new Vector3(0f, 0.05f - 0.04f * k, -0.45f + 0.18f * k), new Vector3(0.4f, 0.03f, 0.08f), turn, Stone(0.7f - 0.15f * k));
                    m.Box(p, turn * new Vector3(0.35f, 0.4f, 0.25f), new Vector3(0.5f, 0.05f, 0.42f), turn * Quaternion.Euler(0f, 14f, -6f), Stone(1.02f));   // the lid, askew
                    Moss(new Vector3(0.3f, 0.46f, 0.2f), 0.12f);
                    Stones(5, 0.9f, 0.07f);
                    top = 0.6f;
                    break;
                }
                case "collapsed_cellar":
                {
                    // a cellar's mouth: a dark pit, its broken hatch, the stones that fell in round it
                    m.Box(p, turn * new Vector3(0f, 0.015f, 0f), new Vector3(0.42f, 0.015f, 0.42f), turn, dark);
                    for (int k = 0; k < 4; k++)   // the hatch: planks, two broken and sunk
                        m.Box(p, turn * new Vector3(-0.3f + 0.2f * k, k == 1 ? -0.02f : 0.05f, k == 2 ? 0.25f : 0f),
                              new Vector3(0.085f, 0.025f, k == 2 ? 0.2f : 0.42f), turn * Quaternion.Euler(k == 1 ? 18f : 0f, (R() - 0.5f) * 8f, k == 2 ? -12f : 0f), wood * (0.8f + 0.3f * R()));
                    m.Box(p, turn * new Vector3(0f, 0.08f, -0.5f), new Vector3(0.48f, 0.08f, 0.09f), turn, Stone(0.95f));   // the lintel stone
                    for (int k = 0; k < 4; k++)
                    {
                        var dir = Quaternion.Euler(0f, k * 90f + 45f, 0f);
                        m.Mound(p, turn * (dir * new Vector3(0f, 0f, 0.62f)), 0.24f, 0.14f, Stone(0.85f), rng);
                    }
                    Stones(6, 0.7f, 0.08f);
                    top = 0.4f;
                    break;
                }
                case "old_library":
                {
                    // a bookcase fallen on its back among the stones, books spilled from it
                    Block(new Vector3(0f, 0.1f, 0f), new Vector3(0.36f, 0.1f, 0.62f), 0f, wood * 0.85f);
                    for (int k = 0; k < 3; k++)   // its shelves, seen from above
                        m.Box(p, turn * new Vector3(0f, 0.21f, -0.4f + 0.4f * k), new Vector3(0.34f, 0.015f, 0.025f), turn, wood * 1.1f);
                    m.Box(p, turn * new Vector3(0f, 0.16f, -0.2f), new Vector3(0.3f, 0.04f, 0.17f), turn, new Color(0.45f, 0.18f, 0.14f));   // spines still in it
                    m.Box(p, turn * new Vector3(0f, 0.16f, 0.2f), new Vector3(0.3f, 0.04f, 0.15f), turn, new Color(0.22f, 0.3f, 0.36f));
                    Piece("Book_5", new Vector3(0.55f, 0f, -0.3f), new Vector3(0f, 60f, 0f), 0.3f);
                    Piece("Book_7", new Vector3(0.6f, 0f, 0.25f), new Vector3(0f, -30f, 0f), 0.28f);
                    Piece("Book_5", new Vector3(-0.55f, 0f, 0.45f), new Vector3(0f, 140f, 0f), 0.26f);
                    Piece("CandleStick_Stand", new Vector3(-0.6f, 0f, -0.45f), new Vector3(0f, 0f, 80f), 0.5f);   // knocked over
                    Stones(5, 0.95f, 0.08f);
                    top = 0.5f;
                    break;
                }
                case "armory":
                {
                    // a weapon rack against a broken wall: the posts, the bar, a sword and an axe on it, a shield leaning
                    Block(new Vector3(0f, 0.35f, 0.35f), new Vector3(0.62f, 0.35f, 0.13f));
                    Block(new Vector3(0.35f, 0.8f, 0.35f), new Vector3(0.27f, 0.12f, 0.12f));
                    foreach (float x in new[] { -0.4f, 0.4f })
                        m.Box(p, turn * new Vector3(x, 0.4f, 0.12f), new Vector3(0.035f, 0.4f, 0.035f), turn, wood);
                    m.Box(p, turn * new Vector3(0f, 0.62f, 0.12f), new Vector3(0.46f, 0.03f, 0.03f), turn, wood * 0.9f);
                    m.Box(p, turn * new Vector3(0f, 0.18f, 0.12f), new Vector3(0.46f, 0.03f, 0.03f), turn, wood * 0.9f);
                    Piece("Sword_Bronze", new Vector3(-0.15f, 0.1f, 0.06f), new Vector3(0f, 0f, 0f), 0.75f);
                    Piece("Axe_Bronze", new Vector3(0.2f, 0.1f, 0.06f), new Vector3(0f, 0f, 0f), 0.6f);
                    Piece("Shield_Wooden", new Vector3(-0.55f, 0f, -0.25f), new Vector3(-20f, 30f, 0f), 0.5f);
                    m.Box(p, turn * new Vector3(0.5f, 0.02f, -0.3f), new Vector3(0.05f, 0.02f, 0.25f), turn * Quaternion.Euler(0f, 40f, 0f), iron);   // a rusty blade on the ground
                    Stones(4, 0.85f, 0.08f);
                    top = 1.0f;
                    break;
                }
                case "dry_well":
                {
                    // a well with no roof any more: a ring of stones, broken down on one side, dark and dry inside
                    const int n = 10;
                    for (int k = 0; k < n; k++)
                    {
                        if (k == 3 || k == 4 && R() < 0.5f) continue;   // the broken side
                        float a = k * Mathf.PI * 2f / n;
                        int courses = k == 2 || k == 5 ? 1 : 2;
                        for (int c = 0; c < courses; c++)
                            m.Box(p, turn * new Vector3(Mathf.Cos(a) * 0.48f, 0.12f + c * 0.22f, Mathf.Sin(a) * 0.48f), new Vector3(0.1f, 0.11f, 0.16f),
                                  turn * Quaternion.Euler(0f, -a * Mathf.Rad2Deg + (R() - 0.5f) * 8f, 0f), Stone());
                    }
                    m.Disc(p, Vector3.up * 0.03f, 0.38f, 0f, 0f, dark, 10);
                    for (int k = 0; k < 3; k++)   // the fallen stones of the broken side
                        m.Box(p, turn * new Vector3(Mathf.Cos(1.9f) * (0.7f + 0.15f * k), 0.07f, Mathf.Sin(1.9f) * (0.7f + 0.15f * k)), new Vector3(0.1f, 0.07f, 0.15f),
                              Quaternion.Euler(R() * 20f, R() * 180f, R() * 20f), Stone(0.95f));
                    Moss(new Vector3(0.45f, 0.46f, 0f), 0.08f);
                    m.Box(p, turn * new Vector3(-0.6f, 0.02f, -0.45f), new Vector3(0.03f, 0.02f, 0.35f), turn * Quaternion.Euler(0f, 30f, 0f), wood * 0.8f);   // the old windlass beam, fallen
                    top = 0.6f;
                    break;
                }
                case "rubble":
                {
                    // a heap of fallen blocks, some still in courses
                    m.Mound(p, Vector3.zero, 0.75f, 0.28f, Stone(0.85f), rng);
                    for (int k = 0; k < 9; k++)
                    {
                        float a = R() * Mathf.PI * 2f, d = 0.55f * R();
                        m.Box(p, turn * new Vector3(Mathf.Cos(a) * d, 0.22f + (0.55f - d) * 0.35f, Mathf.Sin(a) * d), new Vector3(0.2f, 0.1f, 0.13f),
                              Quaternion.Euler(R() * 30f - 15f, R() * 180f, R() * 30f - 15f), Stone());
                    }
                    Block(new Vector3(0.55f, 0.1f, 0.4f), new Vector3(0.24f, 0.1f, 0.14f), 20f);
                    Moss(new Vector3(-0.2f, 0.33f, 0.1f), 0.1f);
                    top = 0.65f;
                    break;
                }
                case "chapel":
                {
                    // what is left of the sanctuary's chapel: its east gable standing, a pointed window
                    // through it, the cross on top; the stubs of the side walls; the bell fallen from its
                    // cote lying in front, green with age; an old pew. Always the gable at the back
                    // (north), so the camera sees its face.
                    if (!own) turn = Quaternion.Euler(0f, (R() - 0.5f) * 10f, 0f);
                    const float back = 0.72f, half = 1.4f;
                    float Gable(float y) => y < 2.05f ? half : half * Mathf.Clamp01((3.15f - y) / 1.1f);
                    float Window(float y) => y < 0.7f || y > 2.45f ? 0f : y < 1.85f ? 0.27f : 0.27f * Mathf.Sqrt(Mathf.Clamp01((2.45f - y) / 0.6f));
                    for (int row = 0; row < 14; row++)
                    {
                        float y0 = row * 0.23f, yc = y0 + 0.115f;
                        float hw = Gable(yc), win = Window(yc);
                        if (hw < 0.1f) break;
                        float x = -hw;
                        while (x < hw - 0.05f)
                        {
                            float bw = Mathf.Min(0.26f + R() * 0.12f, hw - x);
                            float cx = x + bw * 0.5f;
                            bool hole = win > 0f && Mathf.Abs(cx) < win + bw * 0.5f - 0.03f;
                            bool broken = cx > 0.7f && yc > 1.6f;   // the top right fallen in, all of it (nothing left hanging)
                            if (!hole && !broken) Block(new Vector3(cx, yc, back), new Vector3(bw * 0.5f - 0.012f, 0.11f, 0.14f));
                            x += bw;
                        }
                    }
                    // the window's sill and the stones of its pointed head, lighter
                    Block(new Vector3(0f, 0.68f, back - 0.05f), new Vector3(0.33f, 0.04f, 0.18f), 0f, Stone(1.1f));
                    // the bell-cote on the apex: two piers and a little gable roof over an empty arch
                    // (its bell lies below), the cross on top
                    foreach (float sx in new[] { -0.24f, 0.24f })
                        for (int c = 0; c < 3; c++)
                            Block(new Vector3(sx, 3.0f + c * 0.2f, back), new Vector3(0.08f, 0.1f, 0.13f));
                    Block(new Vector3(0f, 3.64f, back), new Vector3(0.34f, 0.05f, 0.16f), 0f, Stone(1.05f));
                    foreach (float sd in new[] { -1f, 1f })
                        m.Box(p, turn * new Vector3(sd * 0.17f, 3.76f, back), new Vector3(0.21f, 0.035f, 0.17f), turn * Quaternion.Euler(0f, 0f, -sd * 32f), Stone(0.8f));
                    m.Box(p, turn * new Vector3(0f, 4.08f, back), new Vector3(0.04f, 0.2f, 0.04f), turn, Stone(1.1f));   // the cross
                    m.Box(p, turn * new Vector3(0f, 4.15f, back), new Vector3(0.13f, 0.035f, 0.04f), turn, Stone(1.1f));
                    // the side walls' stubs, running forward from the gable's ends
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        int rows = sd < 0 ? 3 : 2;
                        for (int row = 0; row < rows; row++)
                            for (int k = 0; k < 2 - (row == rows - 1 ? 1 : 0); k++)
                                Block(new Vector3(sd * (half - 0.07f), 0.115f + row * 0.23f, back - 0.3f - k * 0.34f), new Vector3(0.14f, 0.11f, 0.16f));
                    }
                    // the bell, fallen: lying on its side, its mouth to the camera, green bronze
                    {
                        var bronze = new Color(0.38f, 0.47f, 0.36f);
                        var bell = new Vector3(0.55f, 0.22f, -0.15f);
                        var axis = Quaternion.Euler(0f, 35f, 0f) * Vector3.right;
                        m.Log(p, turn * (bell - axis * 0.2f), turn * (bell + axis * 0.02f), 0.12f, bronze, bronze * 0.8f);
                        m.Log(p, turn * (bell + axis * 0.02f), turn * (bell + axis * 0.16f), 0.18f, bronze * 0.95f, bronze * 0.8f);
                        m.Log(p, turn * (bell + axis * 0.16f), turn * (bell + axis * 0.22f), 0.23f, bronze * 1.05f, new Color(0.12f, 0.12f, 0.1f));   // the lip, dark inside
                        m.Log(p, turn * (bell - axis * 0.28f), turn * (bell - axis * 0.2f), 0.05f, bronze * 0.9f, bronze);   // the crown
                    }
                    for (int k = 0; k < 4; k++)   // the gable's fallen stones
                        m.Box(p, turn * new Vector3(0.35f + 0.18f * k + R() * 0.1f, 0.07f, 0.35f - 0.12f * k), new Vector3(0.12f, 0.07f, 0.1f),
                              Quaternion.Euler(R() * 20f, R() * 180f, R() * 20f), Stone(0.95f));
                    Piece("Bench", new Vector3(-0.2f, 0f, -0.62f), new Vector3(0f, 4f, 0f), 1.4f);
                    top = 4.4f;
                    break;
                }
                case "chest":
                {
                    // an old iron-bound chest, its lid ajar, half sunk among the stones
                    m.Box(p, turn * new Vector3(0f, 0.17f, 0f), new Vector3(0.36f, 0.17f, 0.23f), turn, wood);
                    m.Box(p, turn * new Vector3(0f, 0.38f, 0.05f), new Vector3(0.37f, 0.05f, 0.24f), turn * Quaternion.Euler(-14f, 0f, 0f), wood * 1.08f);   // the lid
                    foreach (float x in new[] { -0.24f, 0.24f })
                    {
                        m.Box(p, turn * new Vector3(x, 0.17f, 0f), new Vector3(0.025f, 0.18f, 0.245f), turn, iron);
                        m.Box(p, turn * new Vector3(x, 0.39f, 0.05f), new Vector3(0.025f, 0.055f, 0.25f), turn * Quaternion.Euler(-14f, 0f, 0f), iron);
                    }
                    m.Box(p, turn * new Vector3(0f, 0.27f, -0.24f), new Vector3(0.05f, 0.06f, 0.015f), turn, new Color(0.55f, 0.47f, 0.25f));   // the lock
                    Stones(5, 0.6f, 0.08f);
                    top = 0.6f;
                    break;
                }
            }
            Finish(m, p, holder, $"Spot {name}");
            return true;
        }

        void Finish(SwampMeshes m, Pieces p, Transform holder, string name)
        {
            if (p.v.Count > 0)
            {
                var mesh = Own(new Mesh { name = name });
                mesh.SetVertices(p.v);
                mesh.SetUVs(0, p.uv);
                mesh.SetTriangles(p.t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var mat = Own(MakeMaterial(Color.white));
                mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
                var go = new GameObject("Model");
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        /// The spring the Church sealed: a round stone basin, its water long gone, the bottom dried
        /// and cracked with a pale line where the water stood; in the middle a squat stone plug with
        /// the Church's silver seal on it, chained to iron pegs in the rim; the lip it ran out by.
        void SealedSpring(Transform holder, Wayfarer.World.PropJson prop, int seed)
        {
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var stone = Palette().Wall;
            Color Stone(float k = 1f) => stone * (k * (0.9f + 0.18f * R()));
            var mud = new Color(0.44f, 0.37f, 0.27f);
            var crack = new Color(0.18f, 0.14f, 0.10f);
            var lime = new Color(0.78f, 0.75f, 0.66f);
            var silver = new Color(0.74f, 0.76f, 0.80f);
            var iron = new Color(0.24f, 0.23f, 0.24f);
            var moss = new Color(0.33f, 0.43f, 0.20f);
            var reed = new Color(0.58f, 0.50f, 0.33f);
            float radius = Mathf.Min(prop.w, prop.h) * 0.5f - 0.1f;
            int outflow = rng.Next(4);   // the side it ran out by
            var outDir = Quaternion.Euler(0f, outflow * 90f, 0f);

            // the bottom: dried mud, a little sunk, the pale line of the old water round it, cracks
            m.Disc(p, Vector3.up * 0.04f, radius - 0.25f, 0f, 0f, mud, 14);
            m.Disc(p, Vector3.up * 0.05f, radius - 0.3f, 0f, 0.9f, lime, 14);
            m.Disc(p, Vector3.up * 0.055f, radius - 0.42f, 0f, 0f, mud * 1.04f, 14);
            for (int k = 0; k < 14; k++)
            {
                float a = R() * 360f, d = 0.55f + R() * (radius - 1.1f), len = 0.25f + R() * 0.35f;
                var dir = Quaternion.Euler(0f, a, 0f);
                m.Box(p, dir * new Vector3(0f, 0.062f, d), new Vector3(0.012f, 0.006f, len * 0.5f), dir * Quaternion.Euler(0f, (R() - 0.5f) * 50f, 0f), crack);
            }
            // the rim: a ring of blocks, two courses, broken here and there, moss on it
            const int n = 16;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.5f) * 360f / n;
                var dir = Quaternion.Euler(0f, a, 0f);
                bool lip = Mathf.Abs(Mathf.DeltaAngle(a, outflow * 90f)) < 360f / n;   // the outflow: a low notch
                bool broken = !lip && R() < 0.15f;
                int courses = lip ? 0 : broken ? 1 : 2;
                for (int c = 0; c < courses; c++)
                    m.Box(p, dir * new Vector3(0f, 0.12f + c * 0.22f, radius - 0.12f), new Vector3(radius * 0.21f, 0.11f, 0.15f),
                          dir * Quaternion.Euler((R() - 0.5f) * 4f, (R() - 0.5f) * 5f, (R() - 0.5f) * 3f), Stone());
                if (lip) m.Box(p, dir * new Vector3(0f, 0.05f, radius - 0.05f), new Vector3(radius * 0.2f, 0.05f, 0.3f), dir, Stone(0.85f));
                if (broken && R() < 0.7f)   // its stone fallen in
                    m.Box(p, dir * new Vector3(0.1f, 0.1f, radius - 0.55f), new Vector3(0.18f, 0.09f, 0.13f), Quaternion.Euler(R() * 25f, R() * 180f, R() * 25f), Stone(0.95f));
                if (!lip && R() < 0.3f)
                    m.Box(p, dir * new Vector3(0f, 0.12f + courses * 0.22f + 0.005f, radius - 0.12f), new Vector3(radius * 0.13f, 0.01f, 0.1f), dir, moss * (0.85f + 0.3f * R()));
            }
            // the seal: a squat stone plug where the water rose, a silver plate on it with the Church's
            // star, four chains to iron pegs in the rim
            m.Log(p, Vector3.zero, Vector3.up * 0.5f, 0.55f, Stone(1.05f), Stone(1.1f));
            m.Disc(p, Vector3.up * 0.505f, 0.42f, 0f, 0f, silver, 16);
            m.Disc(p, Vector3.up * 0.51f, 0.35f, 0f, 0f, silver * 0.66f, 16);   // the engraved ring
            m.Disc(p, Vector3.up * 0.515f, 0.3f, 0f, 0f, silver, 16);
            for (int k = 0; k < 8; k++)   // the star's eight rays, long and short
            {
                var dir = Quaternion.Euler(0f, k * 45f, 0f);
                float len = k % 2 == 0 ? 0.13f : 0.08f;
                m.Box(p, dir * new Vector3(0f, 0.52f, len), new Vector3(0.025f, 0.004f, len), dir, silver * 0.6f);
            }
            for (int k = 0; k < 4; k++)
            {
                var dir = Quaternion.Euler(0f, k * 90f + 45f, 0f);
                var from = dir * new Vector3(0f, 0.42f, 0.55f);
                var to = dir * new Vector3(0f, 0.5f, radius - 0.12f);
                m.Box(p, to + Vector3.up * 0.04f, new Vector3(0.04f, 0.06f, 0.04f), dir, iron);   // the peg
                for (int l = 0; l < 6; l++)   // the chain's links, sagging between
                {
                    float f = (l + 0.5f) / 6f;
                    var c = Vector3.Lerp(from, to, f) + Vector3.down * Mathf.Sin(f * Mathf.PI) * 0.12f;
                    m.Box(p, c, new Vector3(0.025f, l % 2 == 0 ? 0.035f : 0.012f, 0.06f), dir, iron * (0.9f + 0.2f * R()));
                }
            }
            // dry reeds where the water's edge was
            for (int k = 0; k < 10; k++)
            {
                float a = R() * 360f, d = radius - 0.45f - R() * 0.2f;
                var dir = Quaternion.Euler(0f, a, 0f);
                for (int s = 0; s < 3; s++)
                    m.Box(p, dir * new Vector3((s - 1) * 0.05f, 0.25f, d), new Vector3(0.012f, 0.22f + R() * 0.08f, 0.012f),
                          dir * Quaternion.Euler((R() - 0.5f) * 30f, 0f, (R() - 0.5f) * 30f), reed * (0.8f + 0.3f * R()));
            }
            DryChannels(m, p, holder, prop, outflow, rng, mud, crack, k => Stone(k));
            Finish(m, p, holder, "Sealed spring");
        }

        /// The channels the spring once fed, dry now: from the notch in the rim and from two other
        /// sides, wandering out over the open ground, a strip of cracked mud between low kerbs (stones
        /// gone here and there), stopping where the ground is not walkable or something stands.
        /// Also the cracks of the parched ground round the basin.
        void DryChannels(SwampMeshes m, Pieces p, Transform holder, Wayfarer.World.PropJson prop, int outflow,
                         System.Random rng, Color mud, Color crack, System.Func<float, Color> stone)
        {
            var w = World;
            float R() => (float)rng.NextDouble();
            var origin = holder.position;
            float cx = prop.x + prop.w / 2f, cy = prop.y + prop.h / 2f, radius = Mathf.Min(prop.w, prop.h) * 0.5f;
            bool Open(float tx, float ty)
            {
                int x = Mathf.FloorToInt(tx), y = Mathf.FloorToInt(ty);
                return w.InBounds(x, y) && w.IsWalkable(x, y);
            }
            Vector3 At(float tx, float ty, float lift) => w.ToWorld(tx, ty, Footing(tx, ty) + lift) - origin;

            // a flat strip on the ground between two tile points, `half` wide
            void Strip(Vector2 a, Vector2 b, float half, float lift, Color col)
            {
                var d = (b - a).normalized;
                var side = new Vector2(-d.y, d.x) * half;
                var uv = m.UV(col);
                int i = p.v.Count;
                p.v.Add(At(a.x - side.x, a.y - side.y, lift)); p.v.Add(At(a.x + side.x, a.y + side.y, lift));
                p.v.Add(At(b.x + side.x, b.y + side.y, lift)); p.v.Add(At(b.x - side.x, b.y - side.y, lift));
                for (int k = 0; k < 4; k++) p.uv.Add(uv);
                // tile y runs south, world z north: this winding faces up
                p.t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            // tile directions for compass angles (0 north, 90 east, ...)
            Vector2 Dir(float deg) => new(Mathf.Sin(deg * Mathf.Deg2Rad), -Mathf.Cos(deg * Mathf.Deg2Rad));
            var sides = new System.Collections.Generic.List<float> { outflow * 90f };
            int first = rng.Next(4);
            for (int k = 0; k < 4 && sides.Count < 3; k++)
                if ((first + k) % 4 != outflow) sides.Add((first + k) % 4 * 90f);
            for (int c = 0; c < sides.Count; c++)
            {
                float heading = sides[c] + (R() - 0.5f) * 30f;
                // from the rim out over the basin's own tiles (not walkable) to the open ground
                var rim = new Vector2(cx, cy) + Dir(sides[c]) * (radius - 0.15f);
                var pos = rim;
                for (int k = 0; k < 6 && !Open(pos.x, pos.y); k++) pos += Dir(sides[c]) * 0.5f;
                if (!Open(pos.x, pos.y)) continue;
                Strip(rim, pos, 0.32f, 0.035f, mud * 0.95f);
                int steps = c == 0 ? 16 : 8 + rng.Next(6);   // the outflow runs farthest
                for (int k = 0; k < steps; k++)
                {
                    heading += (R() - 0.5f) * 24f;
                    var next = pos + Dir(heading) * 0.8f;
                    if (!Open(next.x, next.y) || !Open(pos.x, pos.y)) break;
                    float fade = 1f - (float)k / steps;
                    Strip(pos, next, 0.32f, 0.035f, Color.Lerp(mud * 1.12f, mud, fade));
                    if (R() < 0.6f) Strip(pos + (next - pos) * 0.2f, pos + (next - pos) * 0.8f, 0.02f, 0.04f, crack);
                    // the kerbs: a low stone each side, now and then missing, more often farther out
                    var d = (next - pos).normalized;
                    var side = new Vector2(-d.y, d.x) * 0.42f;
                    var mid = (pos + next) * 0.5f;
                    var turn = Quaternion.Euler(0f, Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg, 0f);
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                        if (R() < 0.85f * fade + 0.1f)
                        {
                            var q = mid + side * s2;
                            m.Box(p, At(q.x, q.y, 0.06f), new Vector3(0.09f, 0.07f, 0.34f),
                                  turn * Quaternion.Euler((R() - 0.5f) * 8f, (R() - 0.5f) * 10f, (R() - 0.5f) * 8f), stone(0.95f));
                        }
                    pos = next;
                }
            }

            // the parched ground: patches of crazed earth round the basin, each a net of zigzag
            // cracks branching from a few centres, a shade darker than the dust (not black lines)
            var dark = parchedGround * 0.72f;
            dark.a = 1f;
            void Zigzag(Vector2 from, float heading, int segs, float len, float width, int depth)
            {
                var at = from;
                for (int k = 0; k < segs; k++)
                {
                    heading += (R() - 0.5f) * 70f;
                    var next = at + Dir(heading) * len * (0.6f + 0.6f * R());
                    if (!Open(next.x, next.y)) return;
                    Strip(at, next, width, 0.03f, dark);
                    if (depth > 0 && R() < 0.45f) Zigzag(next, heading + (R() < 0.5f ? -1f : 1f) * (50f + R() * 40f), 2 + rng.Next(2), len * 0.8f, width * 0.75f, depth - 1);
                    at = next;
                }
            }
            for (int k = 0; k < 9; k++)
            {
                float a = R() * 360f, d = radius + 0.8f + Mathf.Pow(R(), 1.3f) * 5f;
                var q = new Vector2(cx, cy) + Dir(a) * d;
                if (!Open(q.x, q.y)) continue;
                int arms = 3 + rng.Next(2);
                for (int arm = 0; arm < arms; arm++)
                    Zigzag(q, arm * 360f / arms + R() * 40f, 3 + rng.Next(2), 0.35f, 0.022f, 2);
            }
        }
    }
}
