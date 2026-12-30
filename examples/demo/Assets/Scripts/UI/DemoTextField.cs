using UnityEngine.UIElements;

namespace OneSignalDemo.UI
{
    public class DemoTextField : TextField
    {
        public DemoTextField()
        {
#if UNITY_ANDROID
            // Hides the native input box Unity shows at the bottom of the screen while editing.
            textEdition.hideMobileInput = true;
#endif
        }
    }
}
