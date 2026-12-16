using OneSignalSDK.User;
using OneSignalSDK.User.Internal;
using Xunit;

namespace OneSignal.Core.Tests;

public class UserJwtInvalidatedRelayTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    // Stands in for the Unity main thread: posted work runs only when the test drains it.
    private readonly Queue<Action> _mainThread = new Queue<Action>();
    private readonly UserJwtInvalidatedRelay _relay;

    public UserJwtInvalidatedRelayTests()
    {
        _relay = new UserJwtInvalidatedRelay(new object(), Post);
    }

    private void Post(Action action)
    {
        lock (_mainThread)
            _mainThread.Enqueue(action);
    }

    private void RunMainThread()
    {
        while (true)
        {
            Action next;
            lock (_mainThread)
            {
                if (_mainThread.Count == 0)
                    return;
                next = _mainThread.Dequeue();
            }
            next();
        }
    }

    private static EventHandler<UserJwtInvalidatedEventArgs> Recorder(List<string> received) =>
        (_, e) => received.Add(e.ExternalId);

    // Stands in for a handler that blocks its thread until work on another thread finishes.
    private static bool BlockUntil(Task other) => other.Wait(Timeout);

    [Fact]
    public void Invalidated_DeliversOnTheMainThreadToEveryHandler()
    {
        var first = new List<string>();
        var second = new List<string>();
        _relay.Add(Recorder(first));
        _relay.Add(Recorder(second));

        _relay.Invalidated("alice");
        Assert.Empty(first);

        RunMainThread();
        Assert.Equal(new[] { "alice" }, first);
        Assert.Equal(new[] { "alice" }, second);
    }

    [Fact]
    public void Invalidated_ReachesEveryHandlerEvenIfOneAnswers()
    {
        var second = new List<string>();
        _relay.Add((_, e) => _relay.Answered(e.ExternalId));
        _relay.Add(Recorder(second));

        _relay.Invalidated("alice");
        RunMainThread();

        Assert.Equal(new[] { "alice" }, second);
    }

    [Fact]
    public void Invalidated_SkipsDeliveryWhenAnsweredBeforeItRuns()
    {
        var received = new List<string>();
        _relay.Add(Recorder(received));

        _relay.Invalidated("alice");
        _relay.Answered("alice");
        RunMainThread();

        Assert.Empty(received);
        _relay.Add(Recorder(received));
        RunMainThread();
        Assert.Empty(received);
    }

    [Fact]
    public void Add_ReplaysHeldIdsOnTheMainThread()
    {
        _relay.Invalidated("alice");
        _relay.Invalidated("bob");
        _relay.Invalidated("alice");
        RunMainThread();

        var received = new List<string>();
        _relay.Add(Recorder(received));
        Assert.Empty(received);

        RunMainThread();
        Assert.Equal(new[] { "alice", "bob" }, received);
    }

    [Fact]
    public void Add_BeforeDeliveryRunsGetsTheIdOnce()
    {
        _relay.Invalidated("alice");
        _relay.Invalidated("alice");
        var received = new List<string>();
        _relay.Add(Recorder(received));

        RunMainThread();

        Assert.Equal(new[] { "alice" }, received);
    }

    [Fact]
    public void Add_KeepsReplayingAnIdUntilItIsAnswered()
    {
        _relay.Invalidated("alice");
        var first = new List<string>();
        var second = new List<string>();
        var third = new List<string>();

        _relay.Add(Recorder(first));
        _relay.Add(Recorder(second));
        RunMainThread();
        _relay.Answered("alice");
        _relay.Add(Recorder(third));
        RunMainThread();

        Assert.Equal(new[] { "alice" }, first);
        Assert.Equal(new[] { "alice" }, second);
        Assert.Empty(third);
    }

    [Fact]
    public void Add_SkipsAnIdAnsweredBeforeTheReplayRuns()
    {
        _relay.Invalidated("alice");
        _relay.Invalidated("bob");
        RunMainThread();
        var received = new List<string>();

        _relay.Add(Recorder(received));
        _relay.Answered("bob");
        RunMainThread();

        Assert.Equal(new[] { "alice" }, received);
    }

    [Fact]
    public void Add_SkipsAnIdAnsweredDuringReplay()
    {
        _relay.Invalidated("alice");
        _relay.Invalidated("bob");
        RunMainThread();
        var received = new List<string>();

        _relay.Add(
            (_, e) =>
            {
                received.Add(e.ExternalId);
                _relay.Answered("bob");
            }
        );
        RunMainThread();

        Assert.Equal(new[] { "alice" }, received);
    }

    [Fact]
    public void Add_DoesNotReplayAnIdInvalidatedAgainBeforeTheReplayRuns()
    {
        _relay.Invalidated("alice");
        RunMainThread();
        var received = new List<string>();

        _relay.Add(Recorder(received));
        _relay.Answered("alice");
        _relay.Invalidated("alice");
        RunMainThread();

        Assert.Equal(new[] { "alice" }, received);
    }

    [Fact]
    public void Add_SkipsTheReplayForAHandlerRemovedBeforeItRuns()
    {
        _relay.Invalidated("alice");
        RunMainThread();
        var received = new List<string>();
        var handler = Recorder(received);

        _relay.Add(handler);
        _relay.Remove(handler);
        RunMainThread();

        Assert.Empty(received);
    }

    [Fact]
    public void Remove_StopsDelivery()
    {
        var received = new List<string>();
        var handler = Recorder(received);
        _relay.Add(handler);
        _relay.Remove(handler);

        _relay.Invalidated("alice");
        RunMainThread();

        Assert.Empty(received);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Invalidated_IgnoresAMissingId(string externalId)
    {
        _relay.Invalidated(externalId);

        var received = new List<string>();
        _relay.Add(Recorder(received));
        RunMainThread();

        Assert.Empty(received);
    }

    [Fact]
    public void AThrowingHandlerDoesNotStopTheOthers()
    {
        var received = new List<string>();
        _relay.Add((_, _) => throw new InvalidOperationException());
        _relay.Add(Recorder(received));

        _relay.Invalidated("alice");
        RunMainThread();
        Assert.Equal(new[] { "alice" }, received);

        var late = new List<string>();
        _relay.Add((_, _) => throw new InvalidOperationException());
        _relay.Add(Recorder(late));
        RunMainThread();
        Assert.Equal(new[] { "alice" }, late);
    }

    [Fact]
    public async Task Delivery_DoesNotDeadlockWhenAHandlerWaitsOnAnotherThread()
    {
        var otherThreadFinished = false;
        _relay.Add(
            (_, e) =>
            {
                if (e.ExternalId != "alice")
                    return;
                var other = Task.Run(() =>
                {
                    _relay.Answered(e.ExternalId);
                    _relay.Add((_, _) => { });
                    _relay.Invalidated("bob");
                });
                otherThreadFinished = BlockUntil(other);
            }
        );
        _relay.Invalidated("alice");

        await Task.Run(RunMainThread).WaitAsync(Timeout);
        Assert.True(otherThreadFinished);
    }
}
