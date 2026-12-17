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
using System.Runtime.InteropServices;
using OneSignalSDK;
using OneSignalSDK.Debug.Utilities;
using OneSignalSDK.iOS.User.Models;
using OneSignalSDK.User;
using OneSignalSDK.User.Internal;
using OneSignalSDK.User.Models;
using UnityEngine;

namespace OneSignalSDK.iOS.User
{
    internal sealed class iOSUserManager : IUserManager
    {
        [DllImport("__Internal")]
        private static extern string _oneSignalUserGetOneSignalId();

        [DllImport("__Internal")]
        private static extern string _oneSignalUserGetExternalId();

        [DllImport("__Internal")]
        private static extern void _oneSignalUserSetLanguage(string languageCode);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddAlias(string aliasLabel, string aliasId);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddAliases(string aliasesJson);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserRemoveAlias(string aliasLabel);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserRemoveAliases(string aliasesJson);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddEmail(string email);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserRemoveEmail(string email);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddSms(string smsNumber);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserRemoveSms(string smsNumber);

        [DllImport("__Internal")]
        private static extern string _oneSignalUserGetTags();

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddTag(string key, string value);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddTags(string tagsJson);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserRemoveTag(string key);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserRemoveTags(string tagsJson);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddStateChangedCallback(
            UserStateListenerDelegate callback
        );

        [DllImport("__Internal")]
        private static extern void _oneSignalUserTrackEvent(string name, string propertiesJson);

        [DllImport("__Internal")]
        private static extern void _oneSignalUserAddJwtInvalidatedListener(
            int listenerId,
            UserJwtInvalidatedDelegate callback
        );

        [DllImport("__Internal")]
        private static extern void _oneSignalUserRemoveJwtInvalidatedListener(int listenerId);

        public delegate void UserStateListenerDelegate(string current);

        public delegate void UserJwtInvalidatedDelegate(int listenerId, string externalId);

        public event EventHandler<UserStateChangedEventArgs> Changed;

        // One native listener per handler, a combined delegate's included, so a throwing handler
        // can't stop the others: native holds each ask until a token is stored (logout included)
        // and replays it to every listener added, so no hold is kept here. IDs only increase, so
        // their order is the order handlers were added.
        private static readonly Dictionary<
            int,
            EventHandler<UserJwtInvalidatedEventArgs>
        > _jwtHandlers = new Dictionary<int, EventHandler<UserJwtInvalidatedEventArgs>>();
        private static int _nextJwtListenerId;

        public event EventHandler<UserJwtInvalidatedEventArgs> UserJwtInvalidated
        {
            add
            {
                if (value == null)
                    return;
                var handlers = value.GetInvocationList();
                var listenerIds = new int[handlers.Length];
                lock (_jwtHandlers)
                {
                    for (var i = 0; i < handlers.Length; i++)
                    {
                        listenerIds[i] = ++_nextJwtListenerId;
                        _jwtHandlers[listenerIds[i]] =
                            (EventHandler<UserJwtInvalidatedEventArgs>)handlers[i];
                    }
                }
                foreach (var listenerId in listenerIds)
                {
                    _oneSignalUserAddJwtInvalidatedListener(listenerId, _onUserJwtInvalidated);
                    // A -= that ran before the native add above could not remove it.
                    bool removed;
                    lock (_jwtHandlers)
                    {
                        removed = !_jwtHandlers.ContainsKey(listenerId);
                    }
                    if (removed)
                        _oneSignalUserRemoveJwtInvalidatedListener(listenerId);
                }
            }
            remove
            {
                if (value == null)
                    return;
                var removed = FindLastJwtListenerRun(value.GetInvocationList());
                if (removed == null)
                    return;
                foreach (var listenerId in removed)
                    _oneSignalUserRemoveJwtInvalidatedListener(listenerId);
            }
        }

        // Like a C# event's -=: takes out the last run of listeners matching the handler's
        // invocation list, and nothing if there is no such run.
        private static List<int> FindLastJwtListenerRun(Delegate[] handlers)
        {
            lock (_jwtHandlers)
            {
                var listenerIds = new List<int>(_jwtHandlers.Keys);
                listenerIds.Sort();
                for (var start = listenerIds.Count - handlers.Length; start >= 0; start--)
                {
                    var matches = true;
                    for (var i = 0; i < handlers.Length && matches; i++)
                        matches = _jwtHandlers[listenerIds[start + i]].Equals(handlers[i]);
                    if (!matches)
                        continue;
                    var run = listenerIds.GetRange(start, handlers.Length);
                    foreach (var listenerId in run)
                        _jwtHandlers.Remove(listenerId);
                    return run;
                }
                return null;
            }
        }

        private iOSPushSubscription _pushSubscription;

        private static iOSUserManager _instance;

        public iOSUserManager()
        {
            _instance = this;
            _pushSubscription = new iOSPushSubscription();
        }

        public string OneSignalId
        {
            get => _oneSignalUserGetOneSignalId();
        }

        public string ExternalId
        {
            get => _oneSignalUserGetExternalId();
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
                _oneSignalUserSetLanguage(value);
            }
        }

        public Dictionary<string, string> GetTags()
        {
            Dictionary<string, object> raw =
                (Dictionary<string, object>)Json.Deserialize(_oneSignalUserGetTags());
            Dictionary<string, string> dict = new Dictionary<string, string>();
            foreach (KeyValuePair<string, object> kvp in raw)
                dict.Add(kvp.Key, kvp.Value.ToString());
            return dict;
        }

        public void AddTag(string key, string value)
        {
            if (
                InputGuard.IsMissing(key, "addTag: key")
                || InputGuard.IsNull(value, "addTag: value")
            )
                return;
            _oneSignalUserAddTag(key, value);
        }

        public void AddTags(Dictionary<string, string> tags)
        {
            if (InputGuard.HasMissingEntries(tags, "addTags", true))
                return;
            _oneSignalUserAddTags(Json.Serialize(tags));
        }

        public void RemoveTag(string key)
        {
            if (InputGuard.IsMissing(key, "removeTag: key"))
                return;
            _oneSignalUserRemoveTag(key);
        }

        public void RemoveTags(params string[] keys)
        {
            if (InputGuard.IsMissingAny(keys, "removeTags: key"))
                return;
            _oneSignalUserRemoveTags(Json.Serialize(keys));
        }

        public void AddAlias(string label, string id)
        {
            if (
                InputGuard.IsMissing(label, "addAlias: label")
                || InputGuard.IsMissing(id, "addAlias: id")
            )
                return;
            _oneSignalUserAddAlias(label, id);
        }

        public void AddAliases(Dictionary<string, string> aliases)
        {
            if (InputGuard.HasMissingEntries(aliases, "addAliases", false))
                return;
            _oneSignalUserAddAliases(Json.Serialize(aliases));
        }

        public void RemoveAlias(string label)
        {
            if (InputGuard.IsMissing(label, "removeAlias: label"))
                return;
            _oneSignalUserRemoveAlias(label);
        }

        public void RemoveAliases(params string[] labels)
        {
            if (InputGuard.IsMissingAny(labels, "removeAliases: label"))
                return;
            _oneSignalUserRemoveAliases(Json.Serialize(labels));
        }

        public void AddEmail(string email)
        {
            if (InputGuard.IsMissing(email, "addEmail: email"))
                return;
            _oneSignalUserAddEmail(email);
        }

        public void RemoveEmail(string email)
        {
            if (InputGuard.IsMissing(email, "removeEmail: email"))
                return;
            _oneSignalUserRemoveEmail(email);
        }

        public void AddSms(string sms)
        {
            if (InputGuard.IsMissing(sms, "addSms: sms"))
                return;
            _oneSignalUserAddSms(sms);
        }

        public void RemoveSms(string sms)
        {
            if (InputGuard.IsMissing(sms, "removeSms: sms"))
                return;
            _oneSignalUserRemoveSms(sms);
        }

        public void TrackEvent(string name, Dictionary<string, object> properties = null)
        {
            if (InputGuard.IsMissing(name, "trackEvent: name"))
                return;
            if (properties != null)
                _oneSignalUserTrackEvent(
                    name,
                    Json.Serialize(InputGuard.ReplaceNonFiniteNumbers(properties))
                );
            else
                _oneSignalUserTrackEvent(name, null);
        }

        public void Initialize()
        {
            _pushSubscription.Initialize();
            _oneSignalUserAddStateChangedCallback(_onUserStateChanged);
        }

        [AOT.MonoPInvokeCallback(typeof(UserJwtInvalidatedDelegate))]
        private static void _onUserJwtInvalidated(int listenerId, string externalId)
        {
            UnityMainThreadDispatch.Post(_ =>
            {
                EventHandler<UserJwtInvalidatedEventArgs> handler;
                lock (_jwtHandlers)
                {
                    // Native may already have queued a replay to a listener that was removed.
                    if (!_jwtHandlers.TryGetValue(listenerId, out handler))
                        return;
                }
                try
                {
                    handler(_instance, new UserJwtInvalidatedEventArgs(externalId));
                }
                catch (Exception e)
                {
                    SDKDebug.Error("UserJwtInvalidated handler threw: " + e);
                }
            });
        }

        [AOT.MonoPInvokeCallback(typeof(UserStateListenerDelegate))]
        private static void _onUserStateChanged(string current)
        {
            var curr = JsonUtility.FromJson<UserState>(current);

            UserChangedState userChangedState = new UserChangedState(curr);
            UserStateChangedEventArgs args = new UserStateChangedEventArgs(userChangedState);

            EventHandler<UserStateChangedEventArgs> handler = _instance.Changed;
            if (handler != null)
            {
                UnityMainThreadDispatch.Post(state => handler(_instance, args));
            }
        }
    }
}
