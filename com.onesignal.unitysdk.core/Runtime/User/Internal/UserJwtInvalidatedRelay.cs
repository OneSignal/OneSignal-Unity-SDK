using System;
using System.Collections.Generic;
using OneSignalSDK.Debug.Utilities;

namespace OneSignalSDK.User.Internal
{
    // Android only: native never replays an invalidation, and a 401 can land before any handler is
    // attached. So each invalidated external ID is held until a token is stored for it, and replayed
    // to every newly added handler. iOS relies on native's own replay instead.
    //
    // The ID is held as soon as native reports it, and delivery is posted to the main thread and
    // skipped if the ID was answered meanwhile. Handlers run outside the lock: one that blocks until
    // another thread calls Login, UpdateUserJwt, += or -= would otherwise deadlock.
    internal sealed class UserJwtInvalidatedRelay
    {
        private readonly object _lock = new object();
        private readonly List<string> _held = new List<string>();

        // Posted but not yet delivered; that delivery also reaches handlers added meanwhile.
        private readonly HashSet<string> _undelivered = new HashSet<string>();
        private readonly object _sender;
        private readonly Action<Action> _post;
        private EventHandler<UserJwtInvalidatedEventArgs> _handlers;

        public UserJwtInvalidatedRelay(object sender, Action<Action> post)
        {
            _sender = sender;
            _post = post;
        }

        public void Add(EventHandler<UserJwtInvalidatedEventArgs> handler)
        {
            if (handler == null)
                return;
            string[] pending;
            lock (_lock)
            {
                _handlers += handler;
                pending = _held.FindAll(id => !_undelivered.Contains(id)).ToArray();
            }
            if (pending.Length == 0)
                return;
            _post(() =>
            {
                foreach (var externalId in pending)
                {
                    if (IsReplayable(externalId, handler))
                        Invoke(handler, externalId);
                }
            });
        }

        public void Remove(EventHandler<UserJwtInvalidatedEventArgs> handler)
        {
            if (handler == null)
                return;
            lock (_lock)
            {
                _handlers -= handler;
            }
        }

        // Called on the native callback thread.
        public void Invalidated(string externalId)
        {
            if (string.IsNullOrEmpty(externalId))
                return;
            lock (_lock)
            {
                if (!_held.Contains(externalId))
                    _held.Add(externalId);
                if (!_undelivered.Add(externalId))
                    return;
            }
            _post(() => Deliver(externalId));
        }

        public void Answered(string externalId)
        {
            lock (_lock)
            {
                _held.Remove(externalId);
            }
        }

        private void Deliver(string externalId)
        {
            EventHandler<UserJwtInvalidatedEventArgs> handlers;
            lock (_lock)
            {
                _undelivered.Remove(externalId);
                if (!_held.Contains(externalId))
                    return;
                handlers = _handlers;
            }
            if (handlers == null)
                return;
            // Every handler hears it, as native's own listeners do, even if one answers first.
            foreach (
                EventHandler<UserJwtInvalidatedEventArgs> handler in handlers.GetInvocationList()
            )
                Invoke(handler, externalId);
        }

        // Skips an ID answered or a handler removed since the replay was posted. An ID invalidated
        // again meanwhile has a delivery pending, which reaches this handler instead.
        private bool IsReplayable(
            string externalId,
            EventHandler<UserJwtInvalidatedEventArgs> handler
        )
        {
            lock (_lock)
            {
                return _held.Contains(externalId)
                    && !_undelivered.Contains(externalId)
                    && _handlers != null
                    && Array.IndexOf(_handlers.GetInvocationList(), handler) >= 0;
            }
        }

        // A throwing handler must not stop the others.
        private void Invoke(EventHandler<UserJwtInvalidatedEventArgs> handler, string externalId)
        {
            try
            {
                handler(_sender, new UserJwtInvalidatedEventArgs(externalId));
            }
            catch (Exception e)
            {
                SDKDebug.Error("UserJwtInvalidated handler threw: " + e);
            }
        }
    }
}
