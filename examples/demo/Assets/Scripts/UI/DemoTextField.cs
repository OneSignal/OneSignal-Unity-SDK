using UnityEngine;
using UnityEngine.UIElements;

namespace OneSignalDemo.UI
{
    public class DemoTextField : TextField
    {
        public DemoTextField()
        {
            autoCorrection = false;
#if UNITY_ANDROID
            // Hides the native input box Unity shows at the bottom of the screen while editing.
            textEdition.hideMobileInput = true;
#elif UNITY_IOS
            // Unity has no auto-capitalization setting; on iOS it's off only for the URL, email
            // and search keyboards, and search is the one that keeps a full-size space bar.
            keyboardType = TouchScreenKeyboardType.Search;
#endif
        }
    }
}
