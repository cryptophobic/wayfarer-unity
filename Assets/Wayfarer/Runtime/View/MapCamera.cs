using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Wayfarer.World;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Wayfarer.View
{
    /// Perspective camera orbiting a point on the ground.
    /// Touch: one finger pans, two fingers pinch-zoom, pan and twist.
    /// Mouse/keyboard (editor): left drag pans, right drag rotates, wheel zooms, WASD pans, Q/E rotate.
    /// Gamepad: the right stick turns (left / right) and tilts (up / down); with L2 held, up / down
    /// brings it nearer or further.
    [RequireComponent(typeof(Camera))]
    public sealed class MapCamera : MonoBehaviour
    {
        [SerializeField] WorldView world;
        [SerializeField] float distance = 30f;
        [SerializeField] Vector2 distanceRange = new(6f, 160f);
        [SerializeField, Range(20f, 89f)] float pitch = 55f;
        [SerializeField] Vector2 pitchRange = new(30f, 85f);
        [SerializeField] float yaw;
        [SerializeField] float keyPanSpeed = 1.2f;    // fraction of distance per second
        [SerializeField] float rotateSpeed = 0.25f;   // degrees per pixel

        [Header("За спиной героя")]
        [Tooltip("Камера сама заходит герою за спину, когда он идёт (только поворот; наклон и расстояние не трогает).")]
        [SerializeField] bool behindHero = true;
        [Tooltip("Насколько вяло камера догоняет направление героя, секунд (больше — плавнее).")]
        [Range(0.2f, 5f)] [SerializeField] float behindLag = 1.2f;
        [Tooltip("Сколько секунд не крутить камеру самой после того, как её повернули вручную.")]
        [Range(0f, 10f)] [SerializeField] float manualPause = 3f;
        [Tooltip("Насколько герой ниже середины экрана: 0 — в центре, 0.5 — на полпути к нижнему краю, 1 — у самого края. Видно больше того, что впереди.")]
        [Range(0f, 0.9f)] [SerializeField] float heroLow = 0.45f;

        [Header("Бой")]
        [Tooltip("За сколько секунд камера переезжает к тому, чей ход (больше — плавнее).")]
        [Range(0.1f, 2f)] [SerializeField] float glideTime = 0.6f;

        Vector3 target;
        Vector3 glideVelocity;
        bool exploring = true;   // following the hero on the map (else: whoever's turn it is in battle)
        Rect bounds = new(0, 0, 1000, 1000);
        Camera cam;
        Transform follow;   // the hero, when exploring: the camera keeps it in the middle
        Vector3 lastFollow;
        float yawVelocity;
        float manualTurnAt = -100f;   // when the camera was last turned by hand

        public float Yaw => yaw;

        /// In battle: glide over to `who` (whose turn it is) and orbit it, keeping the turn, tilt
        /// and distance the player chose. Null: stay where it is.
        public void Watch(Transform who)
        {
            if (who == follow) return;
            exploring = false;
            follow = who;
            if (who != null) lastFollow = who.position;
        }

        /// Keep `who` in the middle of the view from `dist` (null: free again). While following,
        /// WASD and dragging belong to the hero; rotating and zooming still work.
        public void FollowTarget(Transform who, float dist)
        {
            exploring = true;
            if (who != null && follow != who) distance = Mathf.Clamp(dist, distanceRange.x, distanceRange.y);
            follow = who;
            if (who != null)
            {
                lastFollow = who.position;
                Focus(who.position);
            }
        }

        void Awake() => cam = GetComponent<Camera>();

        void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            if (world != null)
            {
                world.Built += OnWorldBuilt;
                if (world.World != null) OnWorldBuilt(world.World);
            }
        }

        void OnDisable()
        {
            if (world != null) world.Built -= OnWorldBuilt;
            EnhancedTouchSupport.Disable();
        }

        void OnWorldBuilt(WorldData w)
        {
            bounds = new Rect(0, 0, w.Width, w.Height);
            if (follow == null) Focus(w.TileCenter(w.Spawn.x, w.Spawn.y));
        }

        /// Look at `point` from `dist`, keeping the target inside `area` (x, z on the ground):
        /// for views that are not a WorldView, like the battle board.
        public void Frame(Rect area, Vector3 point, float dist)
        {
            bounds = area;
            distance = Mathf.Clamp(dist, distanceRange.x, distanceRange.y);
            Focus(point);
        }

        /// Take over from wherever the camera stands now (after the free camera): orbit the point
        /// on the ground it looks at, from the same direction, within this camera's limits.
        public void TakeOver()
        {
            var t = transform;
            var ray = new Ray(t.position, t.forward);
            var ground = new Plane(Vector3.up, new Vector3(0f, target.y, 0f));
            float d = ground.Raycast(ray, out float hit) ? hit : distance;   // looking at the sky: keep the distance
            var p = ray.GetPoint(d);
            target = new Vector3(p.x, target.y, p.z);
            distance = Mathf.Clamp(d, distanceRange.x, distanceRange.y);
            var e = t.eulerAngles;
            yaw = e.y;
            pitch = Mathf.Clamp(e.x > 180f ? e.x - 360f : e.x, pitchRange.x, pitchRange.y);
            Apply();
        }

        public void Focus(Vector3 point)
        {
            target = point;
            Apply();
        }

        void LateUpdate()
        {
            var touches = ETouch.activeTouches;
            if (touches.Count >= 2) TwoFingers(touches[0], touches[1]);
            else if (touches.Count == 1 && follow == null) Pan(touches[0].screenPosition - touches[0].delta, touches[0].screenPosition);
            else MouseAndKeyboard();
            Pad();
            if (follow != null && exploring)   // ease after the hero, so steps don't jolt the view
            {
                target = Vector3.Lerp(target, follow.position, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
                Behind();
            }
            else if (follow != null)   // battle: a smooth glide to whoever acts, then along with it
                target = Vector3.SmoothDamp(target, follow.position, ref glideVelocity, glideTime, float.PositiveInfinity, Time.unscaledDeltaTime);
            Apply();
        }

        /// While the hero walks, swing round behind it, lagging; only the yaw, and not for a while
        /// after the player turned the view by hand.
        void Behind()
        {
            var moved = follow.position - lastFollow;
            lastFollow = follow.position;
            moved.y = 0f;
            if (!behindHero || Time.unscaledTime - manualTurnAt < manualPause) { yawVelocity = 0f; return; }
            if (moved.sqrMagnitude < 1e-6f) { yawVelocity = 0f; return; }   // standing still: leave the view be
            yaw = Mathf.SmoothDampAngle(yaw, follow.eulerAngles.y, ref yawVelocity, behindLag,
                                        float.PositiveInfinity, Time.unscaledDeltaTime);
        }

        void TwoFingers(ETouch a, ETouch b)
        {
            Vector2 a1 = a.screenPosition, b1 = b.screenPosition;
            Vector2 a0 = a1 - a.delta, b0 = b1 - b.delta;
            float d0 = Vector2.Distance(a0, b0), d1 = Vector2.Distance(a1, b1);
            if (d0 > 1f && d1 > 1f) Zoom(d0 / d1);
            Pan((a0 + b0) * 0.5f, (a1 + b1) * 0.5f);
            float twist = Vector2.SignedAngle(b1 - a1, b0 - a0);
            yaw += twist;
            if (Mathf.Abs(twist) > 0.01f) manualTurnAt = Time.unscaledTime;
        }

        void MouseAndKeyboard()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue(), delta = mouse.delta.ReadValue();
                if (mouse.leftButton.isPressed && follow == null) Pan(pos - delta, pos);
                if (mouse.rightButton.isPressed)
                {
                    if (delta.sqrMagnitude > 0f) manualTurnAt = Time.unscaledTime;
                    yaw += delta.x * rotateSpeed;
                    pitch = Mathf.Clamp(pitch - delta.y * rotateSpeed, pitchRange.x, pitchRange.y);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f) Zoom(scroll > 0f ? 0.9f : 1.1f);
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.qKey.isPressed) { yaw -= 90f * Time.unscaledDeltaTime; manualTurnAt = Time.unscaledTime; }
            if (kb.eKey.isPressed) { yaw += 90f * Time.unscaledDeltaTime; manualTurnAt = Time.unscaledTime; }
            if (follow != null) return;   // the keys walk the hero
            Vector2 move = Vector2.zero;
            if (kb.wKey.isPressed) move.y += 1;
            if (kb.sKey.isPressed) move.y -= 1;
            if (kb.dKey.isPressed) move.x += 1;
            if (kb.aKey.isPressed) move.x -= 1;
            if (move != Vector2.zero)
            {
                var rot = Quaternion.Euler(0f, yaw, 0f);
                target += rot * new Vector3(move.x, 0f, move.y) * (keyPanSpeed * distance * Time.unscaledDeltaTime);
            }
        }

        void Pad()
        {
            var pad = Gamepad.current;
            if (pad == null) return;
            var s = pad.rightStick.ReadValue();
            if (s.magnitude < 0.2f) return;
            if (Mathf.Abs(s.x) > 0.2f) { yaw += s.x * 110f * Time.unscaledDeltaTime; manualTurnAt = Time.unscaledTime; }
            if (Mathf.Abs(s.y) > 0.2f)
            {
                if (pad.leftTrigger.ReadValue() > 0.5f) Zoom(1f - s.y * 1.2f * Time.unscaledDeltaTime);   // L2 held: nearer / further
                else pitch = Mathf.Clamp(pitch - s.y * 60f * Time.unscaledDeltaTime, pitchRange.x, pitchRange.y);
            }
        }

        void Zoom(float factor) =>
            distance = Mathf.Clamp(distance * factor, distanceRange.x, distanceRange.y);

        /// Drag the ground: the point under `from` ends up under `to`.
        void Pan(Vector2 from, Vector2 to)
        {
            var ground = new Plane(Vector3.up, new Vector3(0f, target.y, 0f));
            if (Hit(ground, from, out var p0) && Hit(ground, to, out var p1))
                target += p0 - p1;
        }

        bool Hit(Plane plane, Vector2 screen, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(screen);
            bool ok = plane.Raycast(ray, out float t);
            point = ok ? ray.GetPoint(t) : default;
            return ok;
        }

        void Apply()
        {
            target.x = Mathf.Clamp(target.x, bounds.xMin, bounds.xMax);
            target.z = Mathf.Clamp(target.z, bounds.yMin, bounds.yMax);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var at = target - rot * Vector3.forward * distance;
            if (follow != null && exploring && cam != null && !cam.orthographic)   // lift the view: the hero sits lower on screen
                at += rot * Vector3.up * (heroLow * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            transform.SetPositionAndRotation(at, rot);
        }
    }
}
