using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Wayfarer.View
{
    /// A fly camera with no bounds, for looking at things from any angle. While it is on, the
    /// MapCamera on the same object is off; turning it off hands the view back to the MapCamera
    /// from where this one stands.
    /// Mouse/keyboard: drag (either button) looks, WASD flies, Q/E down/up, Shift faster, wheel moves forward.
    /// Touch: one finger looks, two fingers pinch to fly forward/back and drag to slide.
    [RequireComponent(typeof(Camera))]
    public sealed class FreeCamera : MonoBehaviour
    {
        [SerializeField] float speed = 6f;            // units per second
        [SerializeField] float fastFactor = 3f;
        [SerializeField] float lookSpeed = 0.15f;     // degrees per pixel
        [SerializeField] float touchMoveSpeed = 0.02f; // units per pixel of pinch or slide
        [SerializeField] float minHeight = 0.2f;

        float yaw, pitch;
        bool dragging;                                // a mouse drag that started off the HUD
        MapCamera map;

        /// Turn the free camera on or off on this camera; returns whether it is on now.
        public static bool Toggle(Camera cam)
        {
            if (!cam.TryGetComponent(out FreeCamera free))
                return cam.gameObject.AddComponent<FreeCamera>().enabled;   // added = on
            free.enabled = !free.enabled;
            return free.enabled;
        }

        void Awake() => map = GetComponent<MapCamera>();

        void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            if (map != null) map.enabled = false;
            var e = transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        void OnDisable()
        {
            EnhancedTouchSupport.Disable();
            if (map != null)
            {
                map.enabled = true;
                map.TakeOver();
            }
        }

        void LateUpdate()
        {
            var touches = ETouch.activeTouches;
            if (touches.Count >= 2) TwoFingers(touches[0], touches[1]);
            else if (touches.Count == 1 && !OverUi(touches[0].touchId)) Look(touches[0].delta);
            else MouseAndKeyboard();

            pitch = Mathf.Clamp(pitch, -89f, 89f);
            var p = transform.position;
            if (p.y < minHeight) transform.position = new Vector3(p.x, minHeight, p.z);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        void Look(Vector2 delta)
        {
            yaw += delta.x * lookSpeed;
            pitch -= delta.y * lookSpeed;
        }

        void TwoFingers(ETouch a, ETouch b)
        {
            Vector2 a1 = a.screenPosition, b1 = b.screenPosition;
            Vector2 a0 = a1 - a.delta, b0 = b1 - b.delta;
            float pinch = Vector2.Distance(a1, b1) - Vector2.Distance(a0, b0);
            var slide = (a.delta + b.delta) * 0.5f;
            transform.position += transform.forward * (pinch * touchMoveSpeed)
                                  - transform.right * (slide.x * touchMoveSpeed)
                                  - transform.up * (slide.y * touchMoveSpeed);
        }

        void MouseAndKeyboard()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                bool down = mouse.leftButton.isPressed || mouse.rightButton.isPressed;
                if (!down) dragging = false;
                else if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                    dragging = !OverUi(-1);
                if (dragging) Look(mouse.delta.ReadValue());
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f) transform.position += transform.forward * (Mathf.Sign(scroll) * speed * 0.15f);
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            var move = Vector3.zero;
            if (kb.wKey.isPressed) move.z += 1;
            if (kb.sKey.isPressed) move.z -= 1;
            if (kb.dKey.isPressed) move.x += 1;
            if (kb.aKey.isPressed) move.x -= 1;
            if (kb.eKey.isPressed) move.y += 1;
            if (kb.qKey.isPressed) move.y -= 1;
            if (move == Vector3.zero) return;
            float v = speed * (kb.shiftKey.isPressed ? fastFactor : 1f) * Time.unscaledDeltaTime;
            transform.position += (transform.rotation * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y) * v;
        }

        static bool OverUi(int pointerId) =>
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId);
    }
}
