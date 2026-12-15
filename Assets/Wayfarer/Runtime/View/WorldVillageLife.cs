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
            foreach (var p in w.Props)
            {
                var look = Compass(p.facing);
                // the middle of its tiles, in tile coordinates and in the world
                float tx = p.x + p.w / 2f, ty = p.y + p.h / 2f;
                var at = w.ToWorld(tx, ty, Footing(tx, ty));
                var seed = p.x * 7919 + p.y * 31 + w.Seed;
                if (p.kind == "villager")
                {
                    // the kit says who plays the role; an older file named the model itself
                    var person = (kit != null ? kit.PersonFor(p.role) : null) ?? p.model ?? "villager";
                    if (Villager(parent, person, $"Villager {++folk} ({p.role})", at, look, seed) == null) folk--;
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
                    var thing = Thing(kit, row.model, parent, at, look, p.w, p.h);
                    if (thing == null) { unknown.Add(row.model); continue; }
                    things++;
                    if (p.w == 1 && p.h == 1 && Loose(p.kind)) Unsquare(thing, seed);
                    if (!string.IsNullOrEmpty(row.onTop)) OnTop(kit, row.onTop, thing, parent, look, row.onTopRoll);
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
            StreetDogs(parent);
            Debug.Log($"[Wayfarer] village life: {folk} villagers, {things} things");
            if (unknown.Count > 0)
                Debug.LogWarning($"[Wayfarer] village: nothing to draw for {string.Join(", ", unknown)} " +
                                 "(add it to Resources/VillageKit: Things, or to the unit models)");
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

        /// A small thing lying on top of a table: `roll` 90 lays a tool on its side.
        void OnTop(VillageKit kit, string name, Transform table, Transform parent, Vector3 look, float roll)
        {
            var prefab = kit.Get(name);
            if (prefab == null) return;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(table.position, Quaternion.LookRotation(look) * Quaternion.Euler(0f, 30f, roll));
            Battle.HeldItems.Tint(Instantiate(prefab, holder, false));
            float top = Bounds(table).max.y;
            holder.position += Vector3.up * (top - Bounds(holder).min.y);
        }

        Transform Villager(Transform parent, string kind, string name, Vector3 at, Vector3 look, int seed)
        {
            var entry = people != null ? people.For(kind) ?? people.For("villager") : null;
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

            var holder = new GameObject($"Load {load}").transform;
            holder.SetParent(wagon, true);
            holder.SetPositionAndRotation(centre, wagon.rotation);
            var rng = new System.Random(seed);
            if (load == "hay")
            {
                var atlas = new ColorAtlas();
                var go = new GameObject("Hay");
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = Own(PropMesher.BuildHayLoad(width, length, seed, atlas));
                var mat = Own(MakeMaterial(Color.white));
                mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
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
                    piece.localScale = Vector3.one * fit;
                    piece.localPosition = new Vector3((side - 0.5f) * cell, 0f, (i + 0.5f) / along * length - length / 2f);
                    StandOn(piece, bed);
                }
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
            if (swims)
            {
                // sitting in the water, feet under (WorldView.BuildWater: the surface is the bed's height less 0.07)
                critter.may = p => { var t = TileOf(p); return OnWater(t.x, t.y); };
                critter.height = p => { var t = TileOf(p); return World.ElevationAt(t.x, t.y) - 0.07f - 0.12f; };   // deep enough to hide the feet
            }
            else
            {
                critter.may = p => { var t = TileOf(p); return OnFoot(t.x, t.y); };
                critter.height = GroundAt;
            }
            at.y = critter.height(at);
            holder.SetPositionAndRotation(at, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            // the tilt goes on a pivot of its own: the model keeps the turn its file came with
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(holder, false);
            Instantiate(prefab, pivot, false);
            critter.Begin(pivot, seed);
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
                for (int i = 0; i < count; i++)
                {
                    var t = tiles[rng.Next(tiles.Count)];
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
