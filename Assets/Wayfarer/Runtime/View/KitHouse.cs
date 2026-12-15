using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// A village building put together from the Medieval Village MegaKit's pieces (VillageKit):
    /// walls with windows and doors, wooden corner posts, a tiled roof with its gables, a chimney.
    /// The kit's grid is 2 m a wall piece, 3 m to the eaves; a house, byre or smithy is 3 x 2 pieces
    /// (6 x 4 m), a barn 4 x 3, a shed 2 x 2, scaled to the building's tiles (the shape of the
    /// footprint says which). Each picks its own walls (plaster or brick), windows, door and chimney
    /// by its seed.
    ///
    /// The layout is written in the kit's own (glTF) coordinates, where a piece's outside faces +Z
    /// and the house's front (the door) is +Z too. Unity imports the models mirrored in X, so each
    /// piece goes in at (-x, y, z) turned by -yaw: the whole house comes out as the mirror image of
    /// the layout, the same as the kit's own pieces.
    ///
    /// A barn or byre has wide plank doors in the middle of its front (one leaf ajar), no chimney
    /// and no panes. Inside every building stands a dark box, so a window or an open door shows a
    /// dim room, not the empty shell and the sky through the roof.
    public static class KitHouse
    {

        public enum Style { House, Barn, Byre, Shed, Smithy }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        // roof tiles by age: new red, weathered brown, dark with moss, faded
        static readonly Color[] RoofTints =
        {
            new(1f, 1f, 1f), new(0.78f, 0.62f, 0.52f), new(0.58f, 0.56f, 0.5f), new(0.9f, 0.78f, 0.68f), new(0.7f, 0.55f, 0.48f),
        };

        readonly struct Piece
        {
            public readonly string Name;
            public readonly Vector3 At;
            public readonly float Yaw;
            public readonly bool CenterDoor;
            public readonly Vector3 Scale;
            public readonly int Hinge;   // a door leaf: -1 / +1 it reaches from its spot toward -x / +x (Unity's x), 0 not a leaf
            public Piece(string name, Vector3 at, float yaw, bool centerDoor = false, Vector3? scale = null, int hinge = 0)
            {
                Name = name; At = at; Yaw = yaw; CenterDoor = centerDoor; Scale = scale ?? Vector3.one; Hinge = hinge;
            }
        }

        /// A house over the building's tiles; null if a piece is missing from the kit.
        /// `inset`: how far the walls stand in from the tiles' edge. `face`: a point (world x, z) the
        /// front should look toward (a barn's doors toward its yard); null: south, or east.
        public static Transform Build(VillageKit kit, PropMesher.Building h, Transform parent, float inset,
                                      Style style = Style.House, Vector2? face = null)
        {
            // the footprint's shape picks the size in wall pieces: 6 x 4 m, a barn's 8 x 6, a shed's 4 x 4
            float fx = h.Max.x - h.Min.x, fz = h.Max.y - h.Min.y;
            float ratio = Mathf.Max(fx, fz) / Mathf.Max(0.01f, Mathf.Min(fx, fz));
            var (l, d) = ratio < 1.15f ? (2, 2) : ratio < 1.42f ? (4, 3) : (3, 2);
            var pieces = Layout(new System.Random(h.Seed), style, l, d, middleDoor: face != null);
            foreach (var p in pieces)
                if (kit.Get(p.Name) == null)
                {
                    Debug.LogWarning($"[Wayfarer] village kit has no {p.Name}: the house stays simple");
                    return null;
                }

            float sx = h.Max.x - h.Min.x - 2f * inset, sz = h.Max.y - h.Min.y - 2f * inset;
            bool alongX = sx >= sz;
            float length = alongX ? sx : sz, depth = alongX ? sz : sx;
            float scale = Mathf.Min(length / (2f * l), depth / (2f * d));
            var center = new Vector3((h.Min.x + h.Max.x) / 2f, h.Ground + h.Lift, (h.Min.y + h.Max.y) / 2f);
            var house = new GameObject(style.ToString()).transform;
            house.SetParent(parent, false);
            house.position = center;
            // the front (local +Z) to the south (-z), or to the east (+x) when the house runs north-south;
            // toward `face` when it is given
            float yaw = alongX ? 180f : 90f;
            if (face is Vector2 f)
            {
                float dx = f.x - center.x, dz = f.y - center.z;
                if (ratio < 1.15f)   // a square one (a shed) turns any of the four ways, not only along its length
                    yaw = Mathf.Abs(dz) >= Mathf.Abs(dx) ? (dz < 0f ? 180f : 0f) : (dx > 0f ? 90f : -90f);
                else
                    yaw = alongX ? (dz < 0f ? 180f : 0f) : (dx > 0f ? 90f : -90f);
            }
            house.rotation = Quaternion.Euler(0f, yaw, 0f);
            // a byre or a shed is a lower, humbler thing than a house
            house.localScale = new Vector3(scale, scale * (style is Style.Byre or Style.Shed ? 0.85f : 1f), scale);
            var roofTint = RoofTints[(int)((uint)(h.Seed * 2654435761u) >> 16) % RoofTints.Length];
            var block = new MaterialPropertyBlock();

            foreach (var p in pieces)
            {
                var holder = new GameObject(p.Name).transform;
                holder.SetParent(house, false);
                holder.localPosition = new Vector3(-p.At.x, p.At.y, p.At.z);
                holder.localRotation = Quaternion.Euler(0f, -p.Yaw, 0f);
                holder.localScale = p.Scale;
                var model = Object.Instantiate(kit.Get(p.Name), holder, false);   // keeps the model's own turn and size
                if (p.CenterDoor || p.Hinge != 0)
                {
                    var b = LocalBounds(model, holder);
                    float shift = p.Hinge < 0 ? b.max.x : p.Hinge > 0 ? b.min.x : b.center.x;
                    model.transform.localPosition -= new Vector3(shift, 0f, 0f);
                }
                Darken(model);
                if (p.Name.StartsWith("Roof_RoundTiles") && roofTint != Color.white)
                    foreach (var r in model.GetComponentsInChildren<Renderer>())
                    {
                        r.GetPropertyBlock(block);
                        block.SetColor(BaseColorId, roofTint);
                        r.SetPropertyBlock(block);
                    }
            }
            Inside(house, kit, 2f * l, 2f * d);
            return house;
        }

        /// The model's box in the holder's space (from its meshes: exact whatever the turns).
        static Bounds LocalBounds(GameObject model, Transform holder)
        {
            Bounds? all = null;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var m = holder.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var b = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var q = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)));
                    if (all == null) all = new Bounds(q, Vector3.zero);
                    else { var a = all.Value; a.Encapsulate(q); all = a; }
                }
            }
            return all ?? new Bounds();
        }

        static readonly Dictionary<Material, Material> panes = new();
        static Material room;

        /// The kit's glass is almost clear (its own shader tints it): a dark, glossy pane instead,
        /// opaque, so a window shows a pane and not the empty room behind it.
        static void Darken(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("MI_WindowGlass")) continue;
                    if (!panes.TryGetValue(mats[i], out var pane) || pane == null)
                    {
                        pane = new Material(mats[i]) { name = "Window pane" };
                        pane.SetColor("_BaseColor", new Color(0.10f, 0.11f, 0.12f, 1f));
                        pane.SetFloat("_Smoothness", 0.75f);
                        pane.SetFloat("_Surface", 0f);
                        pane.SetFloat("_Blend", 0f);
                        pane.SetFloat("_SrcBlend", 1f);
                        pane.SetFloat("_DstBlend", 0f);
                        pane.SetFloat("_ZWrite", 1f);
                        pane.SetOverrideTag("RenderType", "Opaque");
                        pane.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        pane.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        pane.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
                        panes[mats[i]] = pane;
                    }
                    mats[i] = pane;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// A dark box just inside the walls: the room seen through a window or an open door.
        static void Inside(Transform house, VillageKit kit, float length, float depth)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = box.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col);
            box.name = "Room";
            box.transform.SetParent(house, false);
            const float wall = 0.45f;   // the walls are 0.4 m thick
            box.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            box.transform.localScale = new Vector3(length - 2f * wall, 2.96f, depth - 2f * wall);
            var r = box.GetComponent<MeshRenderer>();
            if (room == null)
            {
                var lit = kit.pieces.Count > 0 ? kit.pieces[0].GetComponentInChildren<Renderer>()?.sharedMaterial : null;
                room = lit != null ? new Material(lit) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                room.name = "Room";
                room.SetTexture("_BaseMap", null);
                room.SetTexture("_BumpMap", null);
                room.SetColor("_BaseColor", new Color(0.05f, 0.04f, 0.035f));
                room.SetFloat("_Smoothness", 0f);
            }
            r.sharedMaterial = room;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// The pieces of one building `l` x `d` wall pieces (2 m each) round, in the kit's
        /// coordinates: the front (+Z) by its use, the other walls mostly plain, wooden corner posts,
        /// a tiled roof with brick gables over it.
        static List<Piece> Layout(System.Random rng, Style style, int l, int d, bool middleDoor)
        {
            float R() => (float)rng.NextDouble();
            var list = new List<Piece>();
            bool farm = style is Style.Barn or Style.Byre;
            bool brick = style is Style.Barn or Style.Byre or Style.Smithy || (style != Style.Shed && R() < 0.35f);
            string mat = brick ? "UnevenBrick" : "Plaster";
            string shape = R() < 0.5f ? "Round" : "Flat";
            string door = R() < 0.5f ? "Round" : "Flat";
            string leaf = R() < 0.5f ? "Door_1_" : "Door_2_";
            string plain = brick ? "Wall_UnevenBrick_Straight" : R() < 0.6f ? "Wall_Plaster_Straight_Base" : "Wall_Plaster_Straight";
            float shutters = R() * 0.9f;   // how many windows have shutters
            float hx = l, hz = d;          // half the length and depth, metres

            void Add(string name, float x, float y, float z, float yaw, bool centerDoor = false) =>
                list.Add(new Piece(name, new Vector3(x, y, z), yaw, centerDoor));

            void Wall(string kind, float x, float z, float yaw)
            {
                switch (kind)
                {
                    case "window":
                        Add($"Wall_{mat}_Window_Wide_{shape}", x, 0f, z, yaw);
                        Add($"Window_Wide_{shape}1", x, 0f, z, yaw);
                        if (R() < shutters) Add($"WindowShutters_Wide_{shape}_{(R() < 0.7f ? "Open" : "Closed")}", x, 0f, z, yaw);
                        break;
                    case "thin":
                        Add($"Wall_{mat}_Window_Thin_Round", x, 0f, z, yaw);
                        Add("Window_Thin_Round1", x, 0f, z, yaw);
                        if (R() < shutters) Add("WindowShutters_Thin_Round_Open", x, 0f, z, yaw);
                        break;
                    case "vent":   // a barn's narrow window: a frame and a dark pane, no shutters
                        Add($"Wall_{mat}_Window_Thin_Round", x, 0f, z, yaw);
                        Add("Window_Thin_Round1", x, 0f, z, yaw);
                        break;
                    case "door":
                        Add($"Wall_{mat}_Door_{door}", x, 0f, z, yaw);
                        Add($"DoorFrame_{door}_WoodDark", x, 0f, z, yaw);
                        Add(leaf + door, x, 0f, z, yaw, centerDoor: true);
                        break;
                    default:
                        Add(plain, x, 0f, z, yaw);
                        break;
                }
            }

            // the front
            var front = new string[l];
            for (int i = 0; i < l; i++) front[i] = "plain";
            switch (style)
            {
                case Style.House:
                {
                    // a path leads to the middle of the front, so the door is there
                    int doorAt = middleDoor ? l / 2 : l == 3 ? (R() < 0.6f ? 1 : R() < 0.5f ? 0 : 2) : (int)(R() * l);
                    for (int i = 0; i < l; i++) front[i] = i == doorAt ? "door" : "window";
                    break;
                }
                case Style.Smithy:
                    front[l / 2] = "door";
                    front[0] = "window";
                    break;
                case Style.Shed:
                    front[(int)(R() * l)] = "door";
                    break;
            }
            for (int i = 0; i < l; i++)
            {
                float x = -hx + 1f + 2f * i;
                bool gate = farm && (l % 2 == 1 ? i == l / 2 : i == l / 2 - 1 || i == l / 2);
                if (!gate) { Wall(front[i], x, hz, 0f); continue; }
                if (l % 2 == 1)   // one arch, a pair of leaves, the right one ajar
                {
                    Add("Wall_Arch", x, 0f, hz, 0f);
                    var pair = new Vector3(0.94f, 1.38f, 1f);
                    list.Add(new Piece("Door_8_Flat", new Vector3(x - 1f, 0f, hz), 0f, scale: pair, hinge: -1));
                    list.Add(new Piece("Door_8_Flat", new Vector3(x + 1f, 0f, hz), -(40f + R() * 50f), scale: pair, hinge: 1));
                }
                else              // two arches, a wide leaf in each, hinged at the outer posts
                {
                    Add("Wall_Arch", x, 0f, hz, 0f);
                    var wide = new Vector3(1.87f, 1.38f, 1f);
                    bool left = i == l / 2 - 1;
                    // the wide leaf swings in (opened out, it would cut through the low eaves)
                    list.Add(new Piece("Door_8_Flat", new Vector3(left ? x - 1f : x + 1f, 0f, hz),
                                       left ? 0f : -(30f + R() * 40f), scale: wide, hinge: left ? -1 : 1));
                }
            }
            // the back: a window in a house, plain otherwise
            int backWindow = style == Style.House ? (int)(R() * l) : -1;
            for (int i = 0; i < l; i++) Wall(i == backWindow ? "window" : "plain", hx - 1f - 2f * i, -hz, 180f);
            // the ends: a narrow window now and then (a hole in a barn)
            for (int j = 0; j < d; j++)
            {
                float z = hz - 1f - 2f * j;
                string end = style == Style.Shed ? "plain" : farm ? "vent" : "thin";
                Wall(j == 0 && R() < 0.5f ? end : "plain", hx, z, 90f);
                Wall(j == 0 && R() < 0.5f ? end : "plain", -hx, z, -90f);
            }
            foreach (var (x, z) in new[] { (hx, hz), (-hx, hz), (hx, -hz), (-hx, -hz) })
                Add("Corner_Exterior_Wood", x, 0f, z, 0f);

            // the roof: tiles over the length, brick gables at the ends
            string roof = (l, d) switch { (4, 3) => "Roof_RoundTiles_6x8", (2, 2) => "Roof_RoundTiles_4x4", _ => "Roof_RoundTiles_4x6" };
            string gable = d == 3 ? "Roof_Front_Brick6" : "Roof_Front_Brick4";
            Add(roof, 0f, 3f, 0f, 90f);
            Add(gable, hx, 3f, 0f, 90f);
            Add(gable, -hx, 3f, 0f, -90f);
            if (style is Style.House or Style.Smithy)
            {
                float side = R() < 0.5f ? -1f : 1f;
                Add(style == Style.Smithy || R() < 0.5f ? "Prop_Chimney" : "Prop_Chimney2", side * (0.8f + R() * (hx - 1.8f)), 3.6f, -0.9f, 0f);
            }
            // (no ivy: the kit's vine hangs off the eaves like a green rag, the same on every house)
            return list;
        }
    }
}
