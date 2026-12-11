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

using System;
using System.Collections.Generic;
using OneSignalSDK;
using OneSignalSDK.Android.User.Models;
using OneSignalSDK.Android.Utilities;
using OneSignalSDK.User;
using OneSignalSDK.User.Internal;
using OneSignalSDK.User.Models;
using UnityEngine;

namespace OneSignalSDK.Android.User
{
    internal sealed class AndroidUserManager : IUserManager
    {
        private readonly AndroidJavaClass _sdkClass;
        private readonly AndroidJavaObject _user;
        private AndroidPushSubscription _pushSubscription;
        public event EventHandler<UserStateChangedEventArgs> Changed;

        private readonly object _jwtLock = new object();
        private readonly Dictionary<string, UserJwtInvalidatedEventArgs> _pendingJwtInvalidations =
            new Dictionary<string, UserJwtInvalidatedEventArgs>();
        private EventHandler<UserJwtInvalidatedEventArgs> _jwtInvalidated;

        public AndroidUserManager(AndroidJavaClass sdkClass)
        {
            _sdkClass = sdkClass;
            _user = sdkClass.CallStatic<AndroidJavaObject>("getUser");
            _pushSubscription = new AndroidPushSubscription(_user);
        }

        public event EventHandler<UserJwtInvalidatedEventArgs> UserJwtInvalidated
        {
            add
            {
                if (value == null)
                    return;
                List<UserJwtInvalidatedEventArgs> pending;
                lock (_jwtLock)
                {
                    _jwtInvalidated += value;
                    pending = new List<UserJwtInvalidatedEventArgs>(
                        _pendingJwtInvalidations.Values
                    );
                    _pendingJwtInvalidations.Clear();
                }
                foreach (var args in pending)
                    UnityMainThreadDispatch.Post(state => value(this, args));
            }
            remove
            {
                lock (_jwtLock)
                {
                    _jwtInvalidated -= value;
                }
            }
        }

        // A replaced token no longer has a pending invalidation to deliver.
        internal void ClearPendingJwtInvalidation(string externalId)
        {
            lock (_jwtLock)
            {
                _pendingJwtInvalidations.Remove(externalId);
            }
        }

        private void _onJwtInvalidated(string externalId)
        {
            var args = new UserJwtInvalidatedEventArgs(externalId);
            EventHandler<UserJwtInvalidatedEventArgs> handler;
            lock (_jwtLock)
            {
                handler = _jwtInvalidated;
                if (handler == null)
                {
                    _pendingJwtInvalidations[externalId] = args;
                    return;
                }
            }
            UnityMainThreadDispatch.Post(state => handler(this, args));
        }

        public string OneSignalId
        {
            get
            {
                string id = _user.Call<string>("getOnesignalId");
                return string.IsNullOrEmpty(id) ? null : id;
            }
        }

        public string ExternalId
        {
            get
            {
                string id = _user.Call<string>("getExternalId");
                return string.IsNullOrEmpty(id) ? null : id;
            }
        }

        public IPushSubscription PushSubscription
        {
            get => _pushSubscription;
        }

        public string Language
        {
            set
            {
                // Empty string is the reset to the device language. Null is not.
                if (InputGuard.IsNull(value, "setLanguage: language"))
                    return;
                _user.Call("setLanguage", value);
            }
        }

        public Dictionary<string, string> GetTags()
        {
            AndroidJavaObject obj = _user.Call<AndroidJavaObject>("getTags");
            return obj.MapToDictionary();
        }

        public void AddTag(string key, string value)
        {
            if (
                InputGuard.IsMissing(key, "addTag: key")
                || InputGuard.IsNull(value, "addTag: value")
            )
                return;
            _user.Call("addTag", key, value);
        }

        public void AddTags(Dictionary<string, string> tags)
        {
            if (InputGuard.HasMissingEntries(tags, "addTags", true))
                return;
            _user.Call("addTags", tags.ToMap());
        }

        public void RemoveTag(string key)
        {
            if (InputGuard.IsMissing(key, "removeTag: key"))
                return;
            _user.Call("removeTag", key);
        }

        public void RemoveTags(params string[] keys)
        {
            if (InputGuard.IsMissingAny(keys, "removeTags: key"))
                return;
            _user.Call("removeTags", keys.ToArrayList());
        }

        public void AddAlias(string label, string id)
        {
            if (
                InputGuard.IsMissing(label, "addAlias: label")
                || InputGuard.IsMissing(id, "addAlias: id")
            )
                return;
            _user.Call("addAlias", label, id);
        }

        public void AddAliases(Dictionary<string, string> aliases)
        {
            if (InputGuard.HasMissingEntries(aliases, "addAliases", false))
                return;
            _user.Call("addAliases", aliases.ToMap());
        }

        public void RemoveAlias(string label)
        {
            if (InputGuard.IsMissing(label, "removeAlias: label"))
                return;
            _user.Call("removeAlias", label);
        }

        public void RemoveAliases(params string[] labels)
        {
            if (InputGuard.IsMissingAny(labels, "removeAliases: label"))
                return;
            _user.Call("removeAliases", labels.ToArrayList());
        }

        public void AddEmail(string email)
        {
            if (InputGuard.IsMissing(email, "addEmail: email"))
                return;
            _user.Call("addEmail", email);
        }

        public void RemoveEmail(string email)
        {
            if (InputGuard.IsMissing(email, "removeEmail: email"))
                return;
            _user.Call("removeEmail", email);
        }

        public void AddSms(string sms)
        {
            if (InputGuard.IsMissing(sms, "addSms: sms"))
                return;
            _user.Call("addSms", sms);
        }

        public void RemoveSms(string sms)
        {
            if (InputGuard.IsMissing(sms, "removeSms: sms"))
                return;
            _user.Call("removeSms", sms);
        }

        public void TrackEvent(string name, Dictionary<string, object> properties = null)
        {
            if (InputGuard.IsMissing(name, "trackEvent: name"))
                return;
            _user.Call("trackEvent", name, InputGuard.ReplaceNonFiniteNumbers(properties)?.ToMap());
        }

        public void Initialize()
        {
            _user.Call("addObserver", new InternalUserChangedHandler(this));
            _pushSubscription.Initialize();

            // Native Android doesn't replay, so register now and hold events until a handler subscribes.
            _sdkClass.CallStatic(
                "addUserJwtInvalidatedListener",
                new InternalJwtInvalidatedListener(this)
            );
        }

        private sealed class InternalJwtInvalidatedListener : OneSignalAndroidJavaProxy
        {
            private AndroidUserManager _parent;

            public InternalJwtInvalidatedListener(AndroidUserManager userManager)
                : base("IUserJwtInvalidatedListener")
            {
                _parent = userManager;
            }

            /// <param name="jwtEvent">UserJwtInvalidatedEvent</param>
            public void onUserJwtInvalidated(AndroidJavaObject jwtEvent)
            {
                _parent._onJwtInvalidated(jwtEvent.Call<string>("getExternalId"));
            }
        }

        private sealed class InternalUserChangedHandler : OneSignalAndroidJavaProxy
        {
            private AndroidUserManager _parent;

            public InternalUserChangedHandler(AndroidUserManager userManager)
                : base("user.state.IUserStateObserver")
            {
                _parent = userManager;
            }

            /// <param name="state">UserChangedState</param>
            public void onUserStateChange(AndroidJavaObject state)
            {
                var currentJO = state.Call<AndroidJavaObject>("getCurrent");
                var current = currentJO.ToSerializable<UserState>();

                UserChangedState userChangedState = new UserChangedState(current);
                UserStateChangedEventArgs args = new UserStateChangedEventArgs(userChangedState);

                EventHandler<UserStateChangedEventArgs> handler = _parent.Changed;
                if (handler != null)
                {
                    UnityMainThreadDispatch.Post(state => handler(_parent, args));
                }
            }
        }
    }
}
