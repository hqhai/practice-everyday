using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Day11_ConcurrencyAdvanced;

/// <summary>
/// Day 11: Advanced Concurrency and Synchronization
///
/// Learning Objectives:
/// 1. Lock-free programming techniques
/// 2. Monitor, Mutex, Semaphore, ReaderWriterLockSlim
/// 3. volatile keyword and memory barriers
/// 4. Interlocked operations
/// 5. Async coordination primitives
/// 6. Producer-Consumer with Channel<T>
/// 7. Reactive Extensions (Rx) basics
/// 8. Thread pool starvation and solutions
/// </summary>

// =============================================
// 1. LOCK PATTERNS AND BEST PRACTICES
// =============================================

public class LockPatterns
{
    private readonly object _lock = new();
    private int _value;

    // GOOD: Standard lock pattern
    public void Increment()
    {
        lock (_lock)
        {
            _value++;
        }
    }

    // GOOD: Lock with timeout
    public bool IncrementWithTimeout(TimeSpan timeout)
    {
        bool lockTaken = false;
        try
        {
            Monitor.TryEnter(_lock, timeout, ref lockTaken);
            if (lockTaken)
            {
                _value++;
                return true;
            }
            return false;
        }
        finally
        {
            if (lockTaken)
                Monitor.Exit(_lock);
        }
    }

    // GOOD: Using lock statement (syntactic sugar for Monitor)
    public int GetValue() => _value;

    // AVOID: Lock on this or public types
    // lock(this) - bad: external code can lock on same object
    // lock(typeof(T)) - bad: entire AppDomain could be affected
    // lock("myLock") - bad: strings are interned, could lock globally
}

// =============================================
// 2. VOLATILE AND MEMORY BARRIERS
// =============================================

public class VolatileExample
{
    // volatile: ensures reads/writes are not reordered by compiler/CPU
    private volatile bool _stopRequested = false;

    public void Stop() => _stopRequested = true;

    public void DoWork()
    {
        while (!_stopRequested) // Volatile read ensures we see latest value
        {
            // Do work
            Thread.SpinWait(100);
        }
    }
}

// Double-checked locking with volatile
public class SingletonLazy
{
    private static volatile SingletonLazy? _instance;
    private static readonly object _lock = new();

    private SingletonLazy() { }

    public static SingletonLazy Instance
    {
        get
        {
            if (_instance == null) // First check (no lock)
            {
                lock (_lock)
                {
                    if (_instance == null) // Second check (with lock)
                    {
                        _instance = new SingletonLazy();
                        // Volatile write ensures instance is fully constructed
                        // before being visible to other threads
                    }
                }
            }
            return _instance!;
        }
    }
}

// Memory barrier example
public class MemoryBarrierExample
{
    private int _a = 0;
    private int _b = 0;
    private bool _ready = false;

    public void Writer()
    {
        _a = 1;
        _b = 2;
        Thread.MemoryBarrier(); // Prevents reordering
        _ready = true; // Write after barrier
    }

    public void Reader()
    {
        if (_ready) // Read before barrier
        {
            Thread.MemoryBarrier(); // Prevents reordering
            // Guaranteed to see _a=1, _b=2 after seeing _ready=true
            Console.WriteLine($"{_a}, {_b}");
        }
    }
}

// =============================================
// 3. INTERLOCKED OPERATIONS
// =============================================

public class InterlockedExamples
{
    private long _counter = 0;
    private int _value = 0;

    public void Increment() => Interlocked.Increment(ref _counter);
    public void Decrement() => Interlocked.Decrement(ref _counter);
    public void Add(long amount) => Interlocked.Add(ref _counter, amount);

    public long GetCounter() => Interlocked.Read(ref _counter);

    // Compare and Exchange (CAS) loop
    public void UpdateIfGreater(int newValue)
    {
        int initialValue, computedValue;
        do
        {
            initialValue = _value;
            computedValue = Math.Max(initialValue, newValue);
        } while (Interlocked.CompareExchange(ref _value, computedValue, initialValue) != initialValue);
    }

    // Exchange atomically
    public int SwapValue(int newValue) =>
        Interlocked.Exchange(ref _value, newValue);

    // Complex update pattern
    public long GetAndReset()
    {
        long initialValue;
        do
        {
            initialValue = _counter;
        } while (Interlocked.CompareExchange(ref _counter, 0, initialValue) != initialValue);

        return initialValue;
    }
}

// =============================================
// 4. READERWRITERLOCKSLIM
// =============================================

public class ThreadSafeCache<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _cache = new();
    private readonly ReaderWriterLockSlim _lock = new();

    public TValue GetOrAdd(TKey key, Func<TKey, TValue> factory)
    {
        // Fast path: read lock
        _lock.EnterUpgradeableReadLock();
        try
        {
            if (_cache.TryGetValue(key, out var value))
                return value;

            // Slow path: write lock
            _lock.EnterWriteLock();
            try
            {
                // Double check
                if (_cache.TryGetValue(key, out value))
                    return value;

                value = factory(key);
                _cache[key] = value;
                return value;
            }
            finally
            {
                _lock.ExitWriteLock();
            }
        }
        finally
        {
            _lock.ExitUpgradeableReadLock();
        }
    }

    public bool TryGet(TKey key, out TValue? value)
    {
        _lock.EnterReadLock();
        try
        {
            return _cache.TryGetValue(key, out value);
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public void Invalidate(TKey key)
    {
        _lock.EnterWriteLock();
        try
        {
            _cache.Remove(key);
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }
}

// =============================================
// 5. ASYNC COORDINATION PRIMITIVES
// =============================================

public class AsyncLock
{
    private readonly AsyncMonitor _monitor = new();

    public async Task<IDisposable> AcquireAsync(CancellationToken ct = default)
    {
        await _monitor.EnterAsync(ct);
        return new Releaser(_monitor);
    }

    private class Releaser : IDisposable
    {
        private readonly AsyncMonitor _monitor;

        public Releaser(AsyncMonitor monitor) => _monitor = monitor;

        public void Dispose() => _monitor.Exit();
    }

    private class AsyncMonitor
    {
        private readonly Queue<TaskCompletionSource<bool>> _waitQueue = new();
        private int _state = 0; // 0 = unlocked, 1 = locked

        public Task EnterAsync(CancellationToken ct = default)
        {
            if (Interlocked.CompareExchange(ref _state, 1, 0) == 0)
                return Task.CompletedTask;

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waitQueue.Enqueue(tcs);

            ct.Register(() => tcs.TrySetCanceled(ct));

            return tcs.Task;
        }

        public void Exit()
        {
            if (_waitQueue.Count > 0)
            {
                if (_waitQueue.TryDequeue(out var tcs))
                    tcs.TrySetResult(true);
            }
            else
            {
                Interlocked.Exchange(ref _state, 0);
            }
        }
    }
}

// Async Semaphore
public class AsyncSemaphore
{
    private readonly SemaphoreSlim _semaphore;

    public AsyncSemaphore(int initialCount) =>
        _semaphore = new SemaphoreSlim(initialCount);

    public async Task<IDisposable> AcquireAsync(CancellationToken ct = default)
    {
        await _semaphore.WaitAsync(ct);
        return new Releaser(_semaphore);
    }

    private class Releaser : IDisposable
    {
        private readonly SemaphoreSlim _semaphore;

        public Releaser(SemaphoreSlim semaphore) => _semaphore = semaphore;

        public void Dispose() => _semaphore.Release();
    }
}

// Async Barrier
public class AsyncBarrier
{
    private readonly int _participantCount;
    private int _participants;
    private TaskCompletionSource<bool> _tcs = new();

    public AsyncBarrier(int participantCount)
    {
        if (participantCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(participantCount));

        _participantCount = participantCount;
        _participants = participantCount;
    }

    public async Task SignalAndWaitAsync()
    {
        int remaining = Interlocked.Decrement(ref _participants);

        if (remaining == 0)
        {
            _tcs.TrySetResult(true);
            _tcs.Task.Wait(); // Ensure all participants pass through

            // Reset for next use
            Interlocked.Exchange(ref _participants, _participantCount);
            var oldTcs = Interlocked.Exchange(ref _tcs, new TaskCompletionSource<bool>());
            oldTcs.TrySetResult(true);
        }
        else
        {
            await _tcs.Task;
        }
    }
}

// =============================================
// 6. CHANNEL<T> - PRODUCER CONSUMER
// =============================================

public class ChannelProcessor<T>
{
    private readonly Channel<T> _channel;
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<T, Task> _process;
    private Task? _processingTask;

    public ChannelProcessor(Func<T, Task> process, int capacity = -1)
    {
        _process = process;

        // Unbounded channel (use with caution)
        if (capacity == -1)
        {
            _channel = Channel.CreateUnbounded<T>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });
        }
        // Bounded channel (backpressure)
        else
        {
            _channel = Channel.CreateBounded<T>(new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });
        }
    }

    public void Start()
    {
        _processingTask = ProcessAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        _cts.Cancel();
        _channel.Writer.Complete();

        if (_processingTask != null)
            await _processingTask;
    }

    public ValueTask WriteAsync(T item, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(item, ct);

    private async Task ProcessAsync(CancellationToken ct)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(ct))
        {
            await _process(item);
        }
    }
}

// Multi-producer, multi-consumer example
public class ParallelProcessor<TInput, TOutput>
{
    private readonly Channel<TInput> _input;
    private readonly Channel<TOutput> _output;
    private readonly Func<TInput, Task<TOutput>> _process;
    private readonly List<Task> _consumerTasks;
    private readonly CancellationTokenSource _cts;

    public ParallelProcessor(
        Func<TInput, Task<TOutput>> process,
        int consumerCount,
        int capacity = 1000)
    {
        _process = process;
        _input = Channel.CreateBounded<TInput>(capacity);
        _output = Channel.CreateUnbounded<TOutput>();
        _cts = new CancellationTokenSource();
        _consumerTasks = new List<Task>();

        for (int i = 0; i < consumerCount; i++)
        {
            _consumerTasks.Add(Task.Run(() => ConsumerAsync(_cts.Token)));
        }
    }

    public async ValueTask EnqueueAsync(TInput item, CancellationToken ct = default) =>
        await _input.Writer.WriteAsync(item, ct);

    public IAsyncEnumerable<TOutput> DequeueAllAsync(CancellationToken ct = default) =>
        _output.Reader.ReadAllAsync(ct);

    private async Task ConsumerAsync(CancellationToken ct)
    {
        await foreach (var item in _input.Reader.ReadAllAsync(ct))
        {
            var result = await _process(item);
            await _output.Writer.WriteAsync(result, ct);
        }
    }

    public async Task CompleteAsync()
    {
        _input.Writer.Complete();
        await Task.WhenAll(_consumerTasks);
        _output.Writer.Complete();
    }
}

// =============================================
// 7. LOCK-FREE DATA STRUCTURES
// =============================================

public class LockFreeStack<T>
{
    private class Node
    {
        public T Value;
        public Node? Next;
    }

    private Node? _head;

    public void Push(T value)
    {
        var node = new Node { Value = value };
        Node? oldHead;

        do
        {
            oldHead = _head;
            node.Next = oldHead;
        } while (Interlocked.CompareExchange(ref _head, node, oldHead) != oldHead);
    }

    public bool TryPop(out T? value)
    {
        Node? oldHead;
        Node? newHead;

        do
        {
            oldHead = _head;
            if (oldHead == null)
            {
                value = default;
                return false;
            }
            newHead = oldHead.Next;
        } while (Interlocked.CompareExchange(ref _head, newHead, oldHead) != oldHead);

        value = oldHead.Value;
        return true;
    }
}

// =============================================
// 8. SPINLOCK AND SPINWAIT
// =============================================

public class OptimisticLocking<T>
{
    private T _value = default!;
    private int _version = 0;

    public OptimisticLocking(T initialValue) => _value = initialValue;

    public bool TryUpdate(Func<T, T> updater)
    {
        SpinWait spin = new();

        while (true)
        {
            int currentVersion = _version;
            T currentValue = _value;

            T newValue = updater(currentValue);

            // Check if version changed (someone else modified)
            if (Interlocked.CompareExchange(ref _version, currentVersion + 1, currentVersion) != currentVersion)
            {
                spin.SpinOnce();
                continue;
            }

            _value = newValue;
            Interlocked.Increment(ref _version); // Increment again to mark write complete
            return true;
        }
    }

    public T Value => _value;
}

// =============================================
// 9. ASYNC AUTO-RESET EVENT
// =============================================

public class AsyncAutoResetEvent
{
    private readonly Queue<TaskCompletionSource<bool>> _waitQueue = new();
    private bool _signaled = false;

    public AsyncAutoResetEvent(bool initialState)
    {
        _signaled = initialState;
    }

    public Task WaitAsync(CancellationToken ct = default)
    {
        lock (_waitQueue)
        {
            if (_signaled)
            {
                _signaled = false;
                return Task.CompletedTask;
            }

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waitQueue.Enqueue(tcs);

            if (ct.CanBeCanceled)
            {
                ct.Register(() =>
                {
                    lock (_waitQueue)
                    {
                        if (_waitQueue.Contains(tcs))
                        {
                            _waitQueue.ToList().Remove(tcs);
                            tcs.TrySetCanceled(ct);
                        }
                    }
                });
            }

            return tcs.Task;
        }
    }

    public void Set()
    {
        TaskCompletionSource<bool>? tcs = null;

        lock (_waitQueue)
        {
            if (_waitQueue.Count > 0)
            {
                tcs = _waitQueue.Dequeue();
            }
            else
            {
                _signaled = true;
            }
        }

        tcs?.TrySetResult(true);
    }
}

// =============================================
// 10. THREAD POOL BEST PRACTICES
// =============================================

public class ThreadPoolUsage
{
    // BAD: Blocking thread pool thread
    public void BadBlockingCall()
    {
        Task.Run(async () =>
        {
            // This blocks the thread pool thread
            Thread.Sleep(5000);
        }).Wait();
    }

    // GOOD: Async all the way
    public async Task GoodAsyncCall()
    {
        await Task.Delay(5000);
    }

    // Thread pool starvation prevention
    public async Task ProcessItemsAsync<T>(IEnumerable<T> items, Func<T, Task> processor)
    {
        // Use dedicated threads for CPU-bound work
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = Environment.ProcessorCount,
            TaskScheduler = TaskScheduler.Default
        };

        await Task.Run(() =>
        {
            Parallel.ForEach(items, options, item =>
            {
                processor(item).GetAwaiter().GetResult(); // Only for CPU-bound!
            });
        });
    }

    // Long-running task
    public Task StartLongRunningTask()
    {
        return Task.Factory.StartNew(() =>
        {
            // Long-running operation
            Thread.Sleep(Timeout.Infinite);
        },
        CancellationToken.None,
        TaskCreationOptions.LongRunning,
        TaskScheduler.Default);
    }
}

// =============================================
// 11. REACTIVE EXTENSIONS (RX) BASICS
// =============================================

public class ReactiveExamples
{
    // Simple observable
    public IObservable<T> CreateObservable<T>(IEnumerable<T> source)
    {
        return System.Reactive.Linq.Observable.Create<T>(observer =>
        {
            foreach (var item in source)
            {
                observer.OnNext(item);
            }
            observer.OnCompleted();

            return System.Reactive.Disposables.Disposable.Empty;
        });
    }

    // Event as observable
    public IObservable<EventArgs> ObserveEvent(object target, string eventName)
    {
        return System.Reactive.Linq.Observable.FromEventPattern(
            handler => handler,
            handler => { },
            handler => { });
    }

    // Interval and timer
    public IObservable<long> CreateTicker() =>
        System.Reactive.Linq.Observable.Interval(TimeSpan.FromSeconds(1));

    // Throttle and debounce
    public IObservable<string> CreateSearchStream(IObservable<string> userInput)
    {
        return userInput
            .Throttle(TimeSpan.FromMilliseconds(300)) // Wait for pause
            .DistinctUntilChanged() // Ignore duplicates
            .SelectAsync(query => SearchAsync(query)); // Execute search
    }

    private Task<string> SearchAsync(string query) => Task.FromResult($"Results for {query}");
}

// =============================================
// 12. CANCELLATION TOKEN PATTERNS
// =============================================

public class CancellationPatterns
{
    // Linked cancellation tokens
    public async Task WithLinkedCancellation(
        Func<CancellationToken, Task> operation,
        TimeSpan timeout,
        CancellationToken externalCt = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        cts.CancelAfter(timeout);

        try
        {
            await operation(cts.Token);
        }
        catch (OperationCanceledException) when (!externalCt.IsCancellationRequested)
        {
            throw new TimeoutException();
        }
    }

    // Cancellation with registration cleanup
    public async Task WithCleanupAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default)
    {
        CancellationTokenRegistration? registration = null;

        try
        {
            // Setup cleanup on cancellation
            registration = ct.Register(() =>
            {
                Console.WriteLine("Cleaning up due to cancellation...");
            });

            await operation(ct);
        }
        finally
        {
            registration?.Dispose();
        }
    }

    // Cooperative cancellation with progress reporting
    public async Task ProcessWithProgressAsync(
        IProgress<double> progress,
        CancellationToken ct = default)
    {
        for (int i = 0; i <= 100; i++)
        {
            ct.ThrowIfCancellationRequested();
            progress.Report(i);
            await Task.Delay(50, ct);
        }
    }
}
