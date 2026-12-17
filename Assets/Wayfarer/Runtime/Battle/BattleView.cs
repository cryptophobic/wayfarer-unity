using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using Wayfarer.View;
using Wayfarer.World;

namespace Wayfarer.Battle
{
    /// Plays back battles exported by tools/export_battle.py: a board, units as primitives and a
    /// HUD to step through. Every frame of the document holds the full state, so stepping back or
    /// jumping is just showing that state; the animations between frames are decoration on top.
    /// Keys: Space play/pause, Right/Left step, PageUp/PageDown (or [ ]) previous/next battle,
    /// C free camera on/off, F full screen.
    public sealed class BattleView : MonoBehaviour
    {
        [SerializeField] List<TextAsset> battles = new();
        [SerializeField] int index;
        [SerializeField] Material baseMaterial;
        [SerializeField] UnitModels models;           // kinds without a model are drawn as primitives
        [SerializeField] MapCamera mapCamera;
        [SerializeField] bool autoplay = true;
        [SerializeField] float gap = 0.25f;           // seconds between steps at speed 1

        [Header("Живой бой (Python)")]
        [Tooltip("Играть не записанные бои, а живой: правила считает Python (tools/serve.py). [ ] — новый бой (Python перезапускается, правки в нём подхватываются).")]
        [SerializeField] bool live;
        [Tooltip("Папка Python-проекта; путь от папки Unity-проекта или полный.")]
        [SerializeField] string pythonProject = "../../PycharmProjects/Wayfarer";
        [Tooltip("Python внутри неё (виртуальное окружение).")]
        [SerializeField] string pythonExe = ".venv/Scripts/python.exe";
        [Tooltip("Сценарий из tactics/data/scenarios.json.")]
        [SerializeField] string liveScenario = "knight_rogue_vs_troll";
        [SerializeField] int liveSeed;
        [Tooltip("ИИ ходит и за героев (как в записанных боях). Выключено — героями управляете вы: клик по клетке — идти, кнопки внизу — умения.")]
        [SerializeField] bool heroesByAi;
        [Tooltip("Временно: перед боем из мира отметить, кто идёт в отряд (любой состав из четырёх героев).")]
        [SerializeField] bool pickParty = true;
        [SerializeField] Color moveColor = new(1f, 0.97f, 0.85f, 0.30f);
        [Tooltip("Клетка, путь к которой подставляет под удар вдогонку.")]
        [SerializeField] Color riskyMoveColor = new(1f, 0.72f, 0.30f, 0.38f);
        [Tooltip("Цель выбранного умения.")]
        [SerializeField] Color targetColor = new(1f, 0.45f, 0.15f, 0.55f);

        // The look of the board. Tweak in the Inspector, then |< / >| reopens the battle with it.
        [Header("Вид поля (цвета травы меняются сразу; остальное — после |< или >|)")]
        [Tooltip("Цвет травы под полем (полянка).")]
        [SerializeField] Color fieldGrass = new(0.24f, 0.33f, 0.19f);
        [Tooltip("Насколько клетки отличаются друг от друга (0 = все одинаковые).")]
        [Range(0f, 0.3f)] [SerializeField] float grassVariation = 0.08f;
        [Tooltip("Цвет травы вокруг поля.")]
        [SerializeField] Color fieldGround = new(0.19f, 0.27f, 0.15f);
        [Tooltip("Цвет и прозрачность (A) клеток поля поверх земли.")]
        [SerializeField] Color cellColor = new(1f, 0.97f, 0.86f, 0.07f);
        [Tooltip("Насколько пятнистая земля: выгоревшая трава, проплешины, мох под деревьями (0 — ровная).")]
        [Range(0f, 1.5f)] [SerializeField] float groundDetail = 1f;
        [Tooltip("Рисовать землю (снять — земля одного цвета, бой открывается быстрее).")]
        [SerializeField] bool paintGround = true;
        [Tooltip("Цвет камней (непроходимые клетки).")]
        [SerializeField] Color rockColor = new(0.55f, 0.55f, 0.53f);
        [Tooltip("Мох на камнях.")]
        [SerializeField] Color mossColor = new(0.38f, 0.52f, 0.26f);
        [Tooltip("Приглушить зелень поля и травы вокруг (0 — как задано выше, 1 — совсем серая).")]
        [Range(0f, 1f)] [SerializeField] float fieldMuting = 0.15f;
        [Tooltip("Деревья, кусты и камни — модели Quaternius (снять — нарисованные кодом, как раньше).")]
        [SerializeField] bool useNatureModels = true;
        [Tooltip("Камера плавно переезжает к тому, чей ход, и крутится вокруг него (снять — смотрит на середину поля).")]
        [SerializeField] bool followTurn = true;
        [Tooltip("Настроение места (цвет кадра, солнце, дымка) по биому боя, как в мире.")]
        [SerializeField] bool moods = true;
        [Tooltip("Цвет и прозрачность (A) линий сетки.")]
        [SerializeField] Color gridColor = new(1f, 1f, 0.92f, 0.22f);
        [Tooltip("Цвет и прозрачность (A) клеток, куда летит заклинание.")]
        [SerializeField] Color spellAreaColor = new(1f, 0.38f, 0.12f, 0.5f);
        public enum Place { Auto, Meadow, Village, Forest, Hills, Swamp, Lake, Ruins, Tower, None }
        [Tooltip("Где идёт бой — от этого зависят декорации вокруг поля. Auto: из файла боя или по его названию (волки — лес, тролль — холмы, стража — деревня).")]
        [SerializeField] Place place = Place.Auto;
        [Tooltip("Сколько декораций вокруг поля (0 — ничего).")]
        [Range(0f, 2f)] [SerializeField] float sceneryDensity = 1f;
        [Tooltip("Имена над бойцами (иначе только полоски здоровья и состояния вроде «слухає»).")]
        [SerializeField] bool showNames;
        [Tooltip("Светящееся кольцо под тем, кто ходит (яркость выше 1 даёт свечение).")]
        [ColorUsage(true, true)] [SerializeField] Color activeGlow = new(1.6f, 1.25f, 0.45f, 0.9f);
        [Tooltip("Цвет клеток в момент удара заклинания.")]
        [SerializeField] Color spellLandColor = new(1f, 0.8f, 0.25f, 0.75f);

        static readonly float[] Speeds = { 0.5f, 1f, 2f, 4f };
        const float AnimRate = 1.6f;                  // model animations run this much faster than authored
        int speedIndex = 1;
        float Speed => Speeds[speedIndex];

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        public BattleRecord Record { get; private set; }
        public int CurrentFrame { get; private set; }
        public bool Playing { get; private set; }

        readonly List<UnityEngine.Object> owned = new();   // meshes, materials, textures of this battle
        readonly Dictionary<int, UnitView> views = new();
        readonly List<string> log = new();
        Transform root;
        Transform activeMarker;
        int activeId = -1;
        Material areaMat, landMat;
        Coroutine anim;
        float wait;
        BattleHud hud;

        // ---------- lifecycle ----------

        void Start()
        {
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            hud = new BattleHud(transform, this);
            if (live) controls = new HeroControls(hud.ActionsColumn);
            if (Encounter.Pending?.Map != null)
            {
                // on the world's map: the world's sun, sky and look; this scene's are switched off
                moods = false;
                foreach (var o in gameObject.scene.GetRootGameObjects())
                {
                    foreach (var l in o.GetComponentsInChildren<Light>()) l.enabled = false;
                    foreach (var v in o.GetComponentsInChildren<UnityEngine.Rendering.Volume>()) v.enabled = false;
                }
            }
            ArenaChanged();
            // on the map: over the place of the battle at once, while the party is picked and Python starts
            if (Encounter.Pending?.Map is { } m && mapCamera != null)
                mapCamera.Frame(m.Area, m.At(m.Width / 2f, m.Height / 2f), FitDistance(m.Width, m.Height, m.Cell));
            if (Encounter.Pending != null) live = true;   // a battle from the world: live, the party as it is
            if (live) OpenLive();
            else Open(index);
        }

        void OnDestroy()
        {
            Clear();
            engine?.Dispose();
            icons?.Dispose();
        }

        void Update()
        {
            if (recolor) RepaintField();
            Keys();
            engine?.Pump(LiveFailed);
            var gp = Gamepad.current;
            if (gp != null && gp.buttonNorth.wasPressedThisFrame) hud.ToggleLog();   // triangle: the course of the battle
            if (gp != null && gp.buttonSouth.wasPressedThisFrame && controls != null && controls.Finishing) controls.PadPress();
            if (picking) { PickerPad(); return; }
            bool myTurn = HeroTurn && anim == null && CurrentFrame == Record.Frames - 1 && !engine.Busy;
            if (myTurn)
            {
                if (!controls.Shown) ShowTurn();
                HeroInput();
                return;
            }
            if (controls != null && controls.Shown) EndTurnUi();
            if (!Playing || anim != null || Record == null) return;
            if (CurrentFrame >= Record.Frames - 1)
            {
                if (live && !LiveOver) { AskPython(); return; }   // the enemies' (or the AI heroes') turn comes from Python
                Playing = false;
                hud.Refresh();
                return;
            }
            wait -= Time.deltaTime;
            if (wait <= 0f) anim = StartCoroutine(PlayStep(CurrentFrame + 1));
        }

        void LateUpdate()
        {
            if (Screen.width != screenSize.x || Screen.height != screenSize.y) ArenaChanged();
            if (controls != null && !controls.Shown) IdleCard();
            WatchActive();
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var v in views.Values) v.FaceCamera(cam.transform.rotation);
            if (activeMarker != null && views.TryGetValue(activeId, out var active))   // follows it as it walks
            {
                activeMarker.position = active.Position + Vector3.up * 0.035f;
                activeMarker.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.time * 4f));
                activeMarker.Rotate(0f, 30f * Time.deltaTime, 0f);
            }
        }

        void Keys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.spaceKey.wasPressedThisFrame) TogglePlay();
            if (k.rightArrowKey.wasPressedThisFrame) StepForward();
            if (k.leftArrowKey.wasPressedThisFrame) StepBack();
            if (k.pageDownKey.wasPressedThisFrame || k.rightBracketKey.wasPressedThisFrame) NextBattle(1);
            if (k.pageUpKey.wasPressedThisFrame || k.leftBracketKey.wasPressedThisFrame) NextBattle(-1);
            if (k.cKey.wasPressedThisFrame) ToggleFreeCamera();
            if (k.fKey.wasPressedThisFrame) ToggleFullScreen();
        }

        // ---------- controls (the HUD calls these) ----------

        public int BattleCount => battles.Count;
        public bool Live => live;
        public int BattleIndex => index;
        public string SpeedLabel => $"x{Speed:0.#}";

        public void TogglePlay()
        {
            if (Record == null) return;
            if (!Playing && CurrentFrame >= Record.Frames - 1) Show(0);   // at the end: from the start
            Playing = !Playing;
            wait = 0f;
            hud.Refresh();
        }

        public void StepForward()
        {
            Playing = false;
            if (Record == null) return;
            if (anim != null) { Show(Pending); return; }   // finish the step being played at once
            if (CurrentFrame < Record.Frames - 1) Show(CurrentFrame + 1);
        }

        public void StepBack()
        {
            Playing = false;
            if (Record == null) return;
            Show(Mathf.Max(0, (anim != null ? Pending : CurrentFrame) - 1));
        }

        public void NextBattle(int delta)
        {
            if (Encounter.Pending != null) return;   // a battle from the world is fought to the end
            if (live) { liveSeed += delta; OpenLive(); return; }
            if (battles.Count == 0) return;
            Open(((index + delta) % battles.Count + battles.Count) % battles.Count);
        }

        public bool FreeCameraOn { get; private set; }

        /// The map camera glides over to whoever's turn it is and turns round them.
        void WatchActive()
        {
            if (mapCamera == null) return;
            Transform who = null;
            if (followTurn && Record != null && Record.Frames > 0)
            {
                var s = Record.Frame(Mathf.Clamp(CurrentFrame, 0, Record.Frames - 1));
                if (s.active >= 0 && s.winner < 0 && views.TryGetValue(s.active, out var v)) who = v.Root;
            }
            mapCamera.Watch(who);
        }

        public void ToggleFreeCamera()
        {
            var cam = mapCamera != null ? mapCamera.GetComponent<Camera>() : Camera.main;
            if (cam == null) return;
            FreeCameraOn = FreeCamera.Toggle(cam);
            hud.Refresh();
        }

        public void ToggleFullScreen() => ScreenMode.ToggleFullScreen();

        public void CycleSpeed()
        {
            speedIndex = (speedIndex + 1) % Speeds.Length;
            foreach (var v in views.Values) v.SetSpeed(Speed * AnimRate);
            hud.Refresh();
        }

        int Pending { get; set; }   // the frame the running animation leads to

        // ---------- opening a battle ----------

        public void Open(int i)
        {
            StopAnim();
            Clear();
            index = i;
            Record = null;
            if (battles.Count == 0 || battles[i] == null) { hud.Say(Lang.T("battle.none")); return; }
            try { Record = BattleRecord.Parse(battles[i].text, battles[i].name); }
            catch (BattleFormatException e)
            {
                Debug.LogError(e.Message);
                hud.Say(e.Message);
                return;
            }
            BuildScene();
        }

        // ---------- a live battle: the rules in Python ----------

        PythonEngine engine;
        ActionJson[] legal = Array.Empty<ActionJson>();
        bool LiveOver => Record?.Doc.result != null && Record.Doc.result.winner >= 0 || legal.Length == 0;

        /// A new battle from Python: a fresh process each time, so changes to the rules are picked up.
        public void OpenLive()
        {
            StopAnim();
            Clear();
            Record = null;
            engine?.Dispose();
            engine = null;
            try { engine = new PythonEngine(pythonExe, pythonProject); }
            catch (Exception e) { LiveFailed(e.Message); return; }
            var enc = Encounter.Pending;
            hud.Say(enc != null ? Lang.T("battle.loading") : $"Python: {liveScenario}, seed {liveSeed}…");
            void Started(string json)
            {
                var a = JsonUtility.FromJson<LiveStartJson>(json);
                a.battle.source = enc != null ? Lang.T("battle.fromWorld", enc.Seed) : $"live: {liveScenario} #{liveSeed}";
                try { Record = BattleRecord.Check(a.battle, "live battle"); }
                catch (BattleFormatException e) { LiveFailed(e.Message); return; }
                Record.Map = enc?.Map;
                legal = a.legal ?? Array.Empty<ActionJson>();
                reach = a.reach ?? Array.Empty<ReachJson>();
                BuildScene();
                if (enc != null) View.ScreenFade.In(0.6f);   // from the world: the dark of the way in lifts
            }
            if (enc == null) engine.Start(liveScenario, liveSeed, Started);
            else if (!pickParty) engine.Start(enc.Heroes, enc.Enemies, enc.Biome, enc.Seed, Started, enc.Map);
            else PickParty(enc.Heroes, heroes =>
            {
                Encounter.LastParty = heroes;
                hud.Say(Lang.T("battle.loading"));
                View.ScreenFade.Out(0.25f, null, () => engine.Start(heroes, enc.Enemies, enc.Biome, enc.Seed, Started, enc.Map));
            });
        }

        // ---------- TEMPORARY: the party picked before a battle from the world ----------

        static readonly string[] HeroKinds = { "knight", "rogue", "mage", "monk" };
        bool picking;
        readonly HashSet<string> picked = new();
        Action<string[]> pickedThen;

        /// Mark who goes into this battle (one to four of the heroes), then "До бою". The marks
        /// start as the last battle's (or the world's party). Mouse, or the d-pad and the cross.
        void PickParty(string[] start, Action<string[]> then)
        {
            picked.Clear();
            foreach (var k in Encounter.LastParty ?? start) picked.Add(k);
            pickedThen = then;
            picking = true;
            View.ScreenFade.In(0.4f);
            hud.Say(Lang.T("battle.whoGoes"));
            ShowPicker(0);
        }

        void ShowPicker(int focus)
        {
            var choices = new List<HeroControls.Choice>();
            foreach (var kind in HeroKinds)
            {
                var k = kind;
                bool on = picked.Contains(k);
                int index = choices.Count;
                choices.Add(new HeroControls.Choice
                {
                    Label = (on ? "■  " : "□  ") + HeroName(k), Enabled = true,   // only the cursor lights a row; the mark shows who goes
                    OnClick = () =>
                    {
                        if (!picked.Remove(k)) picked.Add(k);
                        ShowPicker(index);
                    },
                });
            }
            choices.Add(new HeroControls.Choice
            {
                Label = Lang.T("battle.toBattle"), Enabled = picked.Count > 0,
                OnClick = () =>
                {
                    picking = false;
                    controls.Hide();
                    pickedThen(HeroKinds.Where(picked.Contains).ToArray());
                },
            });
            controls.Show(new HeroControls.Card { Name = Lang.T("battle.party"), Stats = Lang.T("battle.pickWho", picked.Count) },
                          Lang.T("battle.pickNote"), choices, padUsed || Gamepad.current != null ? focus : -1);
        }

        TextAsset partyDoc;
        PartyNames names;

        [Serializable] class PartyNames { public PartyHero[] heroes; }
        [Serializable] class PartyHero { public string kind, nameUk, nameEn, nameRu; }

        /// A hero's name from party.json (Python's export), else its key.
        string HeroName(string kind)
        {
#if UNITY_EDITOR
            if (partyDoc == null) partyDoc = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Wayfarer/Party/party.json");
#endif
            if (names == null && partyDoc != null) names = JsonUtility.FromJson<PartyNames>(partyDoc.text);
            var h = names?.heroes == null ? null : Array.Find(names.heroes, x => x.kind == kind);
            var name = h == null ? null : Lang.Pick(h.nameUk, h.nameEn, h.nameRu);
            return !string.IsNullOrEmpty(name) ? name : kind;
        }

        void PickerPad()
        {
            var pad = Gamepad.current;
            if (pad == null) return;
            if (pad.dpad.up.wasPressedThisFrame) controls.PadMove(-1);
            if (pad.dpad.down.wasPressedThisFrame) controls.PadMove(1);
            if (pad.buttonSouth.wasPressedThisFrame) controls.PadPress();
        }

        /// The heroes' turn, for now chosen by Python's planner too; then the enemies' answer.
        void AskPython()
        {
            if (engine == null || engine.Busy) return;
            engine.Auto(Took);
        }

        /// Python's answer to a turn: its steps join the battle and play on.
        void Took(string json)
        {
            var t = JsonUtility.FromJson<LiveTurnJson>(json);
            try { Record.Append(t.steps, t.result); }
            catch (BattleFormatException e) { LiveFailed(e.Message); return; }
            legal = t.legal ?? Array.Empty<ActionJson>();
            reach = t.reach ?? Array.Empty<ReachJson>();
            Playing = true;
            wait = 0f;
            hud.Refresh();
        }

        // ---------- the arena between the HUD's columns ----------

        Vector2Int screenSize;
        Camera backdrop;

        /// The 3D view is drawn only between the HUD's columns; a camera that sees nothing paints
        /// the rest (and the gaps between the panels) dark pine. Called when the screen or the log
        /// column changes; the board is framed to fit again.
        public void ArenaChanged()
        {
            screenSize = new Vector2Int(Screen.width, Screen.height);
            var cam = ArenaCamera;
            if (cam == null || hud == null) return;
            cam.rect = hud.ArenaViewport();
            if (backdrop == null)
            {
                var go = new GameObject("Backdrop Camera");
                go.transform.SetParent(transform, false);
                backdrop = go.AddComponent<Camera>();
                backdrop.cullingMask = 0;
                backdrop.clearFlags = CameraClearFlags.SolidColor;
                backdrop.backgroundColor = new Color(0.05f, 0.08f, 0.06f);
                backdrop.depth = cam.depth - 1;
            }
            if (Record != null && !FreeCameraOn) FrameBoard();
        }

        /// The camera over the whole board (on the world's map: its patch of the map).
        void FrameBoard()
        {
            var r = Record;
            if (mapCamera == null || r == null) return;
            if (r.Map != null) mapCamera.Frame(r.Map.Area, r.Map.At(r.Width / 2f, r.Height / 2f), FitDistance());
            else mapCamera.Frame(new Rect(0, 0, r.Width, r.Height), new Vector3(r.Width / 2f, 0, r.Height / 2f), FitDistance());
        }

        Camera ArenaCamera => mapCamera != null ? mapCamera.GetComponent<Camera>() : Camera.main;

        /// How far the camera stands so the whole board (and the units on it) fits the arena.
        float FitDistance() => Record == null ? 14f : FitDistance(Record.Width, Record.Height, Record.CellSize);

        float FitDistance(int width, int height, float cell)
        {
            var cam = ArenaCamera;
            if (cam == null) return 14f;
            float pitch = cam.transform.eulerAngles.x;
            if (pitch < 15f || pitch > 89f) pitch = 55f;
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Mathf.Max(0.3f, cam.aspect);
            float byWidth = width * cell * 0.56f / tanH;
            float byDepth = (height * cell * Mathf.Sin(pitch * Mathf.Deg2Rad) + 1.6f) * 0.6f / tanV;
            return Mathf.Max(byWidth, byDepth);
        }

        int idleShown = int.MinValue;   // which card the idle column shows (unit id * 1000 + frame)

        /// Between the heroes' turns the left column shows whoever moves (an enemy's numbers too).
        void IdleCard()
        {
            if (Record == null) { if (idleShown != -1) controls.Idle(default, ""); idleShown = -1; return; }
            var s = Record.Frame(CurrentFrame);
            int key = s.active * 1000 + CurrentFrame;
            if (key == idleShown) return;
            idleShown = key;
            if (s.winner >= 0)
            {
                var end = new HeroControls.Card { Name = BattleText.Winner(s.winner) };
                if (Encounter.Pending != null && CurrentFrame == Record.Frames - 1)
                {
                    int winner = s.winner;
                    controls.Finish(end, Lang.T(winner == 0 ? "battle.wonNote" : "battle.lostNote"),
                                    Lang.T(winner == 0 ? "battle.onward" : "battle.retry"), () => View.ScreenFade.Out(0.45f, null, () => Encounter.Finish(winner)));
                }
                else controls.Idle(end, "");
                return;
            }
            controls.Idle(CardOf(s.active, s), s.active >= 0 && Record.Unit(s.active)?.side == 1 ? Lang.T("battle.foeActs") : "");
        }

        /// A unit's card: its portrait, name, health (and shield or spirit), moves and initiative.
        HeroControls.Card CardOf(int id, StateJson s)
        {
            var info = Record.Unit(id);
            var now = Array.Find(s.units, u => u.id == id);
            if (info == null || now == null) return default;
            string Dim(string t) => $"<color=#{UiKit.Hex(UiKit.Stone)}>{t}</color>";
            string Val(object v, Color c) => $"<color=#{UiKit.Hex(c)}><b>{v}</b></color>";
            var lines = new List<string>
            {
                $"{Dim(Lang.T("stat.health"))} {Val($"{Mathf.Max(0, now.hp)}/{info.hp}", UiKit.Grass)}",
            };
            if (info.shield > 0) lines.Add($"{Dim(Lang.T("stat.shield"))} {Val($"{now.shield}/{info.shield}", new Color(0.55f, 0.78f, 1f))}");
            if (info.fear > 0)
            {
                var start = Array.Find(Record.Frame(0).units, u => u.id == id);
                lines.Add($"{Dim(Lang.T("stat.spirit"))} {Val($"{now.spirit:0.#}/{(start != null ? start.spirit : now.spirit):0.#}", new Color(0.85f, 0.75f, 1f))}");
            }
            if (info.levels > 0)
            {
                var stance = BattleText.Stance(now.stance);
                lines.Add($"{Dim(Lang.T("stat.stance"))} {Val(now.stance == "attack" ? Lang.T("stat.stanceLevel", stance, now.level, info.levels) : stance, UiKit.Gold)}");
            }
            else if (info.abilities != null && Array.Exists(info.abilities, a => a == "wait" || a == "slip"))
                lines.Add($"{Dim(Lang.T("stat.trick"))} {Val(Lang.T(now.trick ? "stat.trickYes" : "stat.trickNo"), now.trick ? UiKit.Gold : UiKit.Stone)}");
            if (info.move > 0) lines.Add($"{Dim(Lang.T("stat.move"))} {Val(info.move, UiKit.Cream)}    {Dim(Lang.T("stat.initiative"))} {Val(info.initiative, UiKit.Cream)}");
            return new HeroControls.Card { Name = BattleText.Name(Record, id), Stats = string.Join("\n", lines), Portrait = Portrait(info.kind) };
        }

        IconFactory icons;
        readonly Dictionary<string, Sprite> portraits = new();

        /// A unit kind's face for the turn order; null when the kind has no model.
        internal Sprite PortraitOf(string kind) => string.IsNullOrEmpty(kind) ? null : Portrait(kind);

        /// A unit kind's face, photographed from its own model (an animal whole, a person head and shoulders).
        Sprite Portrait(string kind)
        {
            if (portraits.TryGetValue(kind, out var s)) return s;
            var entry = models != null ? models.For(kind) : null;
            if (entry == null) return portraits[kind] = null;
            var m = Instantiate(entry.model);
            UnitModels.Dress(m.transform, entry, 1);
            UnitModels.KeepProps(m.transform, entry.props);
            m.transform.rotation = Quaternion.Euler(0f, entry.yaw, 0f);
            if (entry.controller != null)
            {
                if (!m.TryGetComponent(out Animator a)) a = m.AddComponent<Animator>();
                a.runtimeAnimatorController = entry.controller;
                a.Rebind();   // a Humanoid takes its pose only once bound
                a.Update(0f);
            }
            icons ??= new IconFactory();
            bool beast = entry.fitLength > 0f;
            bool grownUp = entry.attachments.Length > 0;   // Quaternius people: a small head on a tall body
            return portraits[kind] = beast
                ? icons.Snap(m, new Vector3(0.55f, -0.3f, -1f), 0.95f)
                : grownUp ? icons.Snap(m, new Vector3(0.25f, -0.2f, -1f), 0.95f, 0.36f, 0.28f)
                : icons.Snap(m, new Vector3(0.25f, -0.2f, -1f), 0.95f, 0.22f, 0.55f);
        }

        // ---------- a hero's turn: you choose ----------

        HeroControls controls;
        ReachJson[] reach = Array.Empty<ReachJson>();
        string aiming;                                   // the ability whose targets are marked; null: walking
        readonly List<GameObject> marks = new();
        readonly Dictionary<Vector2Int, ReachJson> walks = new();
        readonly Dictionary<Vector2Int, ActionJson> aims = new();
        GameObject hoverMark;
        Material moveMat, riskyMat, targetMat, hoverMat;

        bool HeroTurn
        {
            get
            {
                if (!live || heroesByAi || Record == null || engine == null || LiveOver) return false;
                var u = Record.Unit(Record.Frame(Record.Frames - 1).active);
                return u != null && u.side == 0;
            }
        }

        void ShowTurn()
        {
            var s = Record.Frame(Record.Frames - 1);
            var me = Record.Unit(s.active);
            var choices = new List<HeroControls.Choice>();
            foreach (var name in me.abilities)
            {
                var n = name;
                bool can = legal.Any(a => a.kind == "use" && a.ability == n && a.ally < 0);
                var info = Record.Ability(n);
                choices.Add(new HeroControls.Choice { Label = Capital(BattleText.AbilityName(Record, n)), Enabled = can, Lit = aiming == n, OnClick = () => Aim(n) });
            }
            var dash = Array.Find(legal, a => a.kind == "dash");
            if (dash != null) choices.Add(new HeroControls.Choice { Label = Lang.T("battle.dash"), Enabled = true, OnClick = () => Act(dash) });
            var end = Array.Find(legal, a => a.kind == "end");
            if (end != null) choices.Add(new HeroControls.Choice { Label = Lang.T("battle.endTurn"), Enabled = true, OnClick = () => Act(end) });
            string hintText = aiming == null
                ? Lang.T(reach.Length > 0 ? "battle.hintMove" : "battle.hintNoSteps")
                : Lang.T("battle.hintAim", Capital(BattleText.AbilityName(Record, aiming)));
            controls.Show(CardOf(me.id, s), hintText, choices);
            MarkCells(s);
        }

        void Aim(string ability)
        {
            var options = legal.Where(a => a.kind == "use" && a.ability == ability && a.ally < 0).ToArray();
            int me = Record.Frame(Record.Frames - 1).active;
            if (options.Length == 1 && options[0].x < 0 && options[0].target == me) { Act(options[0]); return; }   // on oneself: at once
            aiming = aiming == ability ? null : ability;
            ShowTurn();
            if (aiming != null && padUsed)   // the gamepad: the cursor on the first target, the cross confirms
            {
                controls.DropFocus();
                var first = aims.Keys.OrderBy(c => (c - HeroCell()).sqrMagnitude).FirstOrDefault();
                if (aims.Count > 0) { cursor = first; cursorOn = true; }
            }
        }

        /// A target chosen: for a spell that can be tied to an ally's turn (Kael's wave), first
        /// ask when it should fall; else at once.
        void Confirm(ActionJson a)
        {
            var tied = legal.Where(x => x.kind == "use" && x.ability == a.ability && x.ally >= 0 &&
                                        x.x == a.x && x.y == a.y && x.target == a.target).ToArray();
            if (tied.Length == 0) { Act(a); return; }
            var s = Record.Frame(Record.Frames - 1);
            var choices = new List<HeroControls.Choice>
            {
                new() { Label = Lang.T("battle.whenReady"), Enabled = true, OnClick = () => Act(a) },
            };
            foreach (var t in tied)
            {
                var x = t;
                choices.Add(new HeroControls.Choice { Label = Lang.T("battle.afterTurn", BattleText.Name(Record, t.ally)), Enabled = true, OnClick = () => Act(x) });
            }
            choices.Add(new HeroControls.Choice { Label = Lang.T("battle.back"), Enabled = true, OnClick = () => { aiming = null; ShowTurn(); } });
            ClearMarks();
            marks.Add(CellQuad(a.x >= 0 ? new Vector2Int(a.x, a.y) : cursor, targetMat, 0.05f, 0.88f));
            controls.Show(CardOf(s.active, s), Lang.T("battle.whenFall", Capital(BattleText.AbilityName(Record, a.ability))), choices, padUsed ? 0 : -1);
            choosingWhen = true;
        }

        /// The circle with nothing begun: "end the turn?", yes on the cross, the circle again backs out.
        void AskEndTurn()
        {
            var end = Array.Find(legal, a => a.kind == "end");
            if (end == null) return;
            var s = Record.Frame(Record.Frames - 1);
            ClearMarks();
            cursorOn = false;
            controls.Show(CardOf(s.active, s), Lang.T("battle.endTurnAsk"), new List<HeroControls.Choice>
            {
                new() { Label = Lang.T("battle.notYet"), Enabled = true, OnClick = () => { choosingWhen = false; ShowTurn(); } },
                new() { Label = Lang.T("battle.yesEnd"), Enabled = true, OnClick = () => Act(end) },   // at the bottom, where the end of the turn is
            }, 1);
            choosingWhen = true;
        }

        bool choosingWhen;    // the left column asks something (when the spell falls, end the turn?); the board waits
        bool padUsed;         // the gamepad was the last thing touched
        bool cursorOn;        // the gamepad's cursor is on the board
        Vector2Int cursor;
        float stickWait;

        Vector2Int HeroCell()
        {
            var s = Record.Frame(Record.Frames - 1);
            var me = Array.Find(s.units, u => u.id == s.active);
            return me != null ? new Vector2Int(me.x, me.y) : Vector2Int.zero;
        }

        /// The gamepad on a hero's turn: up / down through the buttons, left / right through the
        /// targets, the left stick moves a cursor over the board, the cross confirms, the circle
        /// goes back. Returns the cell the cursor offers (null: none) and whether the cross was pressed.
        (Vector2Int? cell, bool press) PadInput()
        {
            var pad = Gamepad.current;
            if (pad == null) return (null, false);
            bool any = pad.dpad.ReadValue() != Vector2.zero || pad.leftStick.ReadValue().sqrMagnitude > 0.25f ||
                       pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame;
            if (any) padUsed = true;
            if (!padUsed) return (null, false);

            // the circle: back out of what was begun; with nothing begun, end the turn (asked first)
            if (pad.buttonEast.wasPressedThisFrame)
            {
                if (choosingWhen || aiming != null) { choosingWhen = false; aiming = null; ShowTurn(); }
                else AskEndTurn();
                return (null, false);
            }
            if (pad.dpad.up.wasPressedThisFrame) { controls.PadMove(-1); cursorOn = false; }
            if (pad.dpad.down.wasPressedThisFrame) { controls.PadMove(1); cursorOn = false; }
            if (pad.buttonSouth.wasPressedThisFrame && controls.PadFocus) { controls.PadPress(); return (null, false); }
            if (choosingWhen) return (null, false);

            // left / right: the next target of the chosen ability
            int lr = pad.dpad.right.wasPressedThisFrame ? 1 : pad.dpad.left.wasPressedThisFrame ? -1 : 0;
            if (lr != 0 && aiming != null && aims.Count > 0)
            {
                var list = aims.Keys.OrderBy(c => c.x).ThenBy(c => c.y).ToList();
                int i = cursorOn ? list.IndexOf(cursor) : -1;
                cursor = list[((i < 0 ? 0 : i + lr) % list.Count + list.Count) % list.Count];
                cursorOn = true;
                controls.DropFocus();
            }

            // the stick: a step of the cursor in the direction it is pushed, as the camera looks
            var s = pad.leftStick.ReadValue();
            stickWait -= Time.deltaTime;
            if (s.magnitude < 0.5f) stickWait = 0f;
            else if (stickWait <= 0f)
            {
                if (!cursorOn) { cursor = HeroCell(); cursorOn = true; }
                controls.DropFocus();
                var cam = ArenaCamera;
                var dir = Quaternion.Euler(0f, cam != null ? cam.transform.eulerAngles.y : 0f, 0f) * new Vector3(s.x, 0f, s.y);
                dir.Normalize();
                int dx = Mathf.Abs(dir.x) > 0.38f ? (int)Mathf.Sign(dir.x) : 0;
                int dy = Mathf.Abs(dir.z) > 0.38f ? -(int)Mathf.Sign(dir.z) : 0;   // board rows run south
                cursor = new Vector2Int(Mathf.Clamp(cursor.x + dx, 0, Record.Width - 1), Mathf.Clamp(cursor.y + dy, 0, Record.Height - 1));
                stickWait = 0.17f;
            }
            if (!cursorOn) return (null, false);
            bool ok = aiming == null ? walks.ContainsKey(cursor) : aims.ContainsKey(cursor);
            return (cursor, pad.buttonSouth.wasPressedThisFrame && ok);
        }

        void Act(ActionJson a)
        {
            EndTurnUi();
            engine.Act(a, Took);
        }

        void Walk(ReachJson r)
        {
            EndTurnUi();
            engine.Walk(r.path, Took);
        }

        void EndTurnUi()
        {
            choosingWhen = false;
            cursorOn = false;
            controls?.Hide();
            idleShown = int.MinValue;   // the column shows whoever moves next
            aiming = null;
            ClearMarks();
        }

        void ClearMarks()
        {
            foreach (var m in marks) if (m != null) Destroy(m);
            marks.Clear();
            walks.Clear();
            aims.Clear();
            if (hoverMark != null) hoverMark.SetActive(false);
        }

        void MarkCells(StateJson s)
        {
            ClearMarks();
            if (moveMat == null)
            {
                moveMat = Own(MakeTransparent(moveColor));
                riskyMat = Own(MakeTransparent(riskyMoveColor));
                targetMat = Own(MakeTransparent(targetColor));
                hoverMat = Own(MakeTransparent(new Color(1f, 0.85f, 0.35f, 0.6f)));
            }
            if (aiming == null)
                foreach (var r in reach)
                {
                    var c = new Vector2Int(r.x, r.y);
                    walks[c] = r;
                    marks.Add(CellQuad(c, r.risky ? riskyMat : moveMat, 0.05f, 0.88f));
                }
            else
                foreach (var a in legal.Where(a => a.kind == "use" && a.ability == aiming && a.ally < 0))
                {
                    Vector2Int c;
                    if (a.x >= 0) c = new Vector2Int(a.x, a.y);
                    else
                    {
                        var t = Array.Find(s.units, u => u.id == a.target);
                        if (t == null || !t.alive) continue;
                        c = new Vector2Int(t.x, t.y);
                    }
                    if (aims.ContainsKey(c)) continue;
                    aims[c] = a;
                    marks.Add(CellQuad(c, targetMat, 0.05f, 0.88f));
                }
        }

        GameObject CellQuad(Vector2Int c, Material m, float lift, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Mark";
            q.transform.SetParent(root, true);
            q.transform.SetPositionAndRotation(Record.CellCenter(c.x, c.y, lift), Lying(c));
            q.transform.localScale = Vector3.one * size * Record.CellSize;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q;
        }

        /// A flat mark's turn on a cell: face up, tilted with the ground on the world's map.
        Quaternion Lying(Vector2Int c)
        {
            var flat = Quaternion.Euler(90f, 0f, 0f);
            var m = Record.Map;
            if (m == null) return flat;
            Vector3 w = m.At(c.x, c.y + 0.5f), e = m.At(c.x + 1, c.y + 0.5f), n = m.At(c.x + 0.5f, c.y), s = m.At(c.x + 0.5f, c.y + 1);
            var up = Vector3.Cross(n - s, e - w).normalized;
            if (up.y < 0f) up = -up;
            return Quaternion.FromToRotation(Vector3.up, up) * flat;
        }

        /// The cell under a ray from the camera (the ground's height under the board taken into
        /// account on the world's map); null off the board's ground plane.
        Vector2Int? CellUnder(Ray ray)
        {
            var r = Record;
            if (r.Map == null)
            {
                if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float d0)) return null;
                var p0 = ray.GetPoint(d0);
                return new Vector2Int(Mathf.FloorToInt(p0.x), r.Height - 1 - Mathf.FloorToInt(p0.z));
            }
            // the ground's height where the ray meets it, found by a few steps
            float h = r.Map.At(r.Width / 2f, r.Height / 2f).y;
            Vector2 at = default;
            for (int i = 0; i < 4; i++)
            {
                if (!new Plane(Vector3.up, new Vector3(0f, h, 0f)).Raycast(ray, out float d)) return null;
                var p = ray.GetPoint(d);
                at = r.Map.CellsOf(p);
                h = r.Map.Ground != null ? r.Map.Ground(p) : h;
            }
            return new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
        }

        /// The mouse over the board: the cell under it lights up if it can be chosen; a click
        /// walks there or uses the ability on it; Esc or the right button stops aiming.
        void HeroInput()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if ((aiming != null || choosingWhen) && (kb != null && kb.escapeKey.wasPressedThisFrame || mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                aiming = null;
                choosingWhen = false;
                ShowTurn();
                return;
            }
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.wasPressedThisFrame))
            {
                if (padUsed) { padUsed = false; cursorOn = false; controls.DropFocus(); }
            }
            var (padCell, padPress) = PadInput();
            if (choosingWhen) { if (hoverMark != null) hoverMark.SetActive(false); return; }
            Vector2Int? cell = null;
            bool press = false;
            bool valid = false;
            if (padUsed)
            {
                cell = padCell;
                press = padPress;
                valid = cell != null && (aiming == null ? walks.ContainsKey(cell.Value) : aims.ContainsKey(cell.Value));
            }
            else if (mouse != null && Camera.main != null)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                var ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                if (!overUi && CellUnder(ray) is Vector2Int c)
                    if (aiming == null ? walks.ContainsKey(c) : aims.ContainsKey(c)) { cell = c; valid = true; }
                press = mouse.leftButton.wasPressedThisFrame;
            }
            if (hoverMark == null || !hoverMark.activeSelf && cell != null && hoverMark.transform.parent != root)
            {
                if (hoverMark != null) Destroy(hoverMark);
                hoverMark = CellQuad(Vector2Int.zero, hoverMat, 0.06f, 0.96f);
            }
            hoverMark.SetActive(cell != null);
            if (cell == null) return;
            hoverMark.transform.SetPositionAndRotation(Record.CellCenter(cell.Value.x, cell.Value.y, 0.06f), Lying(cell.Value));
            // the gamepad's cursor may stand where nothing can be done: dimmer then
            hoverMark.transform.localScale = Vector3.one * (valid ? 0.96f : 0.6f) * Record.CellSize;
            if (!press || !valid) return;
            if (aiming == null) Walk(walks[cell.Value]);
            else Confirm(aims[cell.Value]);
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        void LiveFailed(string message)
        {
            View.ScreenFade.In(0.3f);   // the message must be seen
            Debug.LogError("[python] " + message);
            hud.Say("Python: " + message);
            Playing = false;
        }

        // ---------- building the scene ----------

        void BuildScene()
        {
            root = new GameObject("Battle").transform;
            root.SetParent(transform, false);
            biome = place == Place.Auto ? BattleBackdrop.BiomeOf(Record.Doc) : place.ToString().ToLowerInvariant();
            if (moods)
            {
                if (!TryGetComponent<View.MoodLook>(out var mood)) mood = gameObject.AddComponent<View.MoodLook>();
                mood.EnterBiome(biome, instant: true);
            }
            relief = BattleRelief.Flat;   // until the scenery shapes it
            if (Record.Map != null)
            {
                // on the world's map: its ground, trees and houses are the scenery; only the grid
                // goes down on it, and everything stands where the map says (world coordinates)
                root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                BuildMapBoard();
            }
            else
            {
                BuildBoard();
                if (place != Place.None) BuildScenery();
                PaintGround();   // once the trees stand: moss under them
            }
            BuildUnits();
            FrameBoard();
            Show(0);
            Playing = autoplay;
            wait = 0.6f;
            hud.Refresh();
        }

        void Clear()
        {
            foreach (var v in views.Values) v.Dispose();
            views.Clear();
            if (root != null) Destroy(root.gameObject);
            foreach (var o in owned) if (o != null) Destroy(o);
            owned.Clear();
            log.Clear();
        }

        Transform field;
        bool recolor;

        // a colour of the field changed in the Inspector during play: repaint it at once
        void OnValidate() { if (Application.isPlaying) recolor = true; }

        Rect groundArea;
        Material groundMat;
        MeshFilter groundFilter;
        BattleRelief relief = BattleRelief.Flat;

        /// The ground's mesh over the whole land (the hills of `relief`; flat at first).
        void ShapeGround()
        {
            if (groundFilter == null || Record == null) return;
            var r = Record;
            var all = new Rect(r.Width / 2f - (r.Width + 80f) / 2f, r.Height / 2f - (r.Height + 80f) / 2f, r.Width + 80f, r.Height + 80f);
            groundFilter.sharedMesh = Own(relief.Mesh(all, groundArea, 0.5f, -0.02f));
            // a hill casts its shadow down the slope; the flat ground needs none
            groundFilter.GetComponent<MeshRenderer>().shadowCastingMode = relief == BattleRelief.Flat
                ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
        }
        readonly List<Vector3> shade = new();   // trees: moss under them

        /// The ground's picture: grass in patches, dry spots, bald earth, moss under the trees.
        void PaintGround(int res = 1024)
        {
            if (groundMat == null || Record == null) return;
            var r = Record;
            var plain = BattleBackdrop.Ground(biome, Mute(fieldGround));
            groundMat.SetColor(BaseColorId, paintGround ? Color.white : plain);
            groundMat.SetTexture(BaseMapId, null);
            if (!paintGround) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var recipe = GroundPainter.For(biome, BattleBackdrop.Ground(biome, Mute(fieldGround)), Mute(fieldGrass), groundDetail);
            var tex = Own(GroundPainter.Paint(recipe, groundArea, new Rect(0f, 0f, r.Width, r.Height), shade, r.Doc.seed + index, res));
            groundMat.SetTexture(BaseMapId, tex);
            Debug.Log($"[Wayfarer] ground painted in {clock.ElapsedMilliseconds} ms");
        }

        void RepaintField()
        {
            recolor = false;
            if (root == null || Record == null || Record.Map != null) return;
            if (field != null) Destroy(field.gameObject);
            BuildField();
            PaintGround(512);   // quicker while a colour is being dragged
        }

        /// The cells' grass and the grass around the board (repainted when their colours change).
        void BuildField()
        {
            var r = Record;
            field = new GameObject("Field").transform;
            field.SetParent(root, false);
            var w = new WorldData { Width = r.Width, Height = r.Height };   // the mesher needs only the size
            // the cells are a see-through veil over the painted ground (a blocked one: trodden earth,
            // or a stony tile under a drawn boulder); quantized: the atlas holds 4096 colours
            bool stony = Nature == null || !Nature.Has(View.PropKind.Boulder);
            float Top(int x, int y) => stony && r.IsBlocked(x, y) ? 0.03f : 0f;
            Color32 Col(int x, int y)
            {
                float n = Mathf.Round(Hash(x, y, 0) * 8f) / 8f * 2f - 1f;
                if (r.IsBlocked(x, y))
                    return stony ? Tint(rockColor * 0.82f, n * 0.08f)
                                 : new Color(0.3f, 0.26f, 0.2f, 0.45f + n * 0.05f);
                var c = cellColor;
                c.a = Mathf.Clamp01(c.a * (1f + n * grassVariation * 4f));
                return c;
            }
            var atlas = new ColorAtlas();
            var mat = Own(MakeTransparent(Color.white));
            foreach (var (mesh, _) in TerrainMesher.Build(w, 32, Top, Col, atlas))
            {
                Own(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(field, false);
                go.transform.localPosition = Vector3.up * 0.002f;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));

            // the ground: under the board and all round it, painted (PaintGround) once the trees stand
            // painted near the board (where the eye is), plain grass beyond to the horizon
            const float near = 16f;
            groundArea = new Rect(-near, -near, r.Width + 2f * near, r.Height + 2f * near);
            var ground = new GameObject("Ground");
            ground.transform.SetParent(field, false);
            groundFilter = ground.AddComponent<MeshFilter>();
            var groundRenderer = ground.AddComponent<MeshRenderer>();
            groundMat = Own(MakeMaterial(Color.white));
            groundRenderer.sharedMaterial = groundMat;
            ShapeGround();
        }

        void BuildBoard()
        {
            var r = Record;
            BuildField();
            BuildBoulders();

            var grid = new GameObject("Grid");
            grid.transform.SetParent(root, false);
            grid.AddComponent<MeshFilter>().sharedMesh = Own(GridMesh(r));
            var gridRenderer = grid.AddComponent<MeshRenderer>();
            gridRenderer.sharedMaterial = Own(MakeTransparent(gridColor));
            gridRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            areaMat = Own(MakeTransparent(spellAreaColor));
            landMat = Own(MakeTransparent(spellLandColor));
            // a glowing ring under the unit whose turn it is (bright enough to bloom), pulsing in LateUpdate
            var ring = new GameObject("Active");
            ring.transform.SetParent(root, false);
            ring.AddComponent<MeshFilter>().sharedMesh = Own(BattleFx.Ring(0.36f, 0.47f));
            var ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = Own(MakeTransparent(activeGlow));
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            activeMarker = ring.transform;
        }

        string biome = "meadow";

        /// The board on the world's map: the grid lies on the ground (its lines follow the slopes),
        /// with the marks and the ring of whose turn it is; nothing else is built.
        void BuildMapBoard()
        {
            var r = Record;
            var grid = new GameObject("Grid");
            grid.transform.SetParent(root, false);
            grid.AddComponent<MeshFilter>().sharedMesh = Own(DrapedGrid(r));
            var gridRenderer = grid.AddComponent<MeshRenderer>();
            gridRenderer.sharedMaterial = Own(MakeTransparent(gridColor));
            gridRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            areaMat = Own(MakeTransparent(spellAreaColor));
            landMat = Own(MakeTransparent(spellLandColor));
            var ring = new GameObject("Active");
            ring.transform.SetParent(root, false);
            ring.AddComponent<MeshFilter>().sharedMesh = Own(BattleFx.Ring(0.36f, 0.47f));
            var ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = Own(MakeTransparent(activeGlow));
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            activeMarker = ring.transform;
        }

        /// The grid's lines on the world's ground: an outline round every free cell (a blocked one,
        /// under a tree or a fence, has none), each side in short pieces a little over the ground.
        static Mesh DrapedGrid(BattleRecord r, float inset = 0.03f, float lineWidth = 0.07f, float lift = 0.05f)
        {
            var m = r.Map;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float half = lineWidth / m.Cell / 2f;   // in cells
            void Strip(Vector2 a, Vector2 b)
            {
                var along = (b - a).normalized;
                var side = new Vector2(-along.y, along.x) * half;
                const int pieces = 4;
                for (int k = 0; k < pieces; k++)
                {
                    var p0 = Vector2.Lerp(a, b, k / (float)pieces);
                    var p1 = Vector2.Lerp(a, b, (k + 1) / (float)pieces);
                    int i = verts.Count;
                    foreach (var q in new[] { p0 - side, p0 + side, p1 + side, p1 - side })
                        verts.Add(m.At(q.x, q.y) + Vector3.up * lift);
                    // seen from above, either way round
                    tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            }
            for (int y = 0; y < r.Height; y++)
            for (int x = 0; x < r.Width; x++)
            {
                if (r.IsBlocked(x, y)) continue;
                float x0 = x + inset, x1 = x + 1 - inset, y0 = y + inset, y1 = y + 1 - inset;
                Strip(new Vector2(x0, y0), new Vector2(x1, y0));
                Strip(new Vector2(x1, y0), new Vector2(x1, y1));
                Strip(new Vector2(x1, y1), new Vector2(x0, y1));
                Strip(new Vector2(x0, y1), new Vector2(x0, y0));
            }
            var mesh = new Mesh { name = "Grid on the map", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            Array.Fill(normals, Vector3.up);
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// Houses, trees, rocks... around the board by the battle's biome (BattleBackdrop).
        void BuildScenery()
        {
            var r = Record;
            var props = new List<PropMesher.Placement>();
            var buildings = new List<PropMesher.Building>();
            BattleBackdrop.Build(biome, r.Width, r.Height, r.Doc.seed + index, sceneryDensity, props, buildings, out var pond);
            // thinned per kind (seeded: the same battle keeps the same ones)
            props.RemoveAll(p =>
            {
                float share = p.Kind switch
                {
                    View.PropKind.Tree or View.PropKind.Oak or View.PropKind.Pine or View.PropKind.DeadTree => treeShare,
                    View.PropKind.Rock or View.PropKind.Rubble => rockShare,
                    View.PropKind.Bush => bushShare,
                    _ => 1f,
                };
                return share < 1f && Hash(Mathf.RoundToInt(p.Position.x * 10f), Mathf.RoundToInt(p.Position.z * 10f), 5) >= share;
            });
            relief = BattleRelief.For(biome, hills, r.Width, r.Height, r.Doc.seed + index, pond, buildings);
            for (int i = 0; i < props.Count; i++)   // everything stands on the slope where it is
            {
                var p = props[i];
                props[i] = new PropMesher.Placement(p.Kind, p.Position + Vector3.up * relief.At(p.Position.x, p.Position.z), p.Seed, p.Links);
            }
            ShapeGround();
            shade.Clear();
            foreach (var p in props)
                if (p.Kind is View.PropKind.Tree or View.PropKind.Oak or View.PropKind.Pine) shade.Add(p.Position);
            var kit = Nature;
            if (kit != null)   // trees, bushes, rocks as models; the rest (fences, walls, houses) stays drawn by code
            {
                var holder = new GameObject("Nature").transform;
                holder.SetParent(root, false);
                props.RemoveAll(p => kit.Has(p.Kind) && kit.Place(p.Kind, p.Position, p.Seed, holder) != null);
            }
            var atlas = new ColorAtlas();
            if (props.Count > 0 || buildings.Count > 0)
            {
                var mesh = Own(PropMesher.Build(props, buildings, BattleBackdrop.Palette(rockColor, mossColor), atlas));
                mesh.name = "Scenery";
                var mat = Own(MakeMaterial(Color.white));
                mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
                var go = new GameObject("Scenery");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            if (kit != null) ScatterGround(kit, pond);
            if (pond.HasValue)
            {
                var water = Primitive(PrimitiveType.Cylinder, "Pond", root, pond.Value + Vector3.up * 0.005f, new Vector3(10f, 0.005f, 8f),
                                      Own(MakeTransparent(new Color(0.22f, 0.52f, 0.72f, 0.75f))));
                water.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        [Tooltip("Доля деревьев вокруг поля (1 — все, 0 — ни одного). Общая густота — Scenery Density.")]
        [Range(0f, 1f)] [SerializeField] float treeShare = 1f;
        [Tooltip("Доля камней вокруг поля (1 — все, 0 — ни одного).")]
        [Range(0f, 1f)] [SerializeField] float rockShare = 1f;
        [Tooltip("Доля кустов и папоротников вокруг поля (1 — все, 0 — ни одного).")]
        [Range(0f, 1f)] [SerializeField] float bushShare = 1f;
        [Tooltip("Высота холмов вокруг поля (0 — ровно, 1 — обычно, 2 — вдвое выше). Само поле всегда ровное.")]
        [Range(0f, 2.5f)] [SerializeField] float hills = 1f;
        [Tooltip("Сколько травы, цветов и грибов вокруг поля (0 — нет).")]
        [Range(0f, 3f)] [SerializeField] float groundCover = 1f;

        /// Tufts of grass, clover and flowers (mushrooms in a forest) on the ground round the board.
        void ScatterGround(View.NatureKit kit, Vector3? pond)
        {
            if (groundCover <= 0f) return;
            var r = Record;
            var rng = new System.Random(r.Doc.seed * 31 + index + 7);
            float R() => (float)rng.NextDouble();
            // per biome: how thick, and the shares of flowers and mushrooms (the rest is grass)
            var (thick, flowers, mushrooms) = biome switch
            {
                "meadow" or "village" => (1.4f, 0.3f, 0f),
                "lake" => (1.4f, 0.2f, 0f),
                "forest" => (0.9f, 0.08f, 0.12f),
                "swamp" => (1.2f, 0.03f, 0.1f),
                "hills" => (0.8f, 0.1f, 0f),
                _ => (0.4f, 0.03f, 0f),   // ruins, the tower: a few weeds between the stones
            };
            var holder = new GameObject("Ground cover").transform;
            holder.SetParent(root, false);
            const int ring = 12;
            int n = Mathf.RoundToInt((r.Width + 2 * ring) * (r.Height + 2 * ring) * thick * groundCover);
            for (int i = 0; i < n; i++)
            {
                var at = new Vector3(-ring + R() * (r.Width + 2 * ring), 0f, -ring + R() * (r.Height + 2 * ring));
                // the board stays clear (its cells must read), and so does a little margin round it
                if (at.x > -0.6f && at.x < r.Width + 0.6f && at.z > -0.6f && at.z < r.Height + 0.6f) continue;
                if (pond.HasValue && Vector3.Distance(at, pond.Value) < 5.5f) continue;
                float pick = R();
                var kind = pick < mushrooms ? View.PropKind.Mushrooms : pick < mushrooms + flowers ? View.PropKind.Flowers : View.PropKind.Grass;
                at.y = relief.At(at.x, at.z);
                kit.Place(kind, at, rng.Next(), holder);
            }
        }

        View.NatureKit Nature => useNatureModels && models != null ? models.nature : null;

        /// A boulder on every blocked cell, bigger where blocked cells crowd together, mossy now and then.
        void BuildBoulders()
        {
            var r = Record;
            var kit = Nature;
            if (kit != null && kit.Has(View.PropKind.Boulder))
            {
                var holder = new GameObject("Boulders").transform;
                holder.SetParent(root, false);
                for (int y = 0; y < r.Height; y++)
                for (int x = 0; x < r.Width; x++)
                {
                    if (!r.IsBlocked(x, y)) continue;
                    int crowd = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if ((dx != 0 || dy != 0) && r.IsBlocked(x + dx, y + dy)) crowd++;
                    // fills its cell (an obstacle must read as one), taller inside a rock mass
                    kit.Place(View.PropKind.Boulder, r.CellCenter(x, y), x * 7919 + y * 104729 + 13, holder,
                              Mathf.Lerp(0.85f, 1.5f, crowd / 8f), 0.95f);
                }
                return;
            }
            var props = new List<PropMesher.Placement>();
            for (int y = 0; y < r.Height; y++)
            for (int x = 0; x < r.Width; x++)
            {
                if (!r.IsBlocked(x, y)) continue;
                int crowd = 0;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && r.IsBlocked(x + dx, y + dy)) crowd++;
                // even a lone blocker must read as an obstacle, so never the smallest stones
                props.Add(new(PropKind.Rock, r.CellCenter(x, y), x * 7919 + y * 104729 + 13, Mathf.Clamp(crowd + 3, 4, 8)));
            }
            if (props.Count == 0) return;
            var palette = new PropPalette { Rock = rockColor, Moss = mossColor, Variation = 0.12f };
            var atlas = new ColorAtlas();
            var mesh = Own(PropMesher.Build(props, new List<PropMesher.Building>(), palette, atlas));
            mesh.name = "Boulders";
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
            var go = new GameObject("Boulders");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        void BuildUnits()
        {
            var sideMats = new[] { Own(MakeMaterial(new Color(0.2f, 0.45f, 0.95f))), Own(MakeMaterial(new Color(0.9f, 0.2f, 0.15f))) };
            var shieldMat = Own(MakeMaterial(new Color(0.35f, 0.6f, 1f)));
            var bladeMat = Own(MakeMaterial(new Color(1f, 0.55f, 0.1f)));
            UnitView.ShowNames = showNames;
            foreach (var info in Record.Units)
            {
                var look = UnitLook.Of(info.kind);
                var body = Own(MakeMaterial(look.Color));
                var view = new UnitView(info, look, models != null ? models.For(info.kind) : null, root, body,
                                        sideMats[Mathf.Clamp(info.side, 0, 1)], shieldMat, bladeMat, areaMat);
                view.SetSpeed(Speed * AnimRate);
                views[info.id] = view;
            }
        }

        // ---------- showing a frame ----------

        /// walking: a unit that walks on in the next step and keeps its walk animation.
        void Show(int frame, int walking = -1)
        {
            StopAnim();
            CurrentFrame = frame;
            var s = Record.Frame(frame);
            foreach (var u in s.units) views[u.id].Snap(u, Record, settle: u.id != walking);
            PlaceActive(s);
            RebuildLog(frame);
            hud.Refresh();
        }

        void PlaceActive(StateJson s)
        {
            var a = s.active >= 0 && s.winner < 0 ? Array.Find(s.units, u => u.id == s.active) : null;
            activeId = a != null && a.alive ? a.id : -1;
            activeMarker.gameObject.SetActive(activeId >= 0);
        }

        void RebuildLog(int frame)
        {
            log.Clear();
            for (int f = 1; f <= frame; f++) AddLines(Record.StepInto(f));
            hud.SetLog(log);
        }

        void AddLines(StepJson step)
        {
            foreach (var e in step.events)
            {
                var line = BattleText.Line(Record, e, step);
                if (line != null) log.Add(line);
            }
            if (log.Count > 200) log.RemoveRange(0, log.Count - 200);
        }

        void StopAnim()
        {
            if (anim != null) StopCoroutine(anim);
            anim = null;
            foreach (var v in views.Values) v.StopEffects();
        }

        // ---------- animating one step ----------

        /// A step that is only walking: every event a "moved" (or a "dashed") of its actor; its cells
        /// (null: not such a step).
        List<Vector2Int> WalkOf(int frame, int actor)
        {
            if (frame < 1 || frame >= Record.Frames) return null;
            var step = Record.StepInto(frame);
            if (step.actor != actor || step.events == null || step.events.Length == 0) return null;
            var cells = new List<Vector2Int>();
            foreach (var e in step.events)
            {
                if (e.unit != actor) return null;
                if (e.type == "moved") cells.Add(new Vector2Int(e.x, e.y));
                else if (e.type != "dashed") return null;   // a dash only lets it run on further
            }
            return cells;
        }

        /// One walk of several cells (a path the player picked, an enemy's approach: one step per cell)
        /// played as a single run: no stop on each cell, corners cut where the way is clear, turning
        /// smoothly. The steps are only shown together; what the rules did is the same.
        IEnumerator PlayWalk(int frame, int last, List<Vector2Int> cells)
        {
            Pending = last;
            var before = Record.Frame(frame - 1);
            PlaceActive(before);
            var actor = Record.StepInto(frame).actor;
            views.TryGetValue(actor, out var u);
            var me = Array.Find(before.units, x => x.id == actor);
            if (u != null && me != null)
            {
                var taken = new HashSet<Vector2Int>();
                foreach (var o in before.units)
                    if (o.alive && o.id != actor) taken.Add(new Vector2Int(o.x, o.y));
                var route = new List<Vector2Int> { new(me.x, me.y) };
                route.AddRange(cells);
                var points = new List<Vector2>();
                foreach (var c in Straighten(route, taken)) points.Add(c);
                BattleFx.Dust(root, u.Position + Vector3.up * 0.05f, Speed);
                yield return u.Run(points, p => Record.CellCenter(p.x, p.y), 1f / T(0.22f));
            }
            for (int f = frame; f <= last; f++) AddLines(Record.StepInto(f));
            hud.SetLog(log);
            anim = null;
            var next = last < Record.Frames - 1 ? Record.StepInto(last + 1) : null;
            bool walksOn = Playing && next != null && next.actor == actor && next.action.kind == "move";
            Show(last, walksOn ? actor : -1);
            wait = walksOn ? 0f : gap / Speed;
        }

        /// The cells of a route, keeping only the turns one cannot cut: from each kept cell straight on
        /// to the farthest cell further along that a straight line reaches over free cells only.
        List<Vector2Int> Straighten(List<Vector2Int> route, HashSet<Vector2Int> taken)
        {
            var kept = new List<Vector2Int> { route[0] };
            int i = 0;
            while (i < route.Count - 1)
            {
                int j = route.Count - 1;
                while (j > i + 1 && !Clear(route[i], route[j], taken)) j--;
                kept.Add(route[j]);
                i = j;
            }
            return kept;
        }

        /// May one walk in a straight line between two cells' centres: every cell the walker's body
        /// (a little either side of the line) passes over is on the board, not blocked, not taken.
        bool Clear(Vector2Int a, Vector2Int b, HashSet<Vector2Int> taken)
        {
            Vector2 p = a, q = b;
            var d = q - p;
            var side = new Vector2(-d.y, d.x).normalized * 0.3f;
            int n = Mathf.CeilToInt(d.magnitude / 0.1f);
            for (int k = 0; k <= n; k++)
            {
                var c = Vector2.Lerp(p, q, k / (float)n) + new Vector2(0.5f, 0.5f);
                foreach (var o in new[] { c, c + side, c - side })
                {
                    var cell = new Vector2Int(Mathf.FloorToInt(o.x), Mathf.FloorToInt(o.y));
                    if (cell == a || cell == b) continue;
                    if (cell.x < 0 || cell.y < 0 || cell.x >= Record.Width || cell.y >= Record.Height
                        || Record.IsBlocked(cell.x, cell.y) || taken.Contains(cell)) return false;
                }
            }
            return true;
        }

        IEnumerator PlayStep(int frame)
        {
            // a walk over several steps (or several cells in one) runs as one
            var step0 = Record.StepInto(frame);
            var walk = WalkOf(frame, step0.actor);
            if (walk != null)
            {
                int last = frame;
                for (List<Vector2Int> more; (more = WalkOf(last + 1, step0.actor)) != null; last++) walk.AddRange(more);
                if (walk.Count > 1) { yield return PlayWalk(frame, last, walk); yield break; }
            }
            Pending = frame;
            var step = Record.StepInto(frame);
            PlaceActive(Record.Frame(frame - 1));
            shielded.Clear();
            foreach (var e in step.events)
            {
                var line = BattleText.Line(Record, e, step);
                if (line != null) { log.Add(line); hud.SetLog(log); }
                yield return Animate(e);
            }
            anim = null;
            var next = frame < Record.Frames - 1 ? Record.StepInto(frame + 1) : null;
            bool walksOn = Playing && next != null && next.actor == step.actor && next.action.kind == "move";
            Show(frame, walksOn ? step.actor : -1);
            wait = walksOn ? 0f : gap / Speed;
        }

        float T(float seconds) => seconds / Speed;

        readonly HashSet<int> shielded = new();   // units whose shield took the blow being animated

        IEnumerator Animate(EventJson e)
        {
            views.TryGetValue(e.unit, out var u);
            views.TryGetValue(e.target, out var t);
            switch (e.type)
            {
                case "moved":
                    if (u != null)
                    {
                        BattleFx.Dust(root, u.Position + Vector3.up * 0.05f, Speed);
                        yield return u.MoveTo(Record.CellCenter(e.x, e.y), T(0.22f));
                    }
                    break;
                case "used":
                    // a blow or a spell is shown by its "hit" / "cast"; the rest (block, challenge,
                    // calm, sermon, slip) only by the user's animation
                    var info = Record.Ability(e.ability);
                    if (u != null && u.Animated && info != null && info.damage == 0 && !info.delay)
                    {
                        if (t != null && t != u) u.LookAt(t.Position);
                        u.Play(UnitAnims.ForAbility(e.ability));
                        yield return Wait(T(0.4f));
                    }
                    break;
                case "hit":
                case "opportunity":
                    if (u != null && t != null && u != t)
                        yield return u.Lunge(t.Position, T(u.Animated ? 0.4f : 0.22f), UnitAnims.ForAbility(e.ability));
                    if (t != null)
                    {
                        var at = t.Position + Vector3.up * 0.55f;
                        if (e.ability == "lightning") BattleFx.Lightning(root, t.Position, Speed);
                        else if (e.ability == "fire_wave") BattleFx.Flames(root, t.Position + Vector3.up * 0.2f, Speed);
                        else if (e.amount > 0) BattleFx.Sparks(root, at, Speed);
                        t.Hurt((int)e.amount);
                        Floater(t.Position, e.amount > 0 ? $"−{e.amount:0}" : "0",
                                e.amount > 0 ? new Color(1f, 0.25f, 0.2f) : Color.white);
                        yield return t.Flash(T(t.Animated ? 0.3f : 0.18f), shielded.Remove(t.Id));
                    }
                    break;
                case "blocked":
                    if (u != null)
                    {
                        shielded.Add(e.unit);
                        BattleFx.ShieldSparks(root, u.Position + Vector3.up * 0.6f, Speed);
                        u.Soak((int)e.amount);
                        Floater(u.Position + Vector3.up * 0.4f, Lang.T("float.shield", e.amount.ToString("0")), new Color(0.4f, 0.7f, 1f));
                    }
                    yield return Wait(T(0.12f));
                    break;
                case "broken":
                    if (u != null) Floater(u.Position + Vector3.up * 0.4f, Lang.T("float.broken"), new Color(0.4f, 0.7f, 1f));
                    yield return Wait(T(0.2f));
                    break;
                case "stance":
                    u?.SetStance(e.note);
                    yield return Wait(T(0.15f));
                    break;
                case "turned":
                    if (u != null && t != null) u.LookAt(t.Position);
                    yield return Wait(T(0.08f));
                    break;
                case "held":
                    if (u != null)
                    {
                        if (t != null) u.LookAt(t.Position);
                        u.SetHeld(true);
                        u.Play(UnitAnims.Sitting, 0.2f);
                    }
                    yield return Wait(T(0.25f));
                    break;
                case "woke":
                    if (u != null) { u.SetHeld(false); u.Play(UnitAnims.StandUp); }
                    yield return Wait(T(0.3f));
                    break;
                case "cast":
                    if (u != null)
                    {
                        u.LookAt(Record.CellCenter(e.x, e.y));
                        u.Play(UnitAnims.SpellRaise);
                        BattleFx.Glitter(root, u.Position + Vector3.up * 1.1f,
                                         e.ability == "fire_wave" ? new Color(1f, 0.6f, 0.2f) :
                                         e.ability == "lightning" ? new Color(0.6f, 0.8f, 1f) : new Color(1f, 0.9f, 0.5f), Speed);
                        u.ShowCast(Record, e.ability, e.x, e.y);
                    }
                    yield return Wait(T(u != null && u.Animated ? 0.5f : 0.3f));
                    break;
                case "landed":
                    if (u != null)
                    {
                        u.Play(UnitAnims.SpellShoot);
                        foreach (var p in u.AreaPoints())   // the spell bursts on every cell it covers
                            if (e.ability == "lightning") BattleFx.Lightning(root, p, Speed);
                            else BattleFx.Flames(root, p, Speed);
                        yield return u.Land(landMat, T(0.35f));
                    }
                    break;
                case "died":
                    if (u != null)
                    {
                        yield return u.Fall(T(u.Animated ? 0.7f : 0.4f));
                        BattleFx.Smoke(root, u.Position + Vector3.up * 0.2f, Speed);
                    }
                    break;
                case "yielded":
                    if (u != null)
                    {
                        Floater(u.Position, Lang.T("float.yields"), Color.white);
                        BattleFx.Dust(root, u.Position + Vector3.up * 0.05f, Speed);
                        yield return u.Leave(T(0.6f));
                    }
                    break;
                case "ended":
                    break;
                default:
                    if (BattleText.Line(Record, e) != null) yield return Wait(T(0.12f));
                    break;
            }
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime) yield return null;
        }

        void Floater(Vector3 at, string text, Color color)
        {
            var go = new GameObject("Floater", typeof(RectTransform));
            go.transform.SetParent(root, false);
            go.transform.position = at + Vector3.up * 1.6f;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.richText = false;
            tmp.fontSize = 4f;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(6f, 1f);
            StartCoroutine(Rise(go, tmp, T(0.9f)));
        }

        IEnumerator Rise(GameObject go, TextMeshPro tmp, float seconds)
        {
            var cam = Camera.main;
            var start = go.transform.position;
            for (float t = 0; t < seconds && go != null; t += Time.deltaTime)
            {
                float k = t / seconds;
                go.transform.position = start + Vector3.up * k * 0.8f;
                if (cam != null) go.transform.rotation = cam.transform.rotation;
                tmp.alpha = 1f - k * k;
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        // ---------- helpers ----------

        internal static Transform Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        Material MakeMaterial(Color color)
        {
            Material m;
            if (baseMaterial != null) m = new Material(baseMaterial);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader not found; assign Base Material");
                m = new Material(shader);
            }
            m.SetTexture(BaseMapId, null);
            m.SetColor(BaseColorId, color);
            m.SetFloat(SmoothnessId, 0.15f);
            return m;
        }

        /// Unlit and see-through: grid lines, spell areas.
        internal static Material MakeTransparent(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) throw new InvalidOperationException("URP Unlit shader not found");
            var m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", 1f);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor(BaseColorId, color);
            return m;
        }

        /// A thin frame inside every walkable cell, just above the grass.
        static Mesh GridMesh(BattleRecord r, float inset = 0.03f, float width = 0.035f, float y = 0.006f)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Quad(float x0, float z0, float x1, float z1)
            {
                int i = verts.Count;
                verts.Add(new(x0, y, z0)); verts.Add(new(x0, y, z1)); verts.Add(new(x1, y, z1)); verts.Add(new(x1, y, z0));
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });   // clockwise seen from above
            }
            for (int cy = 0; cy < r.Height; cy++)
            for (int cx = 0; cx < r.Width; cx++)
            {
                if (r.IsBlocked(cx, cy)) continue;
                float x0 = cx + inset, x1 = cx + 1 - inset, z0 = r.Height - cy - 1 + inset, z1 = r.Height - cy - inset;
                Quad(x0, z0, x1, z0 + width);
                Quad(x0, z1 - width, x1, z1);
                Quad(x0, z0 + width, x0 + width, z1 - width);
                Quad(x1 - width, z0 + width, x1, z1 - width);
            }
            var mesh = new Mesh { name = "Grid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            Array.Fill(normals, Vector3.up);
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// A stable pseudo-random 0..1 per cell, so a battle looks the same every time it opens.
        static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xffff) / 65535f;
            }
        }

        /// The field's greens drained toward grey and a little toward olive, by fieldMute.
        Color Mute(Color c)
        {
            float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var olive = new Color(grey * 1.05f, grey, grey * 0.8f);
            return Color.Lerp(c, olive, fieldMuting);
        }

        static Color Tint(Color c, float k) =>
            new(Mathf.Clamp01(c.r * (1f + k)), Mathf.Clamp01(c.g * (1f + k)), Mathf.Clamp01(c.b * (1f + k)), 1f);

        T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }
    }
}
