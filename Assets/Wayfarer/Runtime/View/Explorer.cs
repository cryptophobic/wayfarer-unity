using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Wayfarer.Battle;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Step 1 of docs/exploration-plan.md: a hero walking the world. WASD / arrows / the left stick
    /// move it relative to the camera (Shift or the right trigger runs); it walks only where the
    /// game lets it (walkable tiles, past people; not through passages that are barred by an obstacle
    /// or a shortcut not yet opened), stands on the relief, and the map camera follows it. Entering
    /// a region shows its name for a moment. WorldView adds this component when "Исследование" is on.
    public sealed class Explorer : MonoBehaviour
    {
        const float Radius = 0.28f;        // tiles: the hero's footprint against solid tiles
        float WalkSpeed => view != null ? view.HeroWalkSpeed : 2.4f;   // tiles per second (the World's Inspector)
        float RunSpeed => view != null ? view.HeroRunSpeed : 5.5f;
        const float TurnSpeed = 720f;      // degrees per second

        WorldView view;
        MapCamera mapCamera;
        Transform hero;
        Animator animator;
        int moving;   // 0 standing, 1 walking, 2 running
        readonly HashSet<int> solid = new();   // tile indices closed to the hero besides non-walkable ones
        int region = int.MinValue;
        TextMeshProUGUI banner;
        float bannerTime;
        GameState state;      // the rules, when the world has rules.json / dialogue.json
        ExploreHud hud;
        IconFactory icons;
        readonly Dictionary<string, Sprite> itemIcons = new(), portraits = new();
        PartyJson partyDoc;

        [Tooltip("party.json из Python (tools/export_party.py): герои отряда для меню")]
        [SerializeField] TextAsset party;

        [Header("Бои (временно, для демо)")]
        [Tooltip("Враги в регионах (0–2 группы, не в деревне): подойти близко — бой. Временно, пока бои не приходят из JSON мира.")]
        [SerializeField] bool demoEncounters = true;
        [Tooltip("Отряд в бою: ключи из tactics/data/units.json (knight — Гарт, rogue — Рен, mage — Каел, monk — Елі).")]
        [SerializeField] string[] partyKinds = { "knight", "rogue" };

        DemoEncounters encounters;
        bool fighting;
        int battlesFought;
        // the autosave, made on crossing into a region: where a beaten party starts again
        GameState saved;
        Vector3 savedAt;
        HashSet<int> savedBeaten = new();
        int bumped = -1;      // the barred door just bumped into (said once)

        bool seeAll, passAll;   // for work on the world (keys O and P, in the editor): no fog; nothing bars the way, no battles

        public GameState State => state;

        public Transform Hero => hero;

        /// Called by WorldView after every (re)build of the world.
        public void OnWorldBuilt(WorldView v)
        {
            view = v;
            var w = v.World;
            solid.Clear();
            foreach (var d in w.Doors)   // a passage barred by an obstacle, or a shortcut still shut
                if (d.HasObstacle || d.Kind == "shortcut")
                    for (int dy = 0; dy < 2; dy++)
                    for (int dx = 0; dx < 2; dx++)
                        solid.Add(w.Index(d.Tile.x + dx, d.Tile.y + dy));

            if (hero == null) Spawn(w);
            else hero.position = Ground(hero.position);   // the relief may have changed

            if (w.Rules != null && w.Dialogue != null && (state == null || state.W != w))
            {
                state = new GameState(w, Lang.Current);
                hud = new ExploreHud(transform, state, ItemIcon, Portrait, Party(), () => region, () => hero.position);
                if (view.MapTravel)
                {
                    hud.Travel = TravelTo;
                    hud.TravelRegion = r => view.FootingIn(r) is { } t && TravelTo(t);
                }
                hud.Say(state.Line("intro"), 7f);
            }
            if (demoEncounters && state != null)
            {
                encounters ??= new DemoEncounters();
                encounters.Build(v, transform);
            }
            if (state != null && saved == null) Autosave();
            if (state != null)   // a rebuild brings the obstacles back: clear what is open again
            {
                foreach (var id in state.Opened) v.ClearDoor(id);
                foreach (var s in state.Searched) v.MarkSearched(s);
            }
            if (passAll) v.ShowBars(false);
            UpdateFog();

            if (mapCamera == null && Camera.main != null) mapCamera = Camera.main.GetComponent<MapCamera>();
            Mood()?.EnterBiome(w.Regions.Find(x => x.Id == (region >= 0 ? region : w.StartRegion))?.Biome);
            if (mapCamera != null) mapCamera.FollowTarget(hero, 14f);
        }

        void Spawn(WorldData w)
        {
            var entry = view.People != null ? view.People.For(view.HeroKind) : null;
            Transform model;
            if (entry != null)
            {
                model = Instantiate(entry.model).transform;
                UnitModels.Dress(model, entry, 1);
                UnitModels.KeepProps(model, entry.props);
                model.localScale *= view.PeopleScale;
                if (!model.TryGetComponent(out animator)) animator = model.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = entry.controller;
                animator.applyRootMotion = false;
            }
            else   // no models built yet: a capsule still shows where the hero is
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Capsule).transform;
                Destroy(model.GetComponent<Collider>());
                model.localScale = new Vector3(0.4f, 0.4f, 0.4f);
            }
            hero = new GameObject("Hero").transform;
            HerbGatherer.Hero = hero;
            hero.SetParent(transform, false);
            model.SetParent(hero, false);
            model.localPosition = entry != null ? Vector3.zero : Vector3.up * 0.4f;
            var start = view.StartTile();   // the world file's start, or the place picked in the Inspector
            hero.position = Ground(w.ToWorld(start.x + 0.5f, start.y + 0.5f));
            BuildBanner();
        }

        /// To a tile picked on the map (in the editor, for work on the look): the nearest one to stand on.
        bool TravelTo(Vector2Int tile)
        {
            var at = view.NearestFooting(tile.x, tile.y);
            if (at == null) return false;
            hero.position = Ground(view.World.ToWorld(at.Value.x + 0.5f, at.Value.y + 0.5f));
            return true;
        }

        void Update()
        {
            if (hero == null || view == null || view.World == null) return;
            if (fighting) { SetWalking(false, 1f); return; }   // the screen is darkening into a battle
            var w = view.World;
            if (hud != null)
            {
                var gp = Gamepad.current;
                var kbNow = Keyboard.current;
                if (gp != null && (gp.wasUpdatedThisFrame && (gp.leftStick.ReadValue().sqrMagnitude > 0.1f || gp.buttonSouth.isPressed || gp.buttonNorth.isPressed || gp.dpad.ReadValue() != Vector2.zero)))
                    hud.ShowPadKeys(true);
                else if (kbNow != null && kbNow.anyKey.wasPressedThisFrame) hud.ShowPadKeys(false);
                hud.Tick(Time.deltaTime);
                if (GameKeys()) { SetWalking(false, 1f); FadeBanner(); return; }   // talking or reading: no walking
            }
            var input = ReadMove(out bool run);

            if (input.sqrMagnitude > 0.01f)
            {
                float yaw = mapCamera != null ? mapCamera.Yaw : 0f;
                var dir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
                float speed = (run ? RunSpeed : WalkSpeed) * Mathf.Min(1f, input.magnitude);
                var step = dir.normalized * speed * Time.deltaTime;
                // one axis at a time, so the hero slides along walls instead of sticking to them
                var p = hero.position;
                bool moved = false;
                if (Free(p.x + step.x, p.z)) { p.x += step.x; moved = true; } else Bump(p.x + step.x, p.z);
                if (Free(p.x, p.z + step.z)) { p.z += step.z; moved = true; } else Bump(p.x, p.z + step.z);
                if (moved && Mathf.Abs(step.x) + Mathf.Abs(step.z) > 0f && bumped >= 0 && Clear(p)) bumped = -1;
                hero.position = Ground(p);
                var look = Quaternion.LookRotation(dir, Vector3.up);
                hero.rotation = Quaternion.RotateTowards(hero.rotation, look, TurnSpeed * Time.deltaTime);
                SetWalking(true, speed / WalkSpeed, run);
            }
            else SetWalking(false, 1f);

            var tile = w.ToTile(hero.position);
            if (w.InBounds(tile.x, tile.y))
            {
                int r = w.RegionAt(tile.x, tile.y);
                if (state != null)
                {
                    var won = state.Arrive(tile.x, tile.y);
                    if (won != null) hud.Say(won, 30f);
                }
                if (r != WorldData.Wall && r != region)
                {
                    region = r;
                    state?.Visit(r);
                    if (state != null) Autosave();
                    Mood()?.EnterBiome(w.Regions.Find(x => x.Id == r)?.Biome);
                    UpdateFog();
                    var name = state != null ? state.RegionName(r) : w.Regions.Find(x => x.Id == r)?.NameUk;
                    if (!string.IsNullOrEmpty(name)) ShowBanner(name);
                }
            }
            FadeBanner();

            if (encounters != null && state != null && !fighting && !passAll)
            {
                var g = encounters.Touching(hero.position, r => state.Visited.Contains(r));
                if (g != null) Fight(g);
            }
        }

        MoodLook mood;

        /// The moods of places (on the world's object; added if a scene has none yet).
        MoodLook Mood()
        {
            if (mood == null && view != null && !view.TryGetComponent(out mood)) mood = view.gameObject.AddComponent<MoodLook>();
            return mood;
        }

        // ---------- battles (temporary, for the demo) ----------

        void Autosave()
        {
            saved = state.Copy();
            savedAt = hero.position;
            savedBeaten = new HashSet<int>(encounters?.Beaten ?? new HashSet<int>());
        }

        /// Into battle with a group, right there on the map: the board is the patch of the world
        /// round them (MapBattle), the Battle scene brings the rules (Python), the HUD and its camera;
        /// the world's camera, HUD and walking hero step aside meanwhile, and come back after.
        void Fight(DemoEncounters.Group g)
        {
            fighting = true;
            SetWalking(false, 1f);
            var scene = gameObject.scene;
            // the world's camera, and every screen of its own (the HUD, the region's banner) wherever it hangs
            var roots = scene.GetRootGameObjects().Where(o => o.activeSelf && o.GetComponent<Camera>() != null).ToList();
            roots.AddRange(scene.GetRootGameObjects()
                                .SelectMany(o => o.GetComponentsInChildren<Canvas>(false))
                                .Where(c => c.isRootCanvas)
                                .Select(c => c.gameObject));
            roots.Add(hero.gameObject);
            if (g.Go != null) roots.Add(g.Go);   // the battle draws the foes itself
            var map = MapBattle.Around(view, hero.position, g.At);
            var biome = view.World.Regions.Find(x => x.Id == g.Region)?.Biome ?? "";
            // the screen darkens with "Засідка!" first; the battle loads behind the dark and lightens it
            ScreenFade.Out(0.55f, Lang.T("explore.ambush"), () =>
            {
                foreach (var o in roots) o.SetActive(false);
                Encounter.Begin(new Encounter.Request
                {
                    Heroes = partyKinds, Enemies = g.Kinds, Biome = biome, Seed = view.World.Seed * 101 + g.Id * 7 + battlesFought++,
                    Map = map,
                    Done = winner =>
                    {
                        foreach (var o in roots) if (o != null) o.SetActive(true);
                        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                        fighting = false;
                        if (winner == 0)
                        {
                            encounters.Beat(g);
                            hud.Say(Lang.T("explore.won"), 5f);
                        }
                        else if (winner == 1) Defeated();
                        else g.Armed = false;   // the battle did not start: not again until you step away
                        ScreenFade.In(0.6f);
                    },
                });
            });
        }

        /// The party fell: back to the autosave (the things, the doors, the beaten groups, the place).
        void Defeated()
        {
            state.RestoreFrom(saved);
            encounters.Beaten.Clear();
            encounters.Beaten.UnionWith(savedBeaten);
            hero.position = savedAt;
            region = int.MinValue;
            view.Rebuild();   // the doors and spots as they were then; OnWorldBuilt puts the rest back
            hud.Refresh();
            hud.Say(Lang.T("explore.lost"), 6f);
        }

        static Vector2 ReadMove(out bool run)
        {
            var v = Vector2.zero;
            run = false;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
                run |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                var stick = pad.leftStick.ReadValue();
                if (stick.sqrMagnitude > v.sqrMagnitude) v = stick;
                run |= pad.rightTrigger.ReadValue() > 0.5f;
            }
            return Vector2.ClampMagnitude(v, 1f);
        }

        /// Whether the hero's footprint at world (x, z) touches only open tiles.
        bool Free(float x, float z)
        {
            var w = view.World;
            for (int i = 0; i < 4; i++)
            {
                float cx = x + (i % 2 == 0 ? -Radius : Radius), cz = z + (i < 2 ? -Radius : Radius);
                var t = w.ToTile(new Vector3(cx, 0f, cz));
                if (state != null ? state.Solid(t.x, t.y, people: false) && !(passAll && w.InBounds(t.x, t.y) && w.IsWalkable(t.x, t.y))
                    : !w.InBounds(t.x, t.y) || !w.IsWalkable(t.x, t.y) || solid.Contains(w.Index(t.x, t.y))) return false;
            }
            return true;
        }

        bool Clear(Vector3 p) => Free(p.x + Radius * 0.5f, p.z) && Free(p.x - Radius * 0.5f, p.z) &&
                                 Free(p.x, p.z + Radius * 0.5f) && Free(p.x, p.z - Radius * 0.5f);

        /// Walking into a barred door tells you what it is, once.
        void Bump(float x, float z)
        {
            if (state == null || passAll) return;
            var w = view.World;
            for (int i = 0; i < 4; i++)
            {
                var t = w.ToTile(new Vector3(x + (i % 2 == 0 ? -Radius : Radius), 0f, z + (i < 2 ? -Radius : Radius)));
                var d = state.DoorAt(t.x, t.y);
                if (d == null || !state.Barred(d) || d.Id == bumped) continue;
                bumped = d.Id;
                hud.Say(state.Blocks(d, region));
                return;
            }
        }

        /// Here and next door (through any passage) in full, the rest you've been to as stubs, the
        /// rest under fog.
        void UpdateFog()
        {
            if (state == null || view == null) return;
            var w = view.World;
            int here = region >= 0 ? region : w.StartRegion;
            var near = new HashSet<int> { here };
            foreach (var d in w.Doors)
            {
                if (d.A == here) near.Add(d.B);
                if (d.B == here) near.Add(d.A);
            }
            if (seeAll) { view.ApplyFog(_ => 2); return; }
            view.ApplyFog(r => !state.Visited.Contains(r) ? 0 : near.Contains(r) ? 2 : 1);
        }

        // ---------- pictures for the menus ----------

        Sprite ItemIcon(string item)
        {
            if (item == null) return null;
            if (itemIcons.TryGetValue(item, out var s)) return s;
            icons ??= new IconFactory();
            return itemIcons[item] = icons.Snap(view.ItemModel(item), new Vector3(0.45f, -0.75f, 0.55f), 0.85f);
        }

        Sprite Portrait(string kind)
        {
            if (portraits.TryGetValue(kind, out var s)) return s;
            var model = view.PersonModel(kind);
            icons ??= new IconFactory();
            // from the front, a little from above: head and shoulders
            return portraits[kind] = model == null ? null
                : view.GrownUp(kind) ? icons.Snap(model, new Vector3(0.25f, -0.2f, -1f), 0.95f, 0.36f, 0.28f)
                : icons.Snap(model, new Vector3(0.25f, -0.2f, -1f), 0.95f, 0.22f, 0.55f);
        }

        PartyJson Party()
        {
#if UNITY_EDITOR
            if (party == null) party = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Wayfarer/Party/party.json");
#endif
            if (partyDoc == null && party != null) partyDoc = JsonUtility.FromJson<PartyJson>(party.text);
            return partyDoc;
        }

        void OnDestroy() => icons?.Dispose();

        // ---------- the game's keys ----------

        /// Talk, journal, items, search / use. Returns true while a window is open (no walking).
        bool GameKeys()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool act = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                       || pad != null && pad.buttonSouth.wasPressedThisFrame;
            bool back = kb != null && kb.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame;
            if (hud.Talking >= 0)
            {
                int move = 0;
                if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) move = -1;
                if (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) move = 1;
                if (pad != null && pad.dpad.up.wasPressedThisFrame) move = -1;
                if (pad != null && pad.dpad.down.wasPressedThisFrame) move = 1;
                hud.TalkKey(move, act, back);
                return true;
            }
            bool menu = kb != null && (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) ||
                        pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame);   // triangle: the things
            bool journal = kb != null && kb.jKey.wasPressedThisFrame;
            bool map = kb != null && kb.mKey.wasPressedThisFrame || pad != null && pad.selectButton.wasPressedThisFrame;
            if (kb != null && kb.lKey.wasPressedThisFrame && Mood() is { } moodLook)   // for work on the look: another light
                hud.Say(moodLook.NextLook(), 2.5f);
            if (view.MapTravel && kb != null)   // for work on the world, only in the editor
            {
                string Say(string ru, string uk, string en) => Lang.Current == "ru" ? ru : Lang.Current == "en" ? en : uk;
                if (kb.oKey.wasPressedThisFrame)
                {
                    seeAll = !seeAll;
                    UpdateFog();
                    hud.Say(seeAll ? Say("вся карта открыта (O — вернуть туман)", "уся мапа відкрита (O — повернути туман)", "the whole map in sight (O: the fog back)")
                                   : Say("туман вернулся", "туман повернувся", "the fog is back"), 2.5f);
                }
                if (kb.pKey.wasPressedThisFrame)
                {
                    passAll = !passAll;
                    view.ShowBars(!passAll);
                    hud.Say(passAll ? Say("препятствия убраны, бои выключены (P — вернуть)", "перешкоди прибрано, бої вимкнено (P — повернути)", "nothing bars the way, no battles (P: back)")
                                    : Say("препятствия на месте", "перешкоди на місці", "the obstacles are back"), 2.5f);
                }
            }
            if (hud.MenuOpen)
            {
                bool left = kb != null && (kb.qKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) || pad != null && pad.leftShoulder.wasPressedThisFrame;
                bool right = kb != null && (kb.eKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) || pad != null && pad.rightShoulder.wasPressedThisFrame;
                if (back || menu) hud.CloseMenu();
                else if (pad != null && hud.CurrentPage == ExploreHud.Page.Items && PadInMenu(pad)) { }
                else if (pad != null && hud.CurrentPage == ExploreHud.Page.Party && PadParty(pad)) { }
                else if (hud.CurrentPage == ExploreHud.Page.Settings && UpDown(kb, pad) is var dy && dy != 0) hud.PadSettings(dy);
                else if (kb != null && kb.cKey.wasPressedThisFrame && hud.CurrentPage == ExploreHud.Page.Items) hud.PadCraft();
                else if (journal) hud.ToggleMenu(ExploreHud.Page.Journal);
                else if (map) hud.ToggleMenu(ExploreHud.Page.Map);
                else if (left) hud.NextTab(-1);
                else if (right) hud.NextTab(1);
                return true;
            }
            if (kb == null && pad == null) return false;
            if (menu) { hud.OpenMenu(ExploreHud.Page.Items); return true; }
            if (journal) { hud.OpenMenu(ExploreHud.Page.Journal); return true; }
            if (map) { hud.OpenMenu(ExploreHud.Page.Map); return true; }
            if (pad != null && pad.rightShoulder.wasPressedThisFrame) hud.Next(1);
            if (pad != null && pad.leftShoulder.wasPressedThisFrame) hud.Next(-1);
            if (pad != null && pad.dpad.right.wasPressedThisFrame) hud.Next(1);
            if (pad != null && pad.dpad.left.wasPressedThisFrame) hud.Next(-1);
            if (kb != null)
                for (int i = 0; i < 8; i++)
                    if (kb[(UnityEngine.InputSystem.Key)((int)UnityEngine.InputSystem.Key.Digit1 + i)].wasPressedThisFrame && i < state.Inventory.Count)
                    {
                        hud.Selected = i;
                        hud.Refresh();
                    }
            // the item in hand on whatever passage is near (square, or F)
            if (kb != null && kb.fKey.wasPressedThisFrame || pad != null && pad.buttonWest.wasPressedThisFrame) Interact(doorsOnly: true);
            if (act) Interact();
            return false;
        }

        /// Up or down pressed now (d-pad, arrows, W/S): -1, 1, else 0.
        static int UpDown(Keyboard kb, Gamepad pad)
        {
            if (pad != null && pad.dpad.up.wasPressedThisFrame || kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) return -1;
            if (pad != null && pad.dpad.down.wasPressedThisFrame || kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) return 1;
            return 0;
        }

        bool PadParty(Gamepad pad)
        {
            int dx = pad.dpad.right.wasPressedThisFrame ? 1 : pad.dpad.left.wasPressedThisFrame ? -1 : 0;
            int dy = pad.dpad.down.wasPressedThisFrame ? 1 : pad.dpad.up.wasPressedThisFrame ? -1 : 0;
            if (dx == 0 && dy == 0) return false;
            hud.PadParty(dx, dy);
            return true;
        }

        /// The gamepad on the items page: the d-pad over the bag, the cross uses the item (the menu
        /// closes; at a barred passage it is tried on it), the square makes something. True if handled.
        bool PadInMenu(Gamepad pad)
        {
            int dx = pad.dpad.right.wasPressedThisFrame ? 1 : pad.dpad.left.wasPressedThisFrame ? -1 : 0;
            int dy = pad.dpad.down.wasPressedThisFrame ? 1 : pad.dpad.up.wasPressedThisFrame ? -1 : 0;
            if (dx != 0 || dy != 0) { hud.PadMove(dx, dy); return true; }
            if (pad.buttonWest.wasPressedThisFrame) { hud.PadCraft(); return true; }
            if (pad.buttonSouth.wasPressedThisFrame && hud.Inspected != null)
            {
                hud.Selected = state.Inventory.IndexOf(hud.Inspected);
                hud.CloseMenu();
                hud.Refresh();
                Interact(doorsOnly: true);
                return true;
            }
            return false;
        }

        /// The nearest thing in front of the hero: a person to talk to, a spot to search, a barred
        /// door to use the selected item on (or a gate to open from its side). doorsOnly: just the
        /// passage (an item chosen in the menu); with none near, say what is in hand.
        void Interact(bool doorsOnly = false)
        {
            var w = view.World;
            var front = hero.position + hero.forward * 0.6f;
            float Dist(Vector2Int topLeft)
            {
                var c = w.ToWorld(topLeft.x + 1, topLeft.y + 1);
                return Vector2.Distance(new Vector2(front.x, front.z), new Vector2(c.x, c.z));
            }
            float best = 1.5f;
            int npc = -1, spot = -1;
            Door door = null;
            float DistTo(Vector3 c) => Vector2.Distance(new Vector2(front.x, front.z), new Vector2(c.x, c.z));
            for (int i = 0; i < w.Npcs.Count && !doorsOnly; i++)   // where she stands now (she may walk about)
                if (DistTo(view.NpcAt(i)) < best) { best = DistTo(view.NpcAt(i)); npc = i; spot = -1; door = null; }
            for (int i = 0; i < w.Spots.Count && !doorsOnly; i++)
                if (Dist(w.Spots[i].Tile) < best) { best = Dist(w.Spots[i].Tile); spot = i; npc = -1; door = null; }
            foreach (var d in w.Doors)
                if (state.Barred(d) && Dist(d.Tile) < best + 0.5f) { best = Dist(d.Tile) - 0.5f; door = d; npc = -1; spot = -1; }

            if (npc >= 0) { hud.OpenTalk(npc); return; }
            if (spot >= 0)
            {
                hud.Say(state.Search(spot));
                view.MarkSearched(spot);
                if (state.Inventory.Count > 0) hud.Selected = state.Inventory.Count - 1;
                hud.Refresh();
                return;
            }
            if (door == null)
            {
                if (doorsOnly && hud.SelectedItem != null)
                    hud.Say(Lang.T("explore.inHandPad", state.ItemName(hud.SelectedItem)), 4f);
                return;
            }
            bool cleared;
            string text;
            if (!door.HasObstacle) (cleared, text) = state.OpenShortcut(door, region);
            else if (hud.SelectedItem == null) (cleared, text) = (false, state.Blocks(door, region));
            else (cleared, text) = state.Use(hud.SelectedItem, door);
            if (cleared) view.ClearDoor(door.Id);
            hud.Say(text);
        }

        Vector3 Ground(Vector3 p) => new(p.x, view.GroundAt(p), p.z);

        void SetWalking(bool on, float pace, bool run = false)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            // a run of its own when the model has one (built before it: the walk, only quicker)
            run &= on && animator.HasState(0, RunHash);
            if (run) pace *= WalkSpeed / RunSpeed;
            animator.speed = !on ? 1f : run ? Mathf.Clamp(pace, 0.5f, 1f) * view.HeroRunAnim : Mathf.Clamp(pace, 0.8f, 1.8f) * view.HeroWalkAnim;
            int now = !on ? 0 : run ? 2 : 1;
            if (now == moving) return;
            moving = now;
            animator.CrossFadeInFixedTime(now == 2 ? UnitAnims.Run : now == 1 ? UnitAnims.Walk : UnitAnims.Idle, 0.15f);
        }

        static readonly int RunHash = Animator.StringToHash(UnitAnims.Run);

        // ---------- the region's name on entry ----------

        void BuildBanner()
        {
            var canvasGo = new GameObject("Explore HUD", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var go = new GameObject("Region", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -60f);
            rt.sizeDelta = new Vector2(1400f, 90f);
            banner = go.GetComponent<TextMeshProUGUI>();
            banner.fontSize = 56;
            banner.alignment = TextAlignmentOptions.Center;
            banner.color = new Color(1f, 0.95f, 0.82f, 0f);
            banner.outlineWidth = 0.2f;
            banner.outlineColor = new Color32(30, 20, 10, 255);
            banner.raycastTarget = false;
        }

        void ShowBanner(string text)
        {
            if (banner == null) return;
            banner.text = text;
            bannerTime = 0f;
        }

        void FadeBanner()
        {
            if (banner == null || string.IsNullOrEmpty(banner.text)) return;
            bannerTime += Time.deltaTime;
            // in for half a second, stay two, out for one
            float a = bannerTime < 0.5f ? bannerTime / 0.5f : bannerTime < 2.5f ? 1f : Mathf.Clamp01(1f - (bannerTime - 2.5f));
            var c = banner.color;
            banner.color = new Color(c.r, c.g, c.b, a);
        }
    }
}
