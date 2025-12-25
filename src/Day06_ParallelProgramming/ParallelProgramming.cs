namespace Day06_ParallelProgramming;

/// <summary>
/// Day 6: Parallel Programming and Task Parallel Library (TPL)
///
/// Learning Objectives:
/// 1. Parallel.For and Parallel.ForEach
/// 2. Task.WaitAll vs Task.WhenAll
/// 3. Parallel LINQ (PLINQ)
/// 4. CancellationToken usage
/// 5. ParallelLoopState for early exit
/// 6. Thread-safe collections
/// 7. AsyncProducerConsumerCollection
/// 8. Dataflow library (TPL Dataflow)
/// </summary>
public static class ParallelProgramming
{
    // =============================================
    // 1. PARALLEL.FOR VS PARALLEL.FOREACH
    // =============================================

    public static int[] ProcessItemsParallel(int[] data)
    {
        var results = new int[data.Length];

        // Parallel.For for indexed collections
        Parallel.For(0, data.Length, i =>
        {
            results[i] = data[i] * 2;
        });

        return results;
    }

    public static List<string> ProcessItemsParallel(IEnumerable<string> items)
    {
        var results = new System.Collections.Concurrent.ConcurrentBag<string>();

        // Parallel.ForEach for non-indexed collections
        Parallel.ForEach(items, item =>
        {
            results.Add(ProcessItem(item));
        });

        return results.ToList();
    }

    private static string ProcessItem(string item) => item.ToUpper();

    // =============================================
    // 2. CONTROLLING PARALLELISM
    // =============================================

    public static void ProcessWithMaxParallelism(IEnumerable<int> items)
    {
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = 4, // Limit to 4 threads
            CancellationToken = default
        };

        Parallel.ForEach(items, options, item =>
        {
            Console.WriteLine($"Processing {item} on thread {Thread.CurrentThread.ManagedThreadId}");
            Thread.Sleep(100);
        });
    }

    // =============================================
    // 3. EARLY EXIT FROM PARALLEL LOOP
    // =============================================

    public static int FindFirstMatchParallel(int[] data, int target)
    {
        int result = -1;
        var lockObj = new object();

        Parallel.For(0, data.Length, (i, state) =>
        {
            if (data[i] == target)
            {
                lock (lockObj)
                {
                    if (result == -1) // First match wins
                    {
                        result = i;
                        state.Stop(); // Stop all iterations
                    }
                }
            }

            if (state.IsStopped)
                return;
        });

        return result;
    }

    public static bool AnyMatchParallel(int[] data, Func<int, bool> predicate)
    {
        bool found = false;

        Parallel.For(0, data.Length, (i, state) =>
        {
            if (predicate(data[i]))
            {
                found = true;
                state.Break(); // Let current iterations finish, skip remaining
            }
        });

        return found;
    }

    // =============================================
    // 4. PARALLEL LOOP WITH EXCEPTION HANDLING
    // =============================================

    public static void ProcessWithExceptionHandling(int[] data)
    {
        var exceptions = new System.Collections.Concurrent.ConcurrentBag<Exception>();

        Parallel.For(0, data.Length, i =>
        {
            try
            {
                // Simulate work that might fail
                if (data[i] < 0)
                    throw new ArgumentException($"Negative value at index {i}");

                ProcessItem(data[i]);
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        });

        if (!exceptions.IsEmpty)
            throw new AggregateException(exceptions);
    }

    private static void ProcessItem(int item) { }

    // =============================================
    // 5. THREAD-SAFE COLLECTIONS
    // =============================================

    public static void ConcurrentDictionaryExample()
    {
        var dictionary = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();

        // Safe concurrent access
        Parallel.For(0, 100, i =>
        {
            var key = $"Item{i}";
            dictionary.AddOrUpdate(key, i, (k, v) => v + i);
        });

        // GetOrAdd - thread-safe initialization
        var value = dictionary.GetOrAdd("NewItem", key => ComputeValue(key));

        // TryGetValue
        if (dictionary.TryGetValue("Item1", out var itemValue))
        {
            Console.WriteLine($"Item1: {itemValue}");
        }
    }

    private static int ComputeValue(string key) => key.Length;

    public static void ConcurrentBagExample()
    {
        var bag = new System.Collections.Concurrent.ConcurrentBag<int>();

        // Add from multiple threads
        Parallel.For(0, 100, i => bag.Add(i));

        // TryTake - removes and returns item
        while (bag.TryTake(out int item))
        {
            Console.WriteLine(item);
        }
    }

    public static void ConcurrentQueueExample()
    {
        var queue = new System.Collections.Concurrent.ConcurrentQueue<int>();

        // Enqueue from multiple threads
        Parallel.For(0, 100, i => queue.Enqueue(i));

        // TryDequeue
        while (queue.TryDequeue(out int item))
        {
            Console.WriteLine(item);
        }
    }

    // =============================================
    // 6. PRODUCER-CONSUMER PATTERN
    // =============================================

    public class ProducerConsumer<T> where T : class
    {
        private readonly System.Collections.Concurrent.BlockingCollection<T> _queue;
        private readonly Action<T> _process;
        private readonly CancellationToken _ct;
        private readonly List<Task> _consumers;

        public ProducerConsumer(Action<T> process, int consumerCount = 1, CancellationToken ct = default)
        {
            _queue = new System.Collections.Concurrent.BlockingCollection<T>();
            _process = process;
            _ct = ct;
            _consumers = new List<Task>();

            for (int i = 0; i < consumerCount; i++)
            {
                _consumers.Add(Task.Run(Consume));
            }
        }

        public void Add(T item) => _queue.Add(item, _ct);

        public void Complete() => _queue.CompleteAdding();

        public Task WaitAllConsumers() => Task.WhenAll(_consumers);

        private void Consume()
        {
            foreach (var item in _queue.GetConsumingEnumerable(_ct))
            {
                _process(item);
            }
        }
    }

    // =============================================
    // 7. ASYNC BARRIER
    // =============================================

    public class AsyncBarrier
    {
        private readonly TaskCompletionSource<object> _tcs = new();
        private int _participants;
        private int _remaining;

        public AsyncBarrier(int participants)
        {
            if (participants <= 0)
                throw new ArgumentOutOfRangeException(nameof(participants));

            _participants = participants;
            _remaining = participants;
        }

        public Task SignalAndWaitAsync()
        {
            int remaining = Interlocked.Decrement(ref _remaining);

            if (remaining == 0)
            {
                _tcs.TrySetResult(null!);
                _tcs.Task.Wait(); // Ensure all threads pass through
                _remaining = _participants;

                // Reset for next use
                var oldTcs = _tcs;
                Interlocked.Exchange(ref _tcs, new TaskCompletionSource<object>());
                oldTcs.SetResult(null!);
            }

            return _tcs.Task;
        }
    }

    // =============================================
    // 8. COUNTDOWN EVENT (ASYNC VERSION)
    // =============================================

    public class AsyncCountdownEvent
    {
        private readonly AsyncManualResetEvent _event = new();
        private int _count;

        public AsyncCountdownEvent(int initialCount)
        {
            _count = initialCount;
            if (_count <= 0)
                _event.Set();
        }

        public Task WaitAsync() => _event.WaitAsync();

        public void Signal()
        {
            if (Interlocked.Decrement(ref _count) <= 0)
                _event.Set();
        }

        public void AddCount(int count = 1)
        {
            Interlocked.Add(ref _count, count);
            if (_count > 0)
                _event.Reset();
        }
    }

    public class AsyncManualResetEvent
    {
        private TaskCompletionSource<bool> _tcs = new();
        private bool _isSet;

        public Task WaitAsync()
        {
            if (_isSet)
                return Task.CompletedTask;
            return _tcs.Task;
        }

        public void Set()
        {
            _isSet = true;
            _tcs.TrySetResult(true);
        }

        public void Reset()
        {
            _isSet = false;
            if (_tcs.Task.IsCompleted)
                _tcs = new TaskCompletionSource<bool>();
        }
    }

    // =============================================
    // 9. PARALLEL INVOKE
    // =============================================

    public static void RunMultipleOperations()
    {
        var actions = new Action[]
        {
            () => { Console.WriteLine("Operation 1"); Thread.Sleep(100); },
            () => { Console.WriteLine("Operation 2"); Thread.Sleep(100); },
            () => { Console.WriteLine("Operation 3"); Thread.Sleep(100); }
        };

        Parallel.Invoke(actions);

        // With options and max parallelism
        Parallel.Invoke(new ParallelOptions { MaxDegreeOfParallelism = 2 }, actions);
    }

    // =============================================
    // 10. PARTITIONER FOR BETTER PERFORMANCE
    // =============================================

    public static void CustomPartitioningExample()
    {
        var source = Enumerable.Range(0, 1000000).ToArray();

        // Default partitioning (chunk-based)
        Parallel.ForEach(source, item => ProcessItem(item));

        // Custom partitioning (range-based for better cache locality)
        var rangePartitioner = Partitioner.Create(0, source.Length);

        Parallel.ForEach(rangePartitioner, range =>
        {
            // Process range.Item1 to range.Item2
            for (int i = range.Item1; i < range.Item2; i++)
            {
                ProcessItem(source[i]);
            }
        });
    }

    // =============================================
    // 11. ASYNC SEMAPHORE (THROTTLING)
    // =============================================

    public class AsyncSemaphore
    {
        private readonly Queue<TaskCompletionSource<bool>> _waiters = new();
        private int _currentCount;

        public AsyncSemaphore(int initialCount)
        {
            _currentCount = initialCount;
        }

        public async Task<IDisposable> WaitAsync()
        {
            await AcquireAsync();
            return new Releaser(this);
        }

        private async Task AcquireAsync()
        {
            while (true)
            {
                int currentCount;
                lock (_waiters)
                {
                    currentCount = _currentCount;
                    if (_currentCount > 0)
                    {
                        _currentCount--;
                        return;
                    }

                    var tcs = new TaskCompletionSource<bool>();
                    _waiters.Enqueue(tcs);
                }

                await tcs.Task;
            }
        }

        private void Release()
        {
            TaskCompletionSource<bool>? toRelease = null;
            lock (_waiters)
            {
                if (_waiters.Count > 0)
                {
                    toRelease = _waiters.Dequeue();
                }
                else
                {
                    _currentCount++;
                }
            }
            toRelease?.SetResult(true);
        }

        private readonly struct Releaser : IDisposable
        {
            private readonly AsyncSemaphore _semaphore;

            public Releaser(AsyncSemaphore semaphore) => _semaphore = semaphore;

            public void Dispose() => _semaphore.Release();
        }
    }

    // =============================================
    // 12. READER-WRITER LOCK (ASYNC VERSION)
    // =============================================

    public class AsyncReaderWriterLock
    {
        private readonly Queue<TaskCompletionSource<bool>> _writerWaiters = new();
        private readonly Queue<TaskCompletionSource<bool>> _readerWaiters = new();
        private int _readerCount = 0;
        private bool _writerActive = false;

        public async Task<IDisposable> ReaderLockAsync()
        {
            await EnterReaderLockAsync();
            return new Releaser(this, isReader: true);
        }

        public async Task<IDisposable> WriterLockAsync()
        {
            await EnterWriterLockAsync();
            return new Releaser(this, isReader: false);
        }

        private async Task EnterReaderLockAsync()
        {
            TaskCompletionSource<bool> tcs;
            lock (_writerWaiters)
            {
                if (!_writerActive && _writerWaiters.Count == 0)
                {
                    _readerCount++;
                    return;
                }
                tcs = new TaskCompletionSource<bool>();
                _readerWaiters.Enqueue(tcs);
            }
            await tcs.Task;
        }

        private async Task EnterWriterLockAsync()
        {
            TaskCompletionSource<bool> tcs;
            lock (_writerWaiters)
            {
                if (_readerCount == 0 && !_writerActive)
                {
                    _writerActive = true;
                    return;
                }
                tcs = new TaskCompletionSource<bool>();
                _writerWaiters.Enqueue(tcs);
            }
            await tcs.Task;
        }

        private void ExitReaderLock()
        {
            TaskCompletionSource<bool>? toRelease = null;
            lock (_writerWaiters)
            {
                _readerCount--;
                if (_readerCount == 0 && _writerWaiters.Count > 0)
                {
                    _writerActive = true;
                    toRelease = _writerWaiters.Dequeue();
                }
            }
            toRelease?.SetResult(true);
        }

        private void ExitWriterLock()
        {
            List<TaskCompletionSource<bool>>? toRelease = null;
            lock (_writerWaiters)
            {
                _writerActive = false;

                // Prefer readers if there are any
                if (_readerWaiters.Count > 0)
                {
                    toRelease = new List<TaskCompletionSource<bool>>();
                    while (_readerWaiters.Count > 0)
                    {
                        var tcs = _readerWaiters.Dequeue();
                        toRelease.Add(tcs);
                        _readerCount++;
                    }
                }
                else if (_writerWaiters.Count > 0)
                {
                    _writerActive = true;
                    var tcs = _writerWaiters.Dequeue();
                    tcs.SetResult(true);
                }
            }
            toRelease?.ForEach(t => t.SetResult(true));
        }

        private readonly struct Releaser : IDisposable
        {
            private readonly AsyncReaderWriterLock _lock;
            private readonly bool _isReader;

            public Releaser(AsyncReaderWriterLock @lock, bool isReader)
            {
                _lock = @lock;
                _isReader = isReader;
            }

            public void Dispose()
            {
                if (_isReader)
                    _lock.ExitReaderLock();
                else
                    _lock.ExitWriterLock();
            }
        }
    }
}
