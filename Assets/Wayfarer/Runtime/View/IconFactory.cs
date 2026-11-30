using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// Pictures for the menus taken of our own 3D models: an item's icon from its PropMesher model,
    /// a hero's portrait from its KayKit model. A camera that sees only one layer photographs the
    /// model far below the world, on a transparent background, once; the sprites are kept.
    sealed class IconFactory
    {
        const int Layer = 31;   // nothing else in the project uses it
        readonly Transform stage;
        readonly Camera cam;
        readonly RenderTexture target;
        readonly List<Object> made = new();

        public IconFactory(int size = 160)
        {
            stage = new GameObject("Icon Stage").transform;
            stage.position = new Vector3(0f, -500f, 0f);
            var camGo = new GameObject("Icon Camera");
            camGo.transform.SetParent(stage, false);
            cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 60f;
            target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            made.Add(target);
        }

        /// Photograph a model looking along `look` (the camera's forward), filling `fill` of the
        /// picture; `focus` moves the framed point up (0 = the middle of the model, 0.25 = higher);
        /// `frameHeight` above 0 frames that share of the model's height (a portrait: 0.5).
        public Sprite Snap(GameObject model, Vector3 look, float fill = 0.9f, float focus = 0f, float frameHeight = 0f)
        {
            model.transform.SetParent(stage, false);
            model.transform.localPosition = Vector3.zero;
            SetLayer(model.transform);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return null;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float extent = frameHeight > 0f ? b.size.y * frameHeight * 0.5f : Mathf.Max(b.extents.x, b.extents.y, b.extents.z);
            var center = b.center + Vector3.up * b.size.y * focus;
            look = look.normalized;
            cam.transform.position = center - look * (extent * 6f + 5f);
            cam.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
            cam.orthographicSize = extent / fill;
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = null;

            var prev = RenderTexture.active;
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false) { name = model.name + " icon" };
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply(false, true);
            RenderTexture.active = prev;
            made.Add(tex);
            model.SetActive(false);   // out of the next picture this frame already
            Object.Destroy(model);
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            made.Add(sprite);
            return sprite;
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform c in t) SetLayer(c);
        }

        public void Dispose()
        {
            foreach (var o in made) if (o != null) Object.Destroy(o);
            if (stage != null) Object.Destroy(stage.gameObject);
        }
    }
}
