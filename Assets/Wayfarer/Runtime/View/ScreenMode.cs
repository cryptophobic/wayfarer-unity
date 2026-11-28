using UnityEngine;

namespace Wayfarer.View
{
    /// Full screen on and off. In a player that is the window (desktop; phones are always full
    /// screen). In the Editor the Game view is maximized instead, as Screen.fullScreen does nothing there.
    public static class ScreenMode
    {
        public static bool CanToggle => !Application.isMobilePlatform;

        public static void ToggleFullScreen()
        {
#if UNITY_EDITOR
            var gameViewType = System.Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameViewType == null) return;
            var views = Resources.FindObjectsOfTypeAll(gameViewType);
            if (views.Length == 0) return;
            var view = (UnityEditor.EditorWindow)views[0];
            view.maximized = !view.maximized;
#else
            if (!CanToggle) return;
            if (Screen.fullScreen)
                Screen.fullScreenMode = FullScreenMode.Windowed;
            else
            {
                var r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
            }
#endif
        }
    }
}
