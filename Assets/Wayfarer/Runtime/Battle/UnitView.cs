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

    /// One unit on the board: a disc in its side's colour, a body that turns to face, a shield
    /// (defense) or a blade (attack) for units with stances, a label, and the area of a spell it holds.
    sealed class UnitView
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        readonly UnitInfoJson info;
        readonly UnitLook look;
        readonly GameObject go;
        readonly Transform pivot, shieldPlate, blade, labelTr;
        readonly Material bodyMat, areaMat;
        readonly TextMeshPro label;
        readonly Transform board;
        readonly List<Renderer> areaCells = new();
        GameObject area;

        int hp, shield;
        float spirit;
        bool held, guarded, winded;

        public UnitView(UnitInfoJson info, UnitLook look, Transform board, Material body, Material side,
                        Material shieldMat, Material bladeMat, Material areaMat)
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
            if (look.FourLegs)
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

            shieldPlate = BattleView.Primitive(PrimitiveType.Cube, "Shield", pivot, new Vector3(-0.12f, h * 0.5f, 0.34f * g),
                                               new Vector3(0.5f, 0.55f, 0.07f), shieldMat);
            blade = BattleView.Primitive(PrimitiveType.Cube, "Blade", pivot, new Vector3(0.3f * g, h * 0.5f, 0.35f),
                                         new Vector3(0.06f, 0.06f, 0.75f), bladeMat);
            shieldPlate.gameObject.SetActive(false);
            blade.gameObject.SetActive(false);

            labelTr = new GameObject("Label", typeof(RectTransform)).transform;   // TMP needs a RectTransform
            labelTr.SetParent(go.transform, false);
            labelTr.localPosition = new Vector3(0, h + 0.55f, 0);
            label = labelTr.gameObject.AddComponent<TextMeshPro>();
            label.richText = false;
            label.fontSize = 2.4f;
            label.alignment = TextAlignmentOptions.Bottom;
            label.rectTransform.sizeDelta = new Vector2(5f, 1.5f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = Color.white;
            label.outlineWidth = 0.25f;
            label.outlineColor = new Color32(0, 0, 0, 255);
        }

        public Vector3 Position => go.transform.position;

        // ---------- state ----------

        public void Snap(UnitStateJson s, BattleRecord r)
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
            hp = s.hp; shield = s.shield; spirit = s.spirit;
            held = s.held; guarded = s.guarded; winded = s.winded;
            SetStance(s.stance);
            if (!string.IsNullOrEmpty(s.casting)) ShowCast(r, s.casting, s.cx, s.cy);
            else HideCast();
            UpdateLabel();
        }

        /// Facing on the board (y down) as a rotation in the world (z up the board).
        static Quaternion Facing(int fx, int fy) =>
            fx == 0 && fy == 0 ? Quaternion.identity : Quaternion.LookRotation(new Vector3(fx, 0, -fy));

        public void SetStance(string stance)
        {
            shieldPlate.gameObject.SetActive(stance == "defense");
            blade.gameObject.SetActive(stance == "attack");
        }

        public void Hurt(int damage) { hp -= damage; UpdateLabel(); }
        public void Soak(int amount) { shield = Mathf.Max(0, shield - amount); UpdateLabel(); }

        void UpdateLabel()
        {
            var text = $"{info.label}\n{Mathf.Max(0, hp)}/{info.hp}";
            if (info.shield > 0) text += $" · щит {shield}";
            if (info.fear > 0) text += $" · дух {spirit:0.#}";
            if (held) text += "\nслухає";
            else if (winded) text += "\nвидихся";
            else if (guarded) text += "\nзахист";
            label.text = text;
        }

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
                float top = r.IsBlocked(cx, cy) ? 0.92f : 0.03f;
                var cell = BattleView.Primitive(PrimitiveType.Cube, "Cell", area.transform, r.CellCenter(cx, cy, top),
                                                new Vector3(0.9f, 0.03f, 0.9f), areaMat);
                var rend = cell.GetComponent<Renderer>();
                rend.shadowCastingMode = ShadowCastingMode.Off;
                areaCells.Add(rend);
            }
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
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                go.transform.position = Vector3.Lerp(from, to, Smooth(t / seconds));
                yield return null;
            }
            go.transform.position = to;
        }

        public IEnumerator Lunge(Vector3 target, float seconds)
        {
            LookAt(target);
            var dir = target - go.transform.position;
            dir.y = 0;
            var reach = dir.normalized * Mathf.Min(0.4f, dir.magnitude * 0.4f);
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

        public IEnumerator Flash(float seconds)
        {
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
                foreach (var c in areaCells) c.transform.localScale = new Vector3(0.9f, 0.03f * k * 6f, 0.9f);
                yield return null;
            }
            HideCast();
        }

        public IEnumerator Fall(float seconds)
        {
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
            bodyMat.SetColor(BaseColorId, look.Color);
            foreach (var c in areaCells)
            {
                if (c == null) continue;
                c.sharedMaterial = areaMat;
                c.transform.localScale = new Vector3(0.9f, 0.03f, 0.9f);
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
