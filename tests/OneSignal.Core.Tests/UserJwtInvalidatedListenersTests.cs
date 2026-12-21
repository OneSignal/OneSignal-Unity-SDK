using OneSignalSDK.Debug.Utilities;
using OneSignalSDK.User;
using OneSignalSDK.User.Internal;
using Xunit;

namespace OneSignal.Core.Tests;

public class UserJwtInvalidatedListenersTests
{
    private readonly object _sender = new object();
    private readonly List<int> _registered = new List<int>();
    private readonly List<int> _unregistered = new List<int>();
    private readonly Dictionary<int, EventHandler<UserJwtInvalidatedEventArgs>> _created =
        new Dictionary<int, EventHandler<UserJwtInvalidatedEventArgs>>();
    private readonly UserJwtInvalidatedListeners<int> _listeners;
    private int _nextId;

    public UserJwtInvalidatedListenersTests()
    {
        _listeners = new UserJwtInvalidatedListeners<int>(
            handler =>
            {
                var id = ++_nextId;
                _created[id] = handler;
                return id;
            },
            _registered.Add,
            _unregistered.Add
        );
    }

    private static EventHandler<UserJwtInvalidatedEventArgs> Recorder(List<string> received) =>
        (_, e) => received.Add(e.ExternalId);

    [Fact]
    public void Add_RegistersOneNativeListenerPerHandlerInOrder()
    {
        var first = Recorder(new List<string>());
        var second = Recorder(new List<string>());

        _listeners.Add(first + second);

        Assert.Equal(new[] { 1, 2 }, _registered);
        Assert.Same(first, _created[1]);
        Assert.Same(second, _created[2]);
    }

    [Fact]
    public void Add_IgnoresNull()
    {
        _listeners.Add(null);
        _listeners.Remove(null);

        Assert.Empty(_registered);
        Assert.Empty(_unregistered);
    }

    [Fact]
    public void Add_SameHandlerTwice_RegistersTwoListeners()
    {
        var handler = Recorder(new List<string>());

        _listeners.Add(handler);
        _listeners.Add(handler);

        Assert.Equal(new[] { 1, 2 }, _registered);
    }

    [Fact]
    public void Deliver_InvokesTheListenersHandler()
    {
        var first = new List<string>();
        var second = new List<string>();
        _listeners.Add(Recorder(first));
        _listeners.Add(Recorder(second));
        object sender = null;
        _listeners.Add((s, _) => sender = s);

        _listeners.Deliver(2, _sender, "alice");
        _listeners.Deliver(3, _sender, "bob");

        Assert.Empty(first);
        Assert.Equal(new[] { "alice" }, second);
        Assert.Same(_sender, sender);
    }

    [Fact]
    public void Deliver_ToRemovedListener_IsSkipped()
    {
        var received = new List<string>();
        var handler = Recorder(received);
        _listeners.Add(handler);

        _listeners.Remove(handler);
        _listeners.Deliver(1, _sender, "alice");

        Assert.Equal(new[] { 1 }, _unregistered);
        Assert.Empty(received);
    }

    [Fact]
    public void Deliver_ThrowingHandler_IsLoggedAndOthersStillRun()
    {
        var received = new List<string>();
        _listeners.Add(
            ((_, _) => throw new InvalidOperationException("boom")) + Recorder(received)
        );
        var errorsBefore = SDKDebug.Errors.Count;

        _listeners.Deliver(1, _sender, "alice");
        _listeners.Deliver(2, _sender, "alice");

        Assert.Equal(new[] { "alice" }, received);
        Assert.Contains(SDKDebug.Errors.Skip(errorsBefore), e => e.Contains("boom"));
    }

    [Fact]
    public void Deliver_HandlerCanUnsubscribeItself()
    {
        var calls = 0;
        EventHandler<UserJwtInvalidatedEventArgs> handler = null;
        handler = (_, _) =>
        {
            calls++;
            _listeners.Remove(handler);
        };
        _listeners.Add(handler);

        _listeners.Deliver(1, _sender, "alice");
        _listeners.Deliver(1, _sender, "alice");

        Assert.Equal(1, calls);
        Assert.Equal(new[] { 1 }, _unregistered);
    }

    [Fact]
    public void Remove_TakesTheLastMatchingRun()
    {
        var a = Recorder(new List<string>());
        var b = Recorder(new List<string>());
        _listeners.Add(a);
        _listeners.Add(b);
        _listeners.Add(a + b);

        _listeners.Remove(a + b);

        Assert.Equal(new[] { 3, 4 }, _unregistered);
    }

    [Fact]
    public void Remove_SingleHandlerAddedTwice_TakesTheLastOne()
    {
        var handler = Recorder(new List<string>());
        _listeners.Add(handler);
        _listeners.Add(handler);

        _listeners.Remove(handler);

        Assert.Equal(new[] { 2 }, _unregistered);
    }

    [Fact]
    public void Remove_WithNoMatchingRun_DoesNothing()
    {
        var a = Recorder(new List<string>());
        var b = Recorder(new List<string>());
        var c = Recorder(new List<string>());
        _listeners.Add(a);
        _listeners.Add(c);
        _listeners.Add(b);

        _listeners.Remove(a + b);
        _listeners.Remove(Recorder(new List<string>()));

        Assert.Empty(_unregistered);
    }
}
