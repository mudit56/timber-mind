using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Timberborn.SingletonSystem;

namespace Mudit.TimberMind.Core {
  /// <summary>Queues work from HTTP threads and runs it inside UpdateSingleton (Unity main thread), with a per-frame budget.</summary>
  public class MainThreadDispatcher : IUpdatableSingleton, IUnloadableSingleton {
    readonly ConcurrentQueue<Action> _queue = new ConcurrentQueue<Action>();
    readonly Stopwatch _sw = new Stopwatch();
    public const double FrameBudgetMs = 8;
    int _mainThreadId = -1;
    volatile bool _unloaded;
    public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;

    public void UpdateSingleton() {
      _mainThreadId = Thread.CurrentThread.ManagedThreadId;
      _sw.Restart();
      while (_sw.Elapsed.TotalMilliseconds < FrameBudgetMs && _queue.TryDequeue(out var a)) {
        try { a(); } catch (Exception e) { UnityEngine.Debug.LogException(e); }
      }
    }

    public Task<T> Run<T>(Func<T> f, int timeoutMs) {
      if (IsMainThread) { try { return Task.FromResult(f()); } catch (Exception e) { return Task.FromException<T>(e); } }
      if (_unloaded) return Task.FromException<T>(new BridgeException(503, "unloaded", "game is unloading"));
      var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
      int state = 0; // 0 pending, 1 running/done, 2 timed out
      _queue.Enqueue(() => {
        if (Interlocked.CompareExchange(ref state, 1, 0) != 0) return; // timed out: skip, never run late
        try { tcs.TrySetResult(f()); } catch (Exception e) { tcs.TrySetException(e); }
      });
      Task.Delay(timeoutMs).ContinueWith(_ => {
        if (Interlocked.CompareExchange(ref state, 2, 0) == 0)
          tcs.TrySetException(new BridgeException(504, "timeout", $"main thread did not pick up the request within {timeoutMs} ms (game paused in a menu or loading?)"));
      });
      return tcs.Task;
    }

    public void Unload() {
      _unloaded = true;
      while (_queue.TryDequeue(out _)) { }
    }
  }
}
