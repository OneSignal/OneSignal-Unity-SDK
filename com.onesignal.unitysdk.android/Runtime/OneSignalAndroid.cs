/*
 * Modified MIT License
 *
 * Copyright 2023 OneSignal
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * 1. The above copyright notice and this permission notice shall be included in
 * all copies or substantial portions of the Software.
 *
 * 2. All copies of substantial portions of the Software may only be used in connection
 * with services provided by OneSignal.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
 * THE SOFTWARE.
 */

using System.Collections.Generic;
using System.Linq;
using OneSignalSDK.Android.Debug;
using OneSignalSDK.Android.InAppMessages;
using OneSignalSDK.Android.LiveActivities;
using OneSignalSDK.Android.Location;
using OneSignalSDK.Android.Notifications;
using OneSignalSDK.Android.Session;
using OneSignalSDK.Android.User;
using OneSignalSDK.Debug;
using OneSignalSDK.Debug.Utilities;
using OneSignalSDK.InAppMessages;
using OneSignalSDK.LiveActivities;
using OneSignalSDK.Location;
using OneSignalSDK.Notifications;
using OneSignalSDK.Session;
using OneSignalSDK.User;
using UnityEngine;

namespace OneSignalSDK.Android
{
    public sealed partial class OneSignalAndroid : OneSignalPlatform
    {
        private const string SDKPackage = "com.onesignal";
        private const string SDKClassName = "OneSignal";
        private const string QualifiedSDKClass = SDKPackage + "." + SDKClassName;

        private readonly AndroidJavaClass _sdkClass = new AndroidJavaClass(QualifiedSDKClass);

        private readonly AndroidJavaClass _sdkWrapperClass = new AndroidJavaClass(
            SDKPackage + ".common.OneSignalWrapper"
        );

        private static OneSignalAndroid _instance;

        private AndroidUserManager _user;
        private AndroidSessionManager _session;
        private AndroidNotificationsManager _notifications;
        private AndroidLocationManager _location;
        private AndroidInAppMessagesManager _inAppMessages;
        private AndroidDebugManager _debug;
        private AndroidLiveActivitiesManager _liveActivities;

        /// <summary>
        /// Used to provide a reference for the global callbacks
        /// </summary>
        public OneSignalAndroid()
        {
            if (_instance != null)
            {
                SDKDebug.Error("Additional instance of OneSignalAndroid created.");
                return;
            }

            _instance = this;
            _debug = new AndroidDebugManager(_sdkClass);
        }

        public override IUserManager User
        {
            get => _user;
        }

        public override ISessionManager Session
        {
            get => _session;
        }

        public override INotificationsManager Notifications
        {
            get => _notifications;
        }

        public override ILocationManager Location
        {
            get => _location;
        }

        public override IInAppMessagesManager InAppMessages
        {
            get => _inAppMessages;
        }

        public override IDebugManager Debug
        {
            get => _debug;
        }

        public override ILiveActivitiesManager LiveActivities
        {
            get => _liveActivities;
        }

        public override bool ConsentGiven
        {
            set => _sdkClass.CallStatic("setConsentGiven", value);
        }

        public override bool ConsentRequired
        {
            set => _sdkClass.CallStatic("setConsentRequired", value);
        }

        public override void Initialize(string appId)
        {
            var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");

            _enableHardwareAcceleration(activity);

            _sdkWrapperClass.CallStatic("setSdkType", "unity");
            _sdkWrapperClass.CallStatic("setSdkVersion", VersionHeader);

            _sdkClass.CallStatic("initWithContext", activity, appId);

            if (_inAppMessages == null)
            {
                _inAppMessages = new AndroidInAppMessagesManager(_sdkClass);
                _inAppMessages.Initialize();
            }

            if (_notifications == null)
            {
                _notifications = new AndroidNotificationsManager(_sdkClass);
                _notifications.Initialize();
            }

            if (_user == null)
            {
                _user = new AndroidUserManager(_sdkClass);
                _user.Initialize();
            }
            _user.RegisterJwtInvalidatedListener();

            if (_location == null)
            {
                _location = new AndroidLocationManager(_sdkClass);
            }

            if (_session == null)
            {
                _session = new AndroidSessionManager(_sdkClass);
            }

            if (_liveActivities == null)
            {
                _liveActivities = new AndroidLiveActivitiesManager();
            }

            // With no appId, native may use a cached id, so there is nothing to publish.
            if (!string.IsNullOrEmpty(appId))
            {
                _completedInit(appId);
            }
        }

        /// <summary>
        /// Unity sets android:hardwareAccelerated="false" on its Activity which
        /// prevents WebView transparent backgrounds from rendering. The native SDK
        /// displays in-app messages via a PopupWindow whose window inherits this
        /// setting, causing the IAM to render with an opaque white background.
        /// Enabling the flag at the window level restores transparency without
        /// affecting Unity's own GL/Vulkan rendering surface.
        /// </summary>
        private static void _enableHardwareAcceleration(AndroidJavaObject activity)
        {
            activity.Call(
                "runOnUiThread",
                new AndroidJavaRunnable(() =>
                {
                    const int FLAG_HARDWARE_ACCELERATED = 0x01000000;
                    using var window = activity.Call<AndroidJavaObject>("getWindow");
                    window.Call("setFlags", FLAG_HARDWARE_ACCELERATED, FLAG_HARDWARE_ACCELERATED);
                })
            );
        }

        public override void Login(string externalId, string jwtBearerToken = null)
        {
            var usable = !InputGuard.IsUnusableJwtArgument(jwtBearerToken);
            _sdkClass.CallStatic("login", externalId, usable ? jwtBearerToken : null);
            if (usable && !string.IsNullOrEmpty(externalId))
                _user?.JwtAnswered(externalId);
        }

        public override void UpdateUserJwt(string externalId, string token)
        {
            if (
                InputGuard.IsInvalidJwtArgument(externalId, "updateUserJwt: externalId")
                || InputGuard.IsInvalidJwtArgument(token, "updateUserJwt: token")
            )
                return;
            try
            {
                _sdkClass.CallStatic("updateUserJwt", externalId, token);
            }
            catch (AndroidJavaException e)
            {
                // Native throws before init has started or after it failed. The held invalidation
                // stays so it is asked again.
                SDKDebug.Error("updateUserJwt failed: " + e.Message);
                return;
            }
            _user?.JwtAnswered(externalId);
        }

        public override void Logout()
        {
            _sdkClass.CallStatic("logout");
        }
    }
}
