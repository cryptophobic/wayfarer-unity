using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// A laid-out village's furnishing, as the generator placed it (entities.json "props"): benches,
    /// barrels, crates, buckets, tables, wagons, the smith's cauldron, the inn's lantern, cows,
    /// horses, a dog, villagers. Each stands on its tiles (which the hero cannot walk through) and
    /// looks the way it is told; here they are only drawn. Things come from the village kit (the
    /// Fantasy Props among it), beasts and folk from the unit models.
    public partial class WorldView
    {
        static readonly System.Collections.Generic.Dictionary<string, string> PropModels = new()
        {
            ["bench"] = "Bench", ["barrel"] = "Barrel", ["apple barrel"] = "Barrel_Apples", ["bucket"] = "Bucket_Wooden_1",
            ["crate"] = "Crate_Wooden", ["carrot crate"] = "FarmCrate_Carrot", ["apple crate"] = "FarmCrate_Apple",
            ["sack"] = "Bag", ["table"] = "Table_Large", ["wagon"] = "Prop_Wagon", ["cauldron"] = "Cauldron",
        };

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
            foreach (var p in w.Props)
            {
                var look = Compass(p.facing);
                // the middle of its tiles, in tile coordinates and in the world
                float tx = p.x + p.w / 2f, ty = p.y + p.h / 2f;
                var at = w.ToWorld(tx, ty, Footing(tx, ty));
                var seed = p.x * 7919 + p.y * 31 + w.Seed;
                switch (p.kind)
                {
                    case "villager":
                        if (Villager(parent, p.model, $"Villager {++folk} ({p.role})", at, look, seed) == null) folk--;
                        break;
                    case "cow" or "bull" or "horse" or "donkey" or "dog":
                        if (people == null) break;
                        PlaceAnimal(parent, p.kind == "dog" ? p.breed ?? "husky" : p.kind, p.x, p.y, new System.Random(seed),
                                    new Vector2(tx, ty), Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
                        break;
                    case "lantern":
                    {
                        // on the wall behind its tile, over the door's side
                        var lamp = kit != null ? kit.Get("Lantern_Wall") : null;
                        if (lamp == null) break;
                        var wall = w.ToWorld(p.x + 0.5f, p.y + 0.5f, Footing(p.x + 0.5f, p.y + 0.5f)) - look * 0.38f;
                        var holder = new GameObject("Lantern_Wall").transform;
                        holder.SetParent(parent, false);
                        holder.SetPositionAndRotation(wall + Vector3.up * 2.1f, Quaternion.LookRotation(look));
                        Instantiate(lamp, holder, false);
                        things++;
                        break;
                    }
                    default:
                    {
                        if (kit == null || !PropModels.TryGetValue(p.kind, out var name)) break;
                        var thing = Thing(kit, name, parent, at, look, p.w, p.h);
                        if (thing == null) break;
                        things++;
                        if (p.kind == "table" && p.use == "inn") OnTop(kit, "Mug", thing, parent, look, 0f);
                        if (p.kind == "table" && p.use == "smithy") OnTop(kit, "Pickaxe_Bronze", thing, parent, look, 90f);
                        break;
                    }
                }
            }
            Debug.Log($"[Wayfarer] village life: {folk} villagers, {things} things");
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
            Instantiate(prefab, holder, false);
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
