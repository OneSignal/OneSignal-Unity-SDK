using System;
using System.Collections.Generic;
using OneSignalSDK.Debug.Utilities;

namespace OneSignalSDK.User.Internal
{
    // One native listener per handler, a combined delegate's included, so native replays its
    // pending asks to each handler as it is added and a throwing handler can't stop the others.
    // Native calls are made under the lock so a -= can't run between registering and recording a
    // listener; native callbacks only post, so they never wait on it.
    internal sealed class UserJwtInvalidatedListeners<TListener>
    {
        private sealed class Entry
        {
            public readonly EventHandler<UserJwtInvalidatedEventArgs> Handler;
            public readonly TListener Listener;

            public Entry(EventHandler<UserJwtInvalidatedEventArgs> handler, TListener listener)
            {
                Handler = handler;
                Listener = listener;
            }
        }

        private readonly object _lock = new object();
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Func<EventHandler<UserJwtInvalidatedEventArgs>, TListener> _create;
        private readonly Action<TListener> _register;
        private readonly Action<TListener> _unregister;

        public UserJwtInvalidatedListeners(
            Func<EventHandler<UserJwtInvalidatedEventArgs>, TListener> create,
            Action<TListener> register,
            Action<TListener> unregister
        )
        {
            _create = create;
            _register = register;
            _unregister = unregister;
        }

        public void Add(EventHandler<UserJwtInvalidatedEventArgs> handler)
        {
            if (handler == null)
                return;
            lock (_lock)
            {
                foreach (
                    EventHandler<UserJwtInvalidatedEventArgs> single in handler.GetInvocationList()
                )
                {
                    var listener = _create(single);
                    _entries.Add(new Entry(single, listener));
                    _register(listener);
                }
            }
        }

        // Like a C# event's -=: removes the last run of listeners matching the handler's
        // invocation list, and nothing if there is no such run.
        public void Remove(EventHandler<UserJwtInvalidatedEventArgs> handler)
        {
            if (handler == null)
                return;
            var removed = handler.GetInvocationList();
            lock (_lock)
            {
                for (var start = _entries.Count - removed.Length; start >= 0; start--)
                {
                    if (!Matches(start, removed))
                        continue;
                    var run = _entries.GetRange(start, removed.Length);
                    _entries.RemoveRange(start, removed.Length);
                    foreach (var entry in run)
                        _unregister(entry.Listener);
                    return;
                }
            }
        }

        // Runs on the main thread, so skips a listener removed while its delivery was being posted.
        public void Deliver(TListener listener, object sender, string externalId)
        {
            EventHandler<UserJwtInvalidatedEventArgs> handler = null;
            lock (_lock)
            {
                foreach (var entry in _entries)
                {
                    if (EqualityComparer<TListener>.Default.Equals(entry.Listener, listener))
                    {
                        handler = entry.Handler;
                        break;
                    }
                }
            }
            if (handler == null)
                return;
            try
            {
                handler(sender, new UserJwtInvalidatedEventArgs(externalId));
            }
            catch (Exception e)
            {
                SDKDebug.Error("UserJwtInvalidated handler threw: " + e);
            }
        }

        private bool Matches(int start, Delegate[] removed)
        {
            for (var i = 0; i < removed.Length; i++)
            {
                if (!_entries[start + i].Handler.Equals(removed[i]))
                    return false;
            }
            return true;
        }
    }
}
