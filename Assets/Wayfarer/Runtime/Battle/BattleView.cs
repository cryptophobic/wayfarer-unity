using System;
using System.Collections;
using System.Collections.Generic;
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
            Open(index);
        }

        void OnDestroy() => Clear();

        void Update()
        {
            Keys();
            if (!Playing || anim != null || Record == null) return;
            if (CurrentFrame >= Record.Frames - 1) { Playing = false; hud.Refresh(); return; }
            wait -= Time.deltaTime;
            if (wait <= 0f) anim = StartCoroutine(PlayStep(CurrentFrame + 1));
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var v in views.Values) v.FaceCamera(cam.transform.rotation);
            if (activeMarker != null && views.TryGetValue(activeId, out var active))   // follows it as it walks
                activeMarker.position = active.Position + Vector3.up * 0.01f;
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
            if (battles.Count == 0) return;
            Open(((index + delta) % battles.Count + battles.Count) % battles.Count);
        }

        public bool FreeCameraOn { get; private set; }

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
            if (battles.Count == 0 || battles[i] == null) { hud.Say("нема боїв: додайте JSON у Battles"); return; }
            try { Record = BattleRecord.Parse(battles[i].text, battles[i].name); }
            catch (BattleFormatException e)
            {
                Debug.LogError(e.Message);
                hud.Say(e.Message);
                return;
            }
            root = new GameObject("Battle").transform;
            root.SetParent(transform, false);
            BuildBoard();
            BuildUnits();
            var r = Record;
            if (mapCamera != null)
                mapCamera.Frame(new Rect(0, 0, r.Width, r.Height), new Vector3(r.Width / 2f, 0, r.Height / 2f),
                                Mathf.Max(r.Width, r.Height) * 0.95f);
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

        void BuildBoard()
        {
            var r = Record;
            var w = new WorldData { Width = r.Width, Height = r.Height };   // the mesher needs only the size
            float Top(int x, int y) => r.IsBlocked(x, y) ? 0.9f : 0f;
            Color32 Col(int x, int y)
            {
                if (r.IsBlocked(x, y)) return new Color(0.45f, 0.44f, 0.42f);
                return (x + y) % 2 == 0 ? new Color(0.42f, 0.58f, 0.30f) : new Color(0.38f, 0.54f, 0.27f);
            }
            var atlas = new ColorAtlas();
            var mat = Own(MakeMaterial(Color.white));
            foreach (var (mesh, _) in TerrainMesher.Build(w, 32, Top, Col, atlas))
            {
                Own(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));

            areaMat = Own(MakeMaterial(new Color(0.85f, 0.25f, 0.1f)));
            landMat = Own(MakeMaterial(new Color(1f, 0.75f, 0.1f)));
            activeMarker = Primitive(PrimitiveType.Cylinder, "Active", root, Vector3.zero,
                                     new Vector3(0.95f, 0.01f, 0.95f), Own(MakeMaterial(new Color(1f, 0.9f, 0.2f))));
        }

        void BuildUnits()
        {
            var sideMats = new[] { Own(MakeMaterial(new Color(0.2f, 0.45f, 0.95f))), Own(MakeMaterial(new Color(0.9f, 0.2f, 0.15f))) };
            var shieldMat = Own(MakeMaterial(new Color(0.35f, 0.6f, 1f)));
            var bladeMat = Own(MakeMaterial(new Color(1f, 0.55f, 0.1f)));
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

        IEnumerator PlayStep(int frame)
        {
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
            wait = gap / Speed;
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
                    if (u != null) yield return u.MoveTo(Record.CellCenter(e.x, e.y), T(0.22f));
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
                        u.Soak((int)e.amount);
                        Floater(u.Position + Vector3.up * 0.4f, $"щит −{e.amount:0}", new Color(0.4f, 0.7f, 1f));
                    }
                    yield return Wait(T(0.12f));
                    break;
                case "broken":
                    if (u != null) Floater(u.Position + Vector3.up * 0.4f, "щит пробито", new Color(0.4f, 0.7f, 1f));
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
                        u.ShowCast(Record, e.ability, e.x, e.y);
                    }
                    yield return Wait(T(u != null && u.Animated ? 0.5f : 0.3f));
                    break;
                case "landed":
                    if (u != null) { u.Play(UnitAnims.SpellShoot); yield return u.Land(landMat, T(0.35f)); }
                    break;
                case "died":
                    if (u != null) yield return u.Fall(T(u.Animated ? 0.7f : 0.4f));
                    break;
                case "yielded":
                    if (u != null) { Floater(u.Position, "здається", Color.white); yield return u.Leave(T(0.6f)); }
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

        T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }
    }
}
