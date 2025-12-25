namespace Day01_AsyncBestPractices;

/// <summary>
/// Day 1: Async/Await Best Practices for Senior Developers
///
/// Learning Objectives:
/// 1. Understand ConfigureAwait(true/false) implications
/// 2. Avoid async void (except for event handlers)
/// 3. Proper cancellation token usage
/// 4. Avoid deadlocks with Task.Wait() / .Result
/// 5. Use ValueTask for performance-critical paths
/// 6. Understand TaskScheduler and synchronization context
/// </summary>
public static class AsyncBestPractices
{
    // BAD: Async void - cannot be awaited, exceptions are lost
    // public async void DoSomethingAsync() { }

    // GOOD: Async Task - can be awaited, exceptions propagate
    public async Task DoSomethingAsync()
    {
        await Task.Delay(100);
    }

    // GOOD: Async Task<T> - returns result
    public async Task<int> GetValueAsync()
    {
        await Task.Delay(100);
        return 42;
    }

    // GOOD: Using CancellationToken for cooperative cancellation
    public async Task<string> FetchDataWithCancellationAsync(
        CancellationToken cancellationToken)
    {
        // Pass token to all async methods that support it
        await Task.Delay(1000, cancellationToken);

        // Check if operation was cancelled
        cancellationToken.ThrowIfCancellationRequested();

        return "Data fetched";
    }

    // GOOD: ConfigureAwait(false) in library code
    // This avoids capturing the synchronization context,
    // reducing overhead and potential deadlocks
    public async Task<string> LibraryMethodAsync()
    {
        await Task.Delay(100).ConfigureAwait(false);
        return "Result";
    }

    // GOOD: Use ValueTask for hot paths (methods called frequently)
    // Avoids Task allocation when result is already available
    private int _cachedValue = 42;
    private bool _isCached = false;

    public ValueTask<int> GetValueOrCachedAsync()
    {
        // Return completed task if cached
        if (_isCached)
            return new ValueTask<int>(_cachedValue);

        // Otherwise, async operation
        return GetValueSlowAsync();

        async ValueTask<int> GetValueSlowAsync()
        {
            await Task.Delay(100);
            _cachedValue = 42;
            _isCached = true;
            return _cachedValue;
        }
    }

    // BAD: Blocking on async code causes deadlocks
    // public void BadMethod() => DoSomethingAsync().Wait();

    // GOOD: Using Task.WaitAll with cancellation
    public static async Task RunMultipleTasksAsync(CancellationToken ct = default)
    {
        var task1 = Task.Run(() => ComputeSomething(1), ct);
        var task2 = Task.Run(() => ComputeSomething(2), ct);
        var task3 = Task.Run(() => ComputeSomething(3), ct);

        await Task.WhenAll(task1, task2, task3);
    }

    private static int ComputeSomething(int value) => value * 2;

    // GOOD: Using Task.WhenAny for timeout scenarios
    public async Task<string> WithTimeoutAsync(
        Func<Task<string>> operation,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        var delayTask = Task.Delay(Timeout.Infinite, cts.Token);
        var operationTask = operation();

        var completedTask = await Task.WhenAny(operationTask, delayTask);

        if (completedTask == delayTask)
            throw new TimeoutException();

        return await operationTask;
    }

    // GOOD: Using SemaphoreSlim for async throttling
    private readonly SemaphoreSlim _semaphore = new(3); // Max 3 concurrent

    public async Task ProcessWithThrottlingAsync<T>(IEnumerable<T> items, Func<T, Task> process)
    {
        var tasks = items.Select(async item =>
        {
            await _semaphore.WaitAsync();
            try
            {
                await process(item);
            }
            finally
            {
                _semaphore.Release();
            }
        });

        await Task.WhenAll(tasks);
    }

    // GOOD: Proper exception handling in async methods
    public async Task<bool> TryExecuteAsync(Func<Task> operation)
    {
        try
        {
            await operation();
            return true;
        }
        catch (OperationCanceledException)
        {
            // Log cancellation
            return false;
        }
        catch (Exception ex)
        {
            // Log error
            return false;
        }
    }

    // ADVANCED: Asynchronous streams (C# 8+)
    public async IAsyncEnumerable<int> StreamDataAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        for (int i = 0; i < 10; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(100, cancellationToken);
            yield return i;
        }
    }

    // ADVANCED: Parallel async processing with degree of parallelism
    public async Task ProcessInParallelAsync<T>(
        IEnumerable<T> items,
        Func<T, Task> processor,
        int degreeOfParallelism)
    {
        var queue = new Queue<T>(items);
        var tasks = new List<Task>(degreeOfParallelism);

        for (int i = 0; i < degreeOfParallelism; i++)
        {
            tasks.Add(Task.Run(async () =>
            {
                while (true)
                {
                    T item;
                    lock (queue)
                    {
                        if (queue.Count == 0) return;
                        item = queue.Dequeue();
                    }
                    await processor(item);
                }
            }));
        }

        await Task.WhenAll(tasks);
    }
}
