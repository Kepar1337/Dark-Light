using System.Threading;
using DarkLight.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace DarkLight.Tests;

/// <summary>Uses unique names so a Dark-Light instance running on the developer's machine is never touched.</summary>
public sealed class SingleInstanceGuardTests : IDisposable
{
    private readonly string _mutexName = $@"Local\DarkLight.Tests.{Guid.NewGuid():N}";
    private readonly string _signalName = $@"Local\DarkLight.Tests.Signal.{Guid.NewGuid():N}";
    private readonly ManualResetEventSlim _held = new();
    private readonly ManualResetEventSlim _release = new();

    [Fact]
    public void TryAcquire_WithoutWait_FailsWhileAnotherInstanceRuns()
    {
        Thread owner = HoldMutexUntilReleased();

        using var guard = CreateGuard();
        Assert.False(guard.TryAcquire());

        _release.Set();
        owner.Join();
    }

    [Fact]
    public void TryAcquire_WithWait_SucceedsOnceThePreviousInstanceExits()
    {
        Thread owner = HoldMutexUntilReleased();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Thread.Sleep(300);
            _release.Set();
        });

        using var guard = CreateGuard();
        Assert.True(guard.TryAcquire(TimeSpan.FromSeconds(5)));

        owner.Join();
    }

    public void Dispose()
    {
        _release.Set();
        _held.Dispose();
        _release.Dispose();
    }

    private SingleInstanceGuard CreateGuard() =>
        new(NullLogger<SingleInstanceGuard>.Instance, _mutexName, _signalName);

    /// <summary>Mutex ownership is per thread, so the "other instance" lives on its own thread.</summary>
    private Thread HoldMutexUntilReleased()
    {
        var owner = new Thread(() =>
        {
            using var mutex = new Mutex(initiallyOwned: true, _mutexName);
            _held.Set();
            _release.Wait();
            mutex.ReleaseMutex();
        });

        owner.Start();
        _held.Wait();
        return owner;
    }
}
