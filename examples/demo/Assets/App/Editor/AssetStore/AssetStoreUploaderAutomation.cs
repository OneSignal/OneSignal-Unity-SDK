using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace App.Editor.AssetStore
{
    /// <summary>
    /// Opens the Asset Store Uploader from com.unity.upm-publishing-tools and logs in with the Unity Hub account.
    /// The tool's types are internal, so they are reached by name and reflection.
    /// </summary>
    public static class AssetStoreUploaderAutomation
    {
        private const string LogPrefix = "[AssetStoreUploader]";
        private const string UploaderMenuPath = "Tools/Asset Store/Uploader";
        private const string UploaderWindowType = "AssetStore.Uploader.UploaderWindow";
        private const string LoginViewType = "LoginView";
        private const string LoginButtonName = "LoginButtonCloud";
        private const string LoginMethodName = "LoginWithCloudToken";
        private const double TimeoutSeconds = 180;

        // The login view is briefly enabled before the tool starts restoring a saved session.
        private const double LoginReadySeconds = 2;

        private static double _deadline;
        private static double _loginReadySince = -1;
        private static bool _loginRequested;

        [MenuItem("OneSignal/Asset Store/Open Uploader and Log In")]
        public static void OpenUploaderAndLogIn()
        {
            if (!EditorApplication.ExecuteMenuItem(UploaderMenuPath))
            {
                Debug.LogError($"{LogPrefix} Menu '{UploaderMenuPath}' not found. Is com.unity.upm-publishing-tools installed?");
                return;
            }

            _deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            _loginReadySince = -1;
            _loginRequested = false;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup > _deadline)
            {
                Finish($"Timed out after {TimeoutSeconds}s waiting for the Uploader to log in.", isError: true);
                return;
            }

            var window = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .FirstOrDefault(w => w.GetType().FullName == UploaderWindowType);
            var loginView = window?.rootVisualElement
                .Query<VisualElement>()
                .Where(e => e.GetType().Name == LoginViewType)
                .First();
            if (loginView == null)
                return;

            if (loginView.resolvedStyle.display == DisplayStyle.None)
            {
                Finish("Logged in.", isError: false);
                return;
            }

            if (_loginRequested)
                return;

            var button = loginView.Q<Button>(LoginButtonName);
            if (button == null || !button.enabledInHierarchy)
            {
                _loginReadySince = -1;
                return;
            }

            if (_loginReadySince < 0)
                _loginReadySince = EditorApplication.timeSinceStartup;
            if (EditorApplication.timeSinceStartup - _loginReadySince < LoginReadySeconds)
                return;

            var login = loginView.GetType().GetMethod(LoginMethodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (login == null)
            {
                Finish($"{LoginViewType}.{LoginMethodName} not found; the publishing tools version may have changed.", isError: true);
                return;
            }

            Debug.Log($"{LogPrefix} Clicking '{button.Q<Label>()?.text ?? button.text}'.");
            _loginRequested = true;
            login.Invoke(loginView, null);
        }

        private static void Finish(string message, bool isError)
        {
            EditorApplication.update -= Poll;
            if (isError)
                Debug.LogError($"{LogPrefix} {message}");
            else
                Debug.Log($"{LogPrefix} {message}");
        }
    }
}
