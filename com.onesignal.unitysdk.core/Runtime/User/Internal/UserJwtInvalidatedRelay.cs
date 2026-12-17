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
    //
    // A replay is posted too, so it is stamped with the subscription it was made for and the
    // generation of the hold it read, like native's ask number. It runs only if both still match:
    // a re-added handler or a newer delivery of the same ID must not reach a handler twice.
    internal sealed class UserJwtInvalidatedRelay
    {
        private sealed class Subscription
        {
            public readonly EventHandler<UserJwtInvalidatedEventArgs> Handler;

            public Subscription(EventHandler<UserJwtInvalidatedEventArgs> handler)
            {
                Handler = handler;
            }
        }

        private readonly object _lock = new object();

        // Held IDs in the order they were first invalidated, and the generation of each hold.
        private readonly List<string> _held = new List<string>();
        private readonly Dictionary<string, long> _generations = new Dictionary<string, long>();
        private long _lastGeneration;

        // Posted but not yet delivered; that delivery also reaches handlers added meanwhile.
        private readonly HashSet<string> _undelivered = new HashSet<string>();
        private readonly List<Subscription> _subscriptions = new List<Subscription>();
        private readonly object _sender;
        private readonly Action<Action> _post;

        public UserJwtInvalidatedRelay(object sender, Action<Action> post)
        {
            _sender = sender;
            _post = post;
        }

        public void Add(EventHandler<UserJwtInvalidatedEventArgs> handler)
        {
            if (handler == null)
                return;
            var added = new List<Subscription>();
            var pending = new List<KeyValuePair<string, long>>();
            lock (_lock)
            {
                foreach (
                    EventHandler<UserJwtInvalidatedEventArgs> single in handler.GetInvocationList()
                )
                {
                    var subscription = new Subscription(single);
                    _subscriptions.Add(subscription);
                    added.Add(subscription);
                }
                foreach (var externalId in _held)
                {
                    if (!_undelivered.Contains(externalId))
                        pending.Add(
                            new KeyValuePair<string, long>(externalId, _generations[externalId])
                        );
                }
            }
            if (pending.Count == 0)
                return;
            _post(() =>
            {
                foreach (var hold in pending)
                {
                    foreach (var subscription in added)
                    {
                        if (IsReplayable(subscription, hold.Key, hold.Value))
                            Invoke(subscription.Handler, hold.Key);
                    }
                }
            });
        }

        // Like a C# event's -=: removes the last run of subscriptions matching the handler's
        // invocation list, and nothing if there is no such run.
        public void Remove(EventHandler<UserJwtInvalidatedEventArgs> handler)
        {
            if (handler == null)
                return;
            var removed = handler.GetInvocationList();
            lock (_lock)
            {
                for (var start = _subscriptions.Count - removed.Length; start >= 0; start--)
                {
                    if (Matches(start, removed))
                    {
                        _subscriptions.RemoveRange(start, removed.Length);
                        return;
                    }
                }
            }
        }

        // Called on the native callback thread.
        public void Invalidated(string externalId)
        {
            if (string.IsNullOrEmpty(externalId))
                return;
            lock (_lock)
            {
                var isNew = !_generations.ContainsKey(externalId);
                if (isNew)
                    _held.Add(externalId);
                var posting = _undelivered.Add(externalId);
                // Held again after an answer while a delivery is still pending: that delivery
                // carries this one, so it needs a generation even though nothing new is posted.
                if (isNew || posting)
                    _generations[externalId] = ++_lastGeneration;
                if (!posting)
                    return;
            }
            _post(() => Deliver(externalId));
        }

        public void Answered(string externalId)
        {
            if (externalId == null)
                return;
            lock (_lock)
            {
                if (_generations.Remove(externalId))
                    _held.Remove(externalId);
            }
        }

        private void Deliver(string externalId)
        {
            Subscription[] subscriptions;
            lock (_lock)
            {
                _undelivered.Remove(externalId);
                if (!_generations.ContainsKey(externalId))
                    return;
                subscriptions = _subscriptions.ToArray();
            }
            // Every handler hears it, as native's own listeners do, even if one answers first.
            foreach (var subscription in subscriptions)
                Invoke(subscription.Handler, externalId);
        }

        private bool IsReplayable(Subscription subscription, string externalId, long generation)
        {
            lock (_lock)
            {
                return _generations.TryGetValue(externalId, out var current)
                    && current == generation
                    && !_undelivered.Contains(externalId)
                    && _subscriptions.Contains(subscription);
            }
        }

        private bool Matches(int start, Delegate[] removed)
        {
            for (var i = 0; i < removed.Length; i++)
            {
                if (!_subscriptions[start + i].Handler.Equals(removed[i]))
                    return false;
            }
            return true;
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
