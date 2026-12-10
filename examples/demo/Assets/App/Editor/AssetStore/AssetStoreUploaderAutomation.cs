using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace App.Editor.AssetStore
{
    /// <summary>
    /// Opens the Asset Store Uploader from com.unity.upm-publishing-tools, logs in with the Unity Hub account,
    /// refreshes the listings and expands the product draft.
    /// With -oneSignalUploadAll (or the Upload All menu item) it then clicks Upload All Packages.
    /// asset-store-upload.sh starts it in an editor that is already open by writing <see cref="RequestFile"/>.
    /// The tool's types are internal, so they are reached by name and reflection.
    /// </summary>
    [InitializeOnLoad]
    public static class AssetStoreUploaderAutomation
    {
        // Contains "log-in" or "upload-all". Temp is cleared when the editor quits, so a stale request can't fire later.
        private const string RequestFile = "Temp/OneSignalAssetStoreRequest";
        private const double RequestPollSeconds = 1;
        private const string LogPrefix = "[AssetStoreUploader]";
        private const string UploaderMenuPath = "Tools/Asset Store/Uploader";
        private const string UploaderWindowType = "AssetStore.Uploader.UploaderWindow";
        private const string LoginViewType = "LoginView";
        private const string LoginButtonName = "LoginButtonCloud";
        private const string LoginMethodName = "LoginWithCloudToken";
        private const string AccountToolbarType = "AccountToolbar";
        private const string RefreshButtonName = "RefreshButton";
        private const string RefreshMethodName = "Refresh";
        private const string ListingGroupLabelClass = "package-group-label";
        private const string ListingElementType = "ListingElement";
        private const string ProductName = "OneSignal Unity SDK";
        private const string WorkflowElementType = "UpmWorkflowElement";
        private const string UploadAllArgument = "-oneSignalUploadAll";
        private const double TimeoutSeconds = 180;
        private const double UploadTimeoutSeconds = 900;

        // The login view is briefly enabled before the tool starts restoring a saved session.
        private const double LoginReadySeconds = 2;

        // Gives the expanded draft time to load its packages and run the tool's manifest checks before uploading.
        private const double AfterExpandSeconds = 10;

        private enum Stage
        {
            LoggingIn,
            WaitingToRefresh,
            Refreshing,
            Expanding,
            CheckingPackages,
            Uploading,
        }

        private static double _deadline;
        private static double _loginReadySince = -1;
        private static bool _loginRequested;
        private static Stage _stage;
        private static bool _uploadAll;
        private static List<VisualElement> _uploadingPackages;
        private static double _nextRequestPoll;
        private static double _expandedAt;

        static AssetStoreUploaderAutomation()
        {
            EditorApplication.update += PollRequestFile;
        }

        private static void PollRequestFile()
        {
            if (EditorApplication.timeSinceStartup < _nextRequestPoll)
                return;
            _nextRequestPoll = EditorApplication.timeSinceStartup + RequestPollSeconds;

            if (!File.Exists(RequestFile))
                return;

            var request = File.ReadAllText(RequestFile).Trim();
            File.Delete(RequestFile);
            Debug.Log($"{LogPrefix} Received request '{request}'.");
            Start(uploadAll: request == "upload-all");
        }

        [MenuItem("OneSignal/Asset Store/Open Uploader and Log In")]
        public static void OpenUploaderAndLogIn()
        {
            Start(Environment.GetCommandLineArgs().Contains(UploadAllArgument));
        }

        [MenuItem("OneSignal/Asset Store/Open Uploader, Log In and Upload All")]
        public static void OpenUploaderAndUploadAll()
        {
            Start(uploadAll: true);
        }

        private static void Start(bool uploadAll)
        {
            if (!EditorApplication.ExecuteMenuItem(UploaderMenuPath))
            {
                Debug.LogError($"{LogPrefix} Menu '{UploaderMenuPath}' not found. Is com.unity.upm-publishing-tools installed?");
                return;
            }

            _deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            _loginReadySince = -1;
            _loginRequested = false;
            _stage = Stage.LoggingIn;
            _uploadAll = uploadAll;
            _uploadingPackages = null;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup > _deadline)
            {
                Finish($"Timed out at stage {_stage}.", isError: true);
                return;
            }

            var window = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .FirstOrDefault(w => w.GetType().FullName == UploaderWindowType);
            if (window == null)
                return;

            var root = window.rootVisualElement;
            switch (_stage)
            {
                case Stage.LoggingIn:
                    PollLogin(root);
                    break;
                case Stage.WaitingToRefresh:
                    PollRefreshReady(root);
                    break;
                case Stage.Refreshing:
                    PollRefreshDone(root);
                    break;
                case Stage.CheckingPackages:
                    PollCheckPackages(root);
                    break;
                case Stage.Uploading:
                    PollUploadDone();
                    break;
                case Stage.Expanding:
                    PollExpand(root);
                    break;
            }
        }

        private static void PollLogin(VisualElement root)
        {
            var loginView = FindByTypeName(root, LoginViewType);
            if (loginView == null)
                return;

            if (loginView.resolvedStyle.display == DisplayStyle.None)
            {
                Debug.Log($"{LogPrefix} Logged in.");
                _stage = Stage.WaitingToRefresh;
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

            if (!Invoke(loginView, LoginMethodName))
                return;

            Debug.Log($"{LogPrefix} Clicked '{button.Q<Label>()?.text ?? button.text}'.");
            _loginRequested = true;
        }

        // Login loads listings from the tool's cache, so a draft created since the last load is missing until a refresh.
        private static void PollRefreshReady(VisualElement root)
        {
            var toolbar = FindByTypeName(root, AccountToolbarType);
            var button = toolbar?.Q<Button>(RefreshButtonName);
            if (button == null || !button.enabledInHierarchy)
                return;

            if (!Invoke(toolbar, RefreshMethodName))
                return;

            Debug.Log($"{LogPrefix} Clicked 'Refresh'.");
            _stage = Stage.Refreshing;
        }

        private static void PollRefreshDone(VisualElement root)
        {
            var button = FindByTypeName(root, AccountToolbarType)?.Q<Button>(RefreshButtonName);
            if (button == null || !button.enabledInHierarchy)
                return;

            var groups = root.Query<Label>(className: ListingGroupLabelClass).ToList().Select(l => l.text);
            Debug.Log($"{LogPrefix} Listings refreshed: {string.Join(", ", groups)}.");
            _stage = Stage.Expanding;
        }

        private static void PollExpand(VisualElement root)
        {
            var draft = root.Query<VisualElement>().Where(IsProductDraft).First();
            if (draft == null)
            {
                Finish($"No '{ProductName}' draft. Create one in the Publisher Portal, then rerun.", isError: true);
                return;
            }

            if (!(GetField(draft, "_isSelected") is true) && !Invoke(draft, "Toggle"))
                return;

            if (!_uploadAll)
            {
                Finish($"Expanded '{ProductName}'.", isError: false);
                return;
            }

            Debug.Log($"{LogPrefix} Expanded '{ProductName}'. Waiting {AfterExpandSeconds}s before uploading.");
            _expandedAt = EditorApplication.timeSinceStartup;
            _stage = Stage.CheckingPackages;
        }

        // Upload All skips packages that are missing or fail the tool's manifest checks, so require every package to be ready.
        private static void PollCheckPackages(VisualElement root)
        {
            if (EditorApplication.timeSinceStartup - _expandedAt < AfterExpandSeconds)
                return;

            var workflowElement = FindByTypeName(root, WorkflowElementType);
            var packages = workflowElement == null ? null : GetField(workflowElement, "_packageElements") as IDictionary;
            if (packages == null || packages.Count == 0)
                return;

            var elements = packages.Values.Cast<VisualElement>().ToList();
            var names = elements.Select(e => ((Label)GetField(e, "_packageNameVersionLabel")).text).ToList();
            if (names.Any(n => !n.Contains("@")))
                return;

            var ready = (IList)GetField(workflowElement, "_packagesReadyForUpload");
            if (ready.Count != packages.Count)
            {
                var states = elements.Select(e => $"{((Label)GetField(e, "_packageNameVersionLabel")).text}: {((Label)GetField(e, "_packageRowLabel")).text}");
                Finish($"Not uploading; not every package is ready:\n{string.Join("\n", states)}", isError: true);
                return;
            }

            var versions = names.Select(n => n.Substring(n.IndexOf('@') + 1)).Distinct().ToList();
            if (versions.Count != 1)
            {
                Finish($"Not uploading; package versions differ: {string.Join(", ", names)}.", isError: true);
                return;
            }

            if (!Invoke(workflowElement, "UploadAllPackages"))
                return;

            Debug.Log($"{LogPrefix} Clicked 'Upload All Packages' for {string.Join(", ", names)}.");
            _uploadingPackages = elements;
            _deadline = EditorApplication.timeSinceStartup + UploadTimeoutSeconds;
            _stage = Stage.Uploading;
        }

        private static void PollUploadDone()
        {
            var finished = _uploadingPackages.All(e => ((Button)GetField(e, "_cancelUploadButton")).text == "Done");
            if (!finished)
                return;

            var results = _uploadingPackages.Select(e => (
                Name: ((Label)GetField(e, "_packageNameVersionLabel")).text,
                Success: ((VisualElement)GetField(e, "_uploadSuccessRowContainer")).resolvedStyle.display == DisplayStyle.Flex)).ToList();
            var failed = results.Any(r => !r.Success);
            var lines = results.Select(r => $"{r.Name}: {(r.Success ? "uploaded" : "failed (see errors above)")}");
            Finish($"Upload {(failed ? "failed" : "finished")}:\n{string.Join("\n", lines)}", isError: failed);
        }

        private static bool IsProductDraft(VisualElement element)
        {
            if (element.GetType().Name != ListingElementType)
                return false;

            var listing = GetField(element, "_listing");
            var type = listing?.GetType();
            return type != null
                && (bool)type.GetProperty("IsDraft").GetValue(listing)
                && (string)type.GetProperty("Name").GetValue(listing) == ProductName;
        }

        private static object GetField(object target, string fieldName)
        {
            return target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);
        }

        private static VisualElement FindByTypeName(VisualElement root, string typeName)
        {
            return root.Query<VisualElement>().Where(e => e.GetType().Name == typeName).First();
        }

        private static bool Invoke(VisualElement target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null)
            {
                Finish($"{target.GetType().Name}.{methodName} not found; the publishing tools version may have changed.", isError: true);
                return false;
            }

            method.Invoke(target, null);
            return true;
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
