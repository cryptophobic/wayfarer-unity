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
                        Instantiate(piece, holder, false);
                        things++;
                        continue;
                    }
                    var thing = Thing(kit, row.model, parent, at, look, p.w, p.h);
                    if (thing == null) { unknown.Add(row.model); continue; }
                    things++;
                    if (!string.IsNullOrEmpty(row.onTop)) OnTop(kit, row.onTop, thing, parent, look, row.onTopRoll);
                }
                else if (people != null && people.For(p.breed ?? p.kind) != null)
                    PlaceAnimal(parent, p.breed ?? p.kind, p.x, p.y, new System.Random(seed),
                                new Vector2(tx, ty), Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
                else
                    unknown.Add(p.kind);
            }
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
