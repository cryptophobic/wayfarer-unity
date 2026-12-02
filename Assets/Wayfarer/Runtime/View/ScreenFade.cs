using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wayfarer.View
{
    /// A fade to dark pine and back, over everything, between the world and a battle: Out darkens
    /// the screen (with a title in gold, "Засідка!"), runs what comes next once it is dark, and the
    /// screen stays dark until In. It lives apart from both scenes (DontDestroyOnLoad), so switching
    /// the world off or loading the Battle scene never takes it away. Unscaled time.
    public sealed class ScreenFade : MonoBehaviour
    {
        static ScreenFade instance;
        Image veil;
        TextMeshProUGUI title;
        Coroutine running;

        static ScreenFade Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("Screen Fade", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            instance = go.AddComponent<ScreenFade>();
            var v = new GameObject("Veil", typeof(RectTransform), typeof(Image));
            v.transform.SetParent(go.transform, false);
            UiKit.Fill((RectTransform)v.transform, Vector4.zero);
            instance.veil = v.GetComponent<Image>();
            instance.veil.color = new Color(0.03f, 0.05f, 0.04f, 0f);
            instance.veil.raycastTarget = true;   // while dark nothing can be clicked
            instance.title = UiKit.Text(go.transform, "Title", 96, UiKit.Gold, TextAlignmentOptions.Center, bold: true);
            UiKit.Fill(instance.title.rectTransform, Vector4.zero);
            instance.title.outlineWidth = 0.18f;
            instance.SetAlpha(0f);
            return instance;
        }

        /// Darken over `seconds` (showing `text`, may be null), then run `then`.
        public static void Out(float seconds, string text, Action then)
        {
            var f = Get();
            f.title.text = text ?? "";
            f.Run(f.Fade(1f, seconds, then));
        }

        /// Lighten over `seconds`.
        public static void In(float seconds)
        {
            if (instance == null) return;
            instance.Run(instance.Fade(0f, seconds, null));
        }

        void Run(IEnumerator e)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(e);
        }

        IEnumerator Fade(float to, float seconds, Action then)
        {
            float from = veil.color.a;
            gameObject.SetActive(true);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            SetAlpha(to);
            running = null;
            then?.Invoke();
        }

        void SetAlpha(float a)
        {
            veil.color = new Color(veil.color.r, veil.color.g, veil.color.b, a);
            title.alpha = a;
            veil.raycastTarget = a > 0.01f;
        }
    }
}
