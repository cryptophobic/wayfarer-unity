using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wayfarer.Battle
{
    /// How a unit kind looks while units are primitives. Models replace this later.
    public readonly struct UnitLook
    {
        public readonly Color Color;
        public readonly float Height, Girth;
        public readonly bool FourLegs;

        UnitLook(Color color, float height, float girth = 1f, bool fourLegs = false)
        {
            Color = color; Height = height; Girth = girth; FourLegs = fourLegs;
        }

        public static UnitLook Of(string kind) => kind switch
        {
            "knight" => new(new Color(0.62f, 0.66f, 0.74f), 1.05f, 1.1f),
            "rogue" => new(new Color(0.22f, 0.5f, 0.28f), 0.9f),
            "monk" => new(new Color(0.95f, 0.68f, 0.22f), 0.95f),
            "mage" => new(new Color(0.55f, 0.3f, 0.82f), 1f),
            "wolf" => new(new Color(0.5f, 0.5f, 0.53f), 0.6f, 1f, true),
            "troll" => new(new Color(0.32f, 0.44f, 0.26f), 1.6f, 1.5f),
            "brigand" => new(new Color(0.55f, 0.37f, 0.2f), 1f),
            _ => new(new Color(0.7f, 0.7f, 0.7f), 1f),
        };
    }

    /// One unit on the board: a disc in its side's colour, a body that turns to face, a label, and
    /// the area of a spell it holds. The body is a model with an Animator when UnitModels has one
    /// for the kind (stances and blows are animations then), else primitives: a capsule, with a
    /// shield (defense) or a blade (attack) for units with stances.
    sealed class UnitView
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        readonly UnitInfoJson info;
        readonly UnitLook look;
        readonly GameObject go;
        readonly Transform pivot, shieldPlate, blade, labelTr;
        readonly Material bodyMat, areaMat;
        readonly Animator animator;               // null for primitives
        readonly TextMeshPro label;
        readonly Transform board;
        readonly List<Renderer> areaCells = new();
        float cellSize = 1f;   // a cell's side, metres (2 on the world's map)
        GameObject area;

        int hp, shield;
        float spirit;
        bool held, guarded, winded;
        string stance = "";
        int level;
        bool trick;

        public UnitView(UnitInfoJson info, UnitLook look, UnitModels.Entry model, Transform board, Material body,
                        Material side, Material shieldMat, Material bladeMat, Material areaMat)
        {
            this.info = info;
            this.look = look;
            this.board = board;
            bodyMat = body;
            this.areaMat = areaMat;
            go = new GameObject($"Unit {info.id} {info.labelEn}");
            go.transform.SetParent(board, false);

            BattleView.Primitive(PrimitiveType.Cylinder, "Side", go.transform, new Vector3(0, 0.02f, 0),
                                 new Vector3(0.8f, 0.015f, 0.8f), side);
            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(go.transform, false);

            float h = look.Height, g = look.Girth;
            Transform b;
            if (model != null)
            {
                b = Object.Instantiate(model.model, pivot, false).transform;
                b.name = "Model";
                h = UnitModels.Dress(b, model, info.id * 7919 + 17);
                UnitModels.KeepProps(b, model.props);
                if (!b.TryGetComponent(out animator)) animator = b.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = model.controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            else if (look.FourLegs)
            {
                b = BattleView.Primitive(PrimitiveType.Capsule, "Body", pivot, new Vector3(0, h * 0.55f, 0),
                                         new Vector3(0.38f * g, 0.4f * g, 0.38f * g), body);
                b.localRotation = Quaternion.Euler(90f, 0f, 0f);
                BattleView.Primitive(PrimitiveType.Cube, "Head", pivot, new Vector3(0, h * 0.75f, 0.42f),
                                     new Vector3(0.24f, 0.22f, 0.3f), body);
            }
            else
            {
                b = BattleView.Primitive(PrimitiveType.Capsule, "Body", pivot, new Vector3(0, h * 0.5f, 0),
                                         new Vector3(0.5f * g, h * 0.5f, 0.5f * g), body);
                BattleView.Primitive(PrimitiveType.Cube, "Nose", pivot, new Vector3(0, h * 0.78f, 0.24f * g),
                                     new Vector3(0.16f, 0.12f, 0.18f), side);
            }
            foreach (var r in b.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;

            if (animator == null)
            {
            shieldPlate = BattleView.Primitive(PrimitiveType.Cube, "Shield", pivot, new Vector3(-0.12f, h * 0.5f, 0.34f * g),
                                               new Vector3(0.5f, 0.55f, 0.07f), shieldMat);
            blade = BattleView.Primitive(PrimitiveType.Cube, "Blade", pivot, new Vector3(0.3f * g, h * 0.5f, 0.35f),
                                         new Vector3(0.06f, 0.06f, 0.75f), bladeMat);
            shieldPlate.gameObject.SetActive(false);
            blade.gameObject.SetActive(false);
            }

            labelTr = new GameObject("Tag").transform;   // turned to the camera every frame
            labelTr.SetParent(go.transform, false);
            labelTr.localPosition = new Vector3(0, h + 0.3f, 0);
            BuildBars();
            var text = new GameObject("Label", typeof(RectTransform));   // TMP needs a RectTransform
            text.transform.SetParent(labelTr, false);
            text.transform.localPosition = new Vector3(0, BarH / 2f + 0.06f, 0);
            label = text.AddComponent<TextMeshPro>();
            label.richText = false;
            label.fontSize = 1.4f;
            label.alignment = TextAlignmentOptions.Bottom;
            label.rectTransform.sizeDelta = new Vector2(5f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = Color.white;
            label.outlineWidth = 0.25f;
            label.outlineColor = new Color32(0, 0, 0, 255);
        }

        // ---------- the tag over the head ----------

        /// Names over the units (else only states like "слухає"); BattleView sets it from its Inspector.
        public static bool ShowNames;

        const float BarW = 0.9f, BarH = 0.075f, Rim = 0.03f, Tick = 0.012f, TickHp = 10f;
        static readonly Color HeroFill = new(0.40f, 0.85f, 0.45f), FoeFill = new(0.95f, 0.32f, 0.26f),
                              Empty = new(0.17f, 0.17f, 0.19f), Back = new(0.04f, 0.04f, 0.05f),
                              SpiritFill = new(1f, 0.78f, 0.30f);
        static readonly Dictionary<Color, Material> flat = new();
        Transform hpFill, spiritFill;
        float spiritMax;

        /// A health bar of one width for everyone (the numbers are in tens: a wolf has 60), with a
        /// tick every 10 HP while they stay readable, and a thin spirit line under it for units
        /// that may lose heart; all flat quads facing the camera.
        void BuildBars()
        {
            bool spiritBar = info.fear > 0f;
            float spiritH = spiritBar ? 0.035f : 0f, gap = 0.025f, below = spiritBar ? spiritH + gap : 0f;
            Quad("Back", new Vector3(0, -below / 2f, 0), new Vector2(BarW + Rim * 2f, BarH + below + Rim * 2f), Back);
            Quad("HP", new Vector3(0, 0, -0.004f), new Vector2(BarW, BarH), Empty);
            hpFill = Quad("HPFill", new Vector3(0, 0, -0.006f), new Vector2(BarW, BarH),
                          info.side == 0 ? HeroFill : FoeFill).transform;
            int ticks = Mathf.CeilToInt(Mathf.Max(1, info.hp) / TickHp) - 1;
            if (ticks <= 15)
                for (int i = 1; i <= ticks; i++)
                    Quad("Tick", new Vector3(-BarW / 2f + BarW * i * TickHp / info.hp, 0, -0.008f), new Vector2(Tick, BarH), Back);
            if (spiritBar)
            {
                float y = -BarH / 2f - gap - spiritH / 2f;
                Quad("Spirit", new Vector3(0, y, -0.004f), new Vector2(BarW, spiritH), Empty);
                spiritFill = Quad("SpiritFill", new Vector3(0, y, -0.006f), new Vector2(BarW, spiritH), SpiritFill).transform;
            }
        }

        /// Fill a bar quad from the left to `k` of the full width.
        static void FillTo(Transform bar, float k)
        {
            k = Mathf.Clamp01(k);
            bar.localScale = new Vector3(Mathf.Max(0.0001f, BarW * k), bar.localScale.y, 1f);
            bar.localPosition = new Vector3(-BarW / 2f + BarW * k / 2f, bar.localPosition.y, bar.localPosition.z);
        }

        Renderer Quad(string name, Vector3 at, Vector2 size, Color color)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(labelTr, false);
            q.transform.localPosition = at;
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = q.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = Flat(color);
            return r;
        }

        static Material Flat(Color c)
        {
            if (flat.TryGetValue(c, out var m) && m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor(BaseColorId, c);
            m.SetFloat("_Cull", 0f);
            return flat[c] = m;
        }

        public Vector3 Position => go.transform.position;
        public Transform Root => go.transform;
        public int Id => info.id;

        // ---------- state ----------

        /// Show the unit as it stands in `s`. settle: go back to the rest animation (not when the
        /// same unit walks on in the next step, so a walk doesn't stutter between steps).
        public void Snap(UnitStateJson s, BattleRecord r, bool settle = true)
        {
            StopEffects();
            if (!s.alive)
            {
                go.SetActive(false);
                HideCast();
                return;
            }
            go.SetActive(true);
            go.transform.position = r.CellCenter(s.x, s.y);
            pivot.rotation = Facing(s.fx, s.fy);
            hp = s.hp; shield = s.shield; spirit = s.spirit; level = s.level; trick = s.trick;
            held = s.held; guarded = s.guarded; winded = s.winded;
            SetStance(s.stance);
            if (settle) Rest();
            if (!string.IsNullOrEmpty(s.casting)) ShowCast(r, s.casting, s.cx, s.cy);
            else HideCast();
            UpdateLabel();
        }

        /// Facing on the board (y down) as a rotation in the world (z up the board).
        static Quaternion Facing(int fx, int fy) =>
            fx == 0 && fy == 0 ? Quaternion.identity : Quaternion.LookRotation(new Vector3(fx, 0, -fy));

        public void SetStance(string stance)
        {
            this.stance = stance ?? "";
            if (animator != null) { animator.SetInteger(UnitAnims.RestParam, RestState); return; }
            shieldPlate.gameObject.SetActive(stance == "defense");
            blade.gameObject.SetActive(stance == "attack");
        }

        public void SetHeld(bool value)
        {
            held = value;
            if (animator != null) animator.SetInteger(UnitAnims.RestParam, RestState);
            UpdateLabel();
        }

        // ---------- animator ----------

        public bool Animated => animator != null;

        int RestState => held ? UnitAnims.RestSit : stance == "defense" ? UnitAnims.RestGuard : UnitAnims.RestIdle;

        public void SetSpeed(float speed)
        {
            if (animator != null) animator.speed = speed;
        }

        /// Play a state of UnitAnims; one-shots go back to the rest state on their own.
        public void Play(string state, float fade = 0.08f)
        {
            if (animator == null || string.IsNullOrEmpty(state) || !go.activeInHierarchy) return;
            animator.SetInteger(UnitAnims.RestParam, RestState);
            animator.CrossFadeInFixedTime(state, fade);
        }

        /// Back to the loop the unit rests in (idle, guarding, sitting), unless it is there already.
        public void Rest()
        {
            if (animator == null || !go.activeInHierarchy) return;
            var state = RestState switch
            {
                UnitAnims.RestSit => UnitAnims.Sitting,
                UnitAnims.RestGuard => UnitAnims.Guarding,
                _ => UnitAnims.Idle,
            };
            animator.SetInteger(UnitAnims.RestParam, RestState);
            if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash != Animator.StringToHash(state))
                animator.CrossFadeInFixedTime(state, 0.15f);
        }

        public void Hurt(int damage) { hp -= damage; UpdateLabel(); }
        public void Soak(int amount) { shield = Mathf.Max(0, shield - amount); UpdateLabel(); }

        void UpdateLabel()
        {
            if (hpFill != null) FillTo(hpFill, hp / (float)Mathf.Max(1, info.hp));
            if (spiritFill != null)
            {
                spiritMax = Mathf.Max(spiritMax, spirit, 0.01f);
                FillTo(spiritFill, spirit / spiritMax);
            }
            string state = held ? Lang.T("unit.listens") : winded ? Lang.T("unit.winded") : guarded ? Lang.T("unit.guard") : StanceWord();
            string name = Lang.Pick(info.label, info.labelEn, info.labelRu);
            label.text = ShowNames ? (state.Length > 0 ? $"{name} · {state}" : name) : state;
        }

        /// Gart's stance and blow level, Rhen's trick at hand: what the bar alone doesn't say.
        string StanceWord()
        {
            if (info.levels > 0)
                return stance == "attack" ? (level > 0 ? Lang.T("unit.attackLevel", level) : Lang.T("unit.attack")) : stance == "defense" ? Lang.T("unit.guard") : "";
            return trick && HasTricks ? Lang.T("unit.tricky") : "";
        }

        bool HasTricks => info.abilities != null && System.Array.Exists(info.abilities, a => a == "wait" || a == "slip");

        public void FaceCamera(Quaternion rotation)
        {
            if (go.activeSelf) labelTr.rotation = rotation;
        }

        // ---------- spells ----------

        public void ShowCast(BattleRecord r, string ability, int x, int y)
        {
            HideCast();
            int radius = r.Ability(ability)?.area ?? 0;
            area = new GameObject($"Cast {info.labelEn}");
            area.transform.SetParent(board, false);
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                int cx = x + dx, cy = y + dy;
                if (cx < 0 || cy < 0 || cx >= r.Width || cy >= r.Height) continue;
                float top = r.IsBlocked(cx, cy) && r.Map == null ? 0.92f : 0.03f;   // over an arena's boulder; on the map, on the ground
                cellSize = r.CellSize;
                var cell = BattleView.Primitive(PrimitiveType.Cube, "Cell", area.transform, r.CellCenter(cx, cy, top),
                                                new Vector3(0.9f * cellSize, 0.03f, 0.9f * cellSize), areaMat);
                var rend = cell.GetComponent<Renderer>();
                rend.shadowCastingMode = ShadowCastingMode.Off;
                areaCells.Add(rend);
            }
        }

        /// Centres of the cells the spell being held will fall on (empty when none).
        public List<Vector3> AreaPoints()
        {
            var points = new List<Vector3>();
            foreach (var c in areaCells) if (c != null) points.Add(c.transform.position);
            return points;
        }

        void HideCast()
        {
            if (area != null) Object.Destroy(area);
            area = null;
            areaCells.Clear();
        }

        // ---------- animations (coroutines run by BattleView) ----------

        public IEnumerator MoveTo(Vector3 to, float seconds)
        {
            var from = go.transform.position;
            var dir = to - from;
            if (dir.sqrMagnitude > 1e-4f) pivot.rotation = Quaternion.LookRotation(dir);
            if (animator != null && animator.GetCurrentAnimatorStateInfo(0).shortNameHash != Animator.StringToHash(UnitAnims.Walk))
                Play(UnitAnims.Walk, 0.1f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                go.transform.position = Vector3.Lerp(from, to, animator != null ? t / seconds : Smooth(t / seconds));
                yield return null;
            }
            go.transform.position = to;
        }

        /// A run along `cells` (board coordinates, the first where it stands) at `speed` cells a
        /// second, `place` putting a board point on the ground (the map's relief under the way, not
        /// a straight line through a hill), turning smoothly toward the way it goes.
        public IEnumerator Run(List<Vector2> cells, System.Func<Vector2, Vector3> place, float speed)
        {
            if (animator != null && animator.GetCurrentAnimatorStateInfo(0).shortNameHash != Animator.StringToHash(UnitAnims.Walk))
                Play(UnitAnims.Walk, 0.1f);
            var at = cells[0];
            for (int i = 1; i < cells.Count; i++)
            {
                var to = cells[i];
                while (true)
                {
                    var next = Vector2.MoveTowards(at, to, speed * Time.deltaTime);
                    var flat = place(to) - place(at);
                    flat.y = 0f;
                    if (flat.sqrMagnitude > 1e-4f)
                        pivot.rotation = Quaternion.RotateTowards(pivot.rotation, Quaternion.LookRotation(flat), 900f * Time.deltaTime);
                    at = next;
                    go.transform.position = place(at);
                    if (at == to) break;
                    yield return null;
                }
            }
        }

        /// A blow toward `target`: the model plays `state` and leans in a little; a primitive lunges.
        public IEnumerator Lunge(Vector3 target, float seconds, string state = null)
        {
            LookAt(target);
            var dir = target - go.transform.position;
            dir.y = 0;
            var reach = dir.normalized * Mathf.Min(animator != null ? 0.15f : 0.4f, dir.magnitude * 0.4f);
            Play(state);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                pivot.localPosition = reach * Mathf.Sin(Mathf.PI * t / seconds);
                yield return null;
            }
            pivot.localPosition = Vector3.zero;
        }

        public void LookAt(Vector3 target)
        {
            var dir = target - go.transform.position;
            dir.y = 0;
            if (dir.sqrMagnitude > 1e-4f) pivot.rotation = Quaternion.LookRotation(dir);
        }

        /// Being struck: a model flinches (or takes it on the shield), a primitive flashes red.
        public IEnumerator Flash(float seconds, bool onShield = false)
        {
            if (animator != null)
            {
                Play(onShield ? UnitAnims.BlockHit : UnitAnims.Hit);
                for (float t = 0; t < seconds; t += Time.deltaTime) yield return null;
                yield break;
            }
            var hurt = new Color(1f, 0.3f, 0.25f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                bodyMat.SetColor(BaseColorId, Color.Lerp(hurt, look.Color, t / seconds));
                yield return null;
            }
            bodyMat.SetColor(BaseColorId, look.Color);
        }

        public IEnumerator Land(Material flash, float seconds)
        {
            foreach (var c in areaCells) c.sharedMaterial = flash;
            for (float t = 0; t < seconds && area != null; t += Time.deltaTime)
            {
                float k = 1f + 0.5f * Mathf.Sin(Mathf.PI * t / seconds);
                foreach (var c in areaCells) c.transform.localScale = new Vector3(0.9f * cellSize, 0.03f * k * 6f, 0.9f * cellSize);
                yield return null;
            }
            HideCast();
        }

        public IEnumerator Fall(float seconds)
        {
            if (animator != null)
            {
                Play(UnitAnims.Death);
                for (float t = 0; t < seconds; t += Time.deltaTime) yield return null;
                HideCast();
                yield break;
            }
            var start = pivot.localRotation;
            var lying = start * Quaternion.Euler(-90f, 0f, 0f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Smooth(t / seconds);
                pivot.localRotation = Quaternion.Slerp(start, lying, k);
                pivot.localPosition = Vector3.down * 0.25f * k;
                yield return null;
            }
            HideCast();
        }

        public IEnumerator Leave(float seconds)
        {
            Play(UnitAnims.SitDown);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                pivot.localScale = Vector3.one * (1f - 0.6f * (t / seconds));
                yield return null;
            }
            HideCast();
        }

        /// Undo whatever an interrupted animation left half done.
        public void StopEffects()
        {
            pivot.localPosition = Vector3.zero;
            pivot.localScale = Vector3.one;
            if (animator == null) bodyMat.SetColor(BaseColorId, look.Color);
            foreach (var c in areaCells)
            {
                if (c == null) continue;
                c.sharedMaterial = areaMat;
                c.transform.localScale = new Vector3(0.9f * cellSize, 0.03f, 0.9f * cellSize);
            }
        }

        public void Dispose()
        {
            HideCast();
            if (go != null) Object.Destroy(go);
        }

        static float Smooth(float k) => k * k * (3f - 2f * k);
    }
}
