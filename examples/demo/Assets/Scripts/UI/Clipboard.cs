using UnityEngine;

namespace OneSignalDemo.UI
{
    public static class Clipboard
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static int? _androidSdkInt;
#endif

        public static void Copy(string value, string label)
        {
            if (string.IsNullOrEmpty(value))
                return;

            GUIUtility.systemCopyBuffer = value;
            // Android 13+ previews clipboard writes itself; a toast would overlap it.
            if (!OsConfirmsCopy())
                DemoToast.Show($"Copied {label}");
        }

        private static bool OsConfirmsCopy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            _androidSdkInt ??= new AndroidJavaClass("android.os.Build$VERSION").GetStatic<int>(
                "SDK_INT"
            );
            return _androidSdkInt >= 33;
#else
            return false;
#endif
        }
    }
}
