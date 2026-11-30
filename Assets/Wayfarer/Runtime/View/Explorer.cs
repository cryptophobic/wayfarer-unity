using System.Collections.Generic;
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
    /// game lets it (walkable tiles; not through people, nor passages that are barred by an obstacle
    /// or a shortcut not yet opened), stands on the relief, and the map camera follows it. Entering
    /// a region shows its name for a moment. WorldView adds this component when "Исследование" is on.
    public sealed class Explorer : MonoBehaviour
    {
        const float Radius = 0.28f;        // tiles: the hero's footprint against solid tiles
        const float WalkSpeed = 2.2f;      // tiles per second
        const float RunSpeed = 4f;
        const float TurnSpeed = 720f;      // degrees per second

        WorldView view;
        MapCamera mapCamera;
        Transform hero;
        Animator animator;
        bool walking;
        readonly HashSet<int> solid = new();   // tile indices closed to the hero besides non-walkable ones
        int region = int.MinValue;
        TextMeshProUGUI banner;
        float bannerTime;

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
            foreach (var n in w.Npcs)    // people take up their 2x2 spot
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                    if (w.InBounds(n.Tile.x + dx, n.Tile.y + dy)) solid.Add(w.Index(n.Tile.x + dx, n.Tile.y + dy));

            if (hero == null) Spawn(w);
            else hero.position = Ground(hero.position);   // the relief may have changed

            if (mapCamera == null && Camera.main != null) mapCamera = Camera.main.GetComponent<MapCamera>();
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
            hero.SetParent(transform, false);
            model.SetParent(hero, false);
            model.localPosition = entry != null ? Vector3.zero : Vector3.up * 0.4f;
            hero.position = Ground(w.ToWorld(w.Spawn.x + 0.5f, w.Spawn.y + 0.5f));
            BuildBanner();
        }

        void Update()
        {
            if (hero == null || view == null || view.World == null) return;
            var input = ReadMove(out bool run);
            var w = view.World;

            if (input.sqrMagnitude > 0.01f)
            {
                float yaw = mapCamera != null ? mapCamera.Yaw : 0f;
                var dir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
                float speed = (run ? RunSpeed : WalkSpeed) * Mathf.Min(1f, input.magnitude);
                var step = dir.normalized * speed * Time.deltaTime;
                // one axis at a time, so the hero slides along walls instead of sticking to them
                var p = hero.position;
                if (Free(p.x + step.x, p.z)) p.x += step.x;
                if (Free(p.x, p.z + step.z)) p.z += step.z;
                hero.position = Ground(p);
                var look = Quaternion.LookRotation(dir, Vector3.up);
                hero.rotation = Quaternion.RotateTowards(hero.rotation, look, TurnSpeed * Time.deltaTime);
                SetWalking(true, speed / WalkSpeed);
            }
            else SetWalking(false, 1f);

            var tile = w.ToTile(hero.position);
            if (w.InBounds(tile.x, tile.y))
            {
                int r = w.RegionAt(tile.x, tile.y);
                if (r != WorldData.Wall && r != region)
                {
                    region = r;
                    var name = w.Regions.Find(x => x.Id == r)?.NameUk;
                    if (!string.IsNullOrEmpty(name)) ShowBanner(name);
                }
            }
            FadeBanner();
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
                if (!w.InBounds(t.x, t.y) || !w.IsWalkable(t.x, t.y) || solid.Contains(w.Index(t.x, t.y))) return false;
            }
            return true;
        }

        Vector3 Ground(Vector3 p) => new(p.x, view.GroundAt(p), p.z);

        void SetWalking(bool on, float pace)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.speed = on ? Mathf.Clamp(pace, 0.8f, 1.8f) : 1f;
            if (on == walking) return;
            walking = on;
            animator.CrossFadeInFixedTime(on ? UnitAnims.Walk : UnitAnims.Idle, 0.15f);
        }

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
