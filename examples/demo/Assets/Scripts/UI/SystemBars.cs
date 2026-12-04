using UnityEngine;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI
{
    /// <summary>
    /// Draws the app edge-to-edge behind transparent system bars and reports their insets in
    /// screen pixels, so the status bar spacer and list padding can fill the space behind them.
    /// </summary>
    public static class SystemBars
    {
        private static volatile int _topInset = -1;
        private static volatile int _bottomInset = -1;
        private static volatile int _pointerOffsetY;

        /// <summary>
        /// Top and bottom insets in screen pixels. Falls back to <see cref="Screen.safeArea"/>
        /// off Android or before the first layout pass.
        /// </summary>
        public static (float top, float bottom) Insets
        {
            get
            {
                if (_topInset >= 0 && _bottomInset >= 0)
                    return (_topInset, _bottomInset);
                var safe = Screen.safeArea;
                return (Screen.height - safe.yMax, safe.yMin);
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private const int ContentViewId = 0x01020002;
        private static bool _enabled;
        private static int _sdkInt;
        private static InsetCanceller _insetCanceller;

        public static void EnableEdgeToEdge(PanelSettings panelSettings)
        {
            Screen.fullScreen = false;
            // Unity still offsets pointer positions by the root padding cancelled below.
            panelSettings.SetScreenToPanelSpaceFunction(p => new Vector2(p.x, p.y + _pointerOffsetY));
            if (_enabled)
                return;
            _enabled = true;

            try
            {
                _sdkInt = new AndroidJavaClass("android.os.Build$VERSION").GetStatic<int>("SDK_INT");
                var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>(
                    "currentActivity"
                );
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() => Configure(activity)));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"SystemBars: edge-to-edge setup failed: {e.Message}");
            }
        }

        private static void Configure(AndroidJavaObject activity)
        {
            const int FlagFullscreen = 0x400;
            const int FlagTranslucentStatus = 0x04000000;
            const int FlagTranslucentNavigation = 0x08000000;
            const int FlagDrawsSystemBarBackgrounds = unchecked((int)0x80000000);

            var window = activity.Call<AndroidJavaObject>("getWindow");
            window.Call("clearFlags", FlagFullscreen | FlagTranslucentStatus | FlagTranslucentNavigation);
            window.Call("addFlags", FlagDrawsSystemBarBackgrounds);
            window.Call("setStatusBarColor", 0);
            window.Call("setNavigationBarColor", 0);
            if (_sdkInt >= 29)
                window.Call("setNavigationBarContrastEnforced", false);

            if (_sdkInt >= 30)
            {
                const int AppearanceLightStatusBars = 0x08;
                const int AppearanceLightNavigationBars = 0x10;
                window.Call("setDecorFitsSystemWindows", false);
                window
                    .Call<AndroidJavaObject>("getInsetsController")
                    ?.Call(
                        "setSystemBarsAppearance",
                        AppearanceLightNavigationBars,
                        AppearanceLightNavigationBars | AppearanceLightStatusBars
                    );
            }
            else
            {
                const int LayoutStable = 0x100;
                const int LayoutHideNavigation = 0x200;
                const int LayoutFullscreen = 0x400;
                const int LightNavigationBar = 0x10;
                window
                    .Call<AndroidJavaObject>("getDecorView")
                    .Call(
                        "setSystemUiVisibility",
                        LayoutStable
                            | LayoutHideNavigation
                            | LayoutFullscreen
                            | (_sdkInt >= 26 ? LightNavigationBar : 0)
                    );
            }

            // Unity pads its root view by the system bar insets on every layout pass, which
            // letterboxes the render surface. Negative margins on its child cancel the padding.
            var unityView = activity
                .Call<AndroidJavaObject>("findViewById", ContentViewId)
                ?.Call<AndroidJavaObject>("getChildAt", 0);
            if (unityView == null)
                return;
            _insetCanceller = new InsetCanceller();
            unityView.Call("addOnLayoutChangeListener", _insetCanceller);
            _insetCanceller.Apply(unityView);
        }

        private class InsetCanceller : AndroidJavaProxy
        {
            public InsetCanceller()
                : base("android.view.View$OnLayoutChangeListener") { }

            // Signature must match View.OnLayoutChangeListener.
            public void onLayoutChange(
                AndroidJavaObject view,
                int left,
                int top,
                int right,
                int bottom,
                int oldLeft,
                int oldTop,
                int oldRight,
                int oldBottom
            ) => Apply(view);

            public void Apply(AndroidJavaObject view)
            {
                ReadInsets(view);
                var child = view.Call<AndroidJavaObject>("getChildAt", 0);
                var lp = child?.Call<AndroidJavaObject>("getLayoutParams");
                if (lp == null)
                    return;

                int left = -view.Call<int>("getPaddingLeft");
                int top = -view.Call<int>("getPaddingTop");
                _pointerOffsetY = -top;
                int right = -view.Call<int>("getPaddingRight");
                int bottom = -view.Call<int>("getPaddingBottom");
                if (
                    lp.Get<int>("leftMargin") == left
                    && lp.Get<int>("topMargin") == top
                    && lp.Get<int>("rightMargin") == right
                    && lp.Get<int>("bottomMargin") == bottom
                )
                    return;

                // Changing layout params mid-layout is dropped, so apply on the next frame.
                view.Call<bool>(
                    "post",
                    new AndroidJavaRunnable(() =>
                    {
                        lp.Call("setMargins", left, top, right, bottom);
                        child.Call("setLayoutParams", lp);
                    })
                );
            }

            private static void ReadInsets(AndroidJavaObject view)
            {
                var insets = view.Call<AndroidJavaObject>("getRootWindowInsets");
                if (insets == null)
                    return;
                if (_sdkInt >= 30)
                {
                    int systemBars = new AndroidJavaClass("android.view.WindowInsets$Type").CallStatic<int>(
                        "systemBars"
                    );
                    var bars = insets.Call<AndroidJavaObject>("getInsets", systemBars);
                    _topInset = bars.Get<int>("top");
                    _bottomInset = bars.Get<int>("bottom");
                }
                else
                {
                    // Stable insets exclude the keyboard, matching Type.systemBars() above.
                    _topInset = insets.Call<int>("getStableInsetTop");
                    _bottomInset = insets.Call<int>("getStableInsetBottom");
                }
            }
        }
#else
        public static void EnableEdgeToEdge(PanelSettings panelSettings) { }
#endif
    }
}
