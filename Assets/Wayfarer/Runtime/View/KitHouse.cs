using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// A village house put together from the Medieval Village MegaKit's pieces (VillageKit): walls
    /// with windows and a door, wooden corner posts, a tiled roof with its gables and a chimney.
    /// The kit's grid is 2 m a wall piece, 3 m to the eaves; a house is 3 x 2 pieces (6 x 4 m) under
    /// the kit's 4 x 6 roof, scaled to the building's tiles. Each house picks its own walls (plaster
    /// or brick), windows (round or square, with shutters or without), door and chimney by its seed.
    ///
    /// The layout is written in the kit's own (glTF) coordinates, where a piece's outside faces +Z
    /// and the house's front (the door) is +Z too. Unity imports the models mirrored in X, so each
    /// piece goes in at (-x, y, z) turned by -yaw: the whole house comes out as the mirror image of
    /// the layout, the same as the kit's own pieces.
    ///
    /// A barn is the same box in stone, without a chimney or windows in front, with wide plank
    /// doors in the middle (one leaf ajar). Inside every house stands a dark box, so a window or an
    /// open door shows a dim room, not the empty shell and the sky through the roof.
    public static class KitHouse
    {
        public const float Length = 6f, Depth = 4f;   // the walls' footprint, kit metres

        public enum Style { House, Barn }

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
            var pieces = style == Style.Barn ? BarnLayout(new System.Random(h.Seed)) : Layout(new System.Random(h.Seed));
            foreach (var p in pieces)
                if (kit.Get(p.Name) == null)
                {
                    Debug.LogWarning($"[Wayfarer] village kit has no {p.Name}: the house stays simple");
                    return null;
                }

            float sx = h.Max.x - h.Min.x - 2f * inset, sz = h.Max.y - h.Min.y - 2f * inset;
            bool alongX = sx >= sz;
            float length = alongX ? sx : sz, depth = alongX ? sz : sx;
            float scale = Mathf.Min(length / Length, depth / Depth);
            var center = new Vector3((h.Min.x + h.Max.x) / 2f, h.Ground + h.Lift, (h.Min.y + h.Max.y) / 2f);
            var house = new GameObject(style == Style.Barn ? "Barn" : "House").transform;
            house.SetParent(parent, false);
            house.position = center;
            // the front (local +Z) to the south (-z), or to the east (+x) when the house runs north-south;
            // toward `face` when it is given
            float yaw = alongX ? 180f : 90f;
            if (face is Vector2 f)
                yaw = alongX ? (f.y < center.z ? 180f : 0f) : (f.x > center.x ? 90f : -90f);
            house.rotation = Quaternion.Euler(0f, yaw, 0f);
            house.localScale = Vector3.one * scale;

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
            }
            Inside(house, kit);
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
        static void Inside(Transform house, VillageKit kit)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = box.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col);
            box.name = "Room";
            box.transform.SetParent(house, false);
            const float wall = 0.45f;   // the walls are 0.4 m thick
            box.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            box.transform.localScale = new Vector3(Length - 2f * wall, 2.96f, Depth - 2f * wall);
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

        /// A barn: stone walls, wide plank doors in the middle of the front, the right leaf ajar.
        static List<Piece> BarnLayout(System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            var list = new List<Piece>();
            const string stone = "Wall_UnevenBrick_Straight";
            void Add(string name, float x, float z, float yaw) => list.Add(new Piece(name, new Vector3(x, 0f, z), yaw));

            Add(stone, -2f, Depth / 2f, 0f);
            Add("Wall_Arch", 0f, Depth / 2f, 0f);
            Add(stone, 2f, Depth / 2f, 0f);
            // the leaves stretched to fill the arch: 2 m wide, 3 m high; hinged at its posts
            var leaf = new Vector3(0.94f, 1.38f, 1f);
            list.Add(new Piece("Door_8_Flat", new Vector3(-1f, 0f, Depth / 2f), 0f, scale: leaf, hinge: -1));
            list.Add(new Piece("Door_8_Flat", new Vector3(1f, 0f, Depth / 2f), 40f + R() * 50f, scale: leaf, hinge: 1));
            for (int i = 0; i < 3; i++) Add(stone, 2f - 2f * i, -Depth / 2f, 180f);
            Add(R() < 0.4f ? "Wall_UnevenBrick_Window_Thin_Round" : stone, Length / 2f, 1f, 90f);
            Add(stone, Length / 2f, -1f, 90f);
            Add(stone, -Length / 2f, 1f, -90f);
            Add(stone, -Length / 2f, -1f, -90f);
            foreach (var (x, z) in new[] { (3f, 2f), (-3f, 2f), (3f, -2f), (-3f, -2f) })
                Add("Corner_Exterior_Wood", x, z, 0f);
            list.Add(new Piece("Roof_RoundTiles_4x6", new Vector3(0f, 3f, 0f), 90f));
            list.Add(new Piece("Roof_Front_Brick4", new Vector3(Length / 2f, 3f, 0f), 90f));
            list.Add(new Piece("Roof_Front_Brick4", new Vector3(-Length / 2f, 3f, 0f), -90f));
            if (R() < 0.5f)
                list.Add(new Piece(R() < 0.5f ? "Prop_Vine1" : "Prop_Vine4", new Vector3((R() < 0.5f ? -1f : 1f) * 2.4f, 3f, Depth / 2f + 0.1f), 0f));
            return list;
        }

        /// The pieces of one house, in the kit's coordinates.
        static List<Piece> Layout(System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            var list = new List<Piece>();
            bool brick = R() < 0.35f;
            string mat = brick ? "UnevenBrick" : "Plaster";
            string shape = R() < 0.5f ? "Round" : "Flat";
            string door = R() < 0.5f ? "Round" : "Flat";
            string leaf = R() < 0.5f ? "Door_1_" : "Door_2_";
            string plain = brick ? "Wall_UnevenBrick_Straight" : R() < 0.6f ? "Wall_Plaster_Straight_Base" : "Wall_Plaster_Straight";
            float shutters = R() * 0.9f;   // how many windows have shutters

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

            // front (+Z): window, door, window; the door sometimes off the middle
            int doorAt = R() < 0.6f ? 1 : R() < 0.5f ? 0 : 2;
            for (int i = 0; i < 3; i++) Wall(i == doorAt ? "door" : "window", -2f + 2f * i, Depth / 2f, 0f);
            // back (-Z): one window among plain walls
            int backWindow = (int)(R() * 3f);
            for (int i = 0; i < 3; i++) Wall(i == backWindow ? "window" : "plain", 2f - 2f * i, -Depth / 2f, 180f);
            // the ends: a narrow window on one piece of each now and then
            Wall(R() < 0.5f ? "thin" : "plain", Length / 2f, 1f, 90f);
            Wall("plain", Length / 2f, -1f, 90f);
            Wall(R() < 0.5f ? "thin" : "plain", -Length / 2f, 1f, -90f);
            Wall("plain", -Length / 2f, -1f, -90f);
            foreach (var (x, z) in new[] { (3f, 2f), (-3f, 2f), (3f, -2f), (-3f, -2f) })
                Add("Corner_Exterior_Wood", x, 0f, z, 0f);

            Add("Roof_RoundTiles_4x6", 0f, 3f, 0f, 90f);
            Add("Roof_Front_Brick4", Length / 2f, 3f, 0f, 90f);
            Add("Roof_Front_Brick4", -Length / 2f, 3f, 0f, -90f);
            float side = R() < 0.5f ? -1f : 1f;
            Add(R() < 0.5f ? "Prop_Chimney" : "Prop_Chimney2", side * (0.8f + R() * 1.2f), 3.6f, -0.9f, 0f);
            if (R() < 0.45f)   // ivy down one front corner
                Add(R() < 0.5f ? "Prop_Vine1" : "Prop_Vine2", (R() < 0.5f ? -1f : 1f) * 2.4f, 3f, Depth / 2f + 0.1f, 0f);
            return list;
        }
    }
}
