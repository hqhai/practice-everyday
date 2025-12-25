using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;

namespace Day12_PerformanceOptimization;

/// <summary>
/// Day 12: Performance Optimization and Benchmarking
///
/// Learning Objectives:
/// 1. Benchmarking with BenchmarkDotNet
/// 2. Memory profiling and GC tuning
/// 3. JIT compilation and optimization
/// 4. Native AOT compilation
/// 5. ValueTask for performance
/// 6. Array pooling and stack allocation
/// 7. SIMD vectorization
/// 8. Caching strategies
/// </summary>

// =============================================
// 1. BENCHMARKING BEST PRACTICES
// =============================================

/*
// Example BenchmarkDotNet benchmark
[MemoryDiagnoser]
[ThreadingDiagnoser]
public class StringBenchmarks
{
    private string[] _data = null!;

    [GlobalSetup]
    public void Setup()
    {
        _data = Enumerable.Range(1, 1000)
            .Select(i => $"Item{i}")
            .ToArray();
    }

    [Benchmark(Baseline = true)]
    public string ConcatWithPlus()
    {
        string result = "";
        foreach (var item in _data)
            result += item;
        return result;
    }

    [Benchmark]
    public string ConcatWithStringBuilder()
    {
        var sb = new StringBuilder();
        foreach (var item in _data)
            sb.Append(item);
        return sb.ToString();
    }

    [Benchmark]
    public string ConcatWithStringCreate()
    {
        return string.Create(_data.Sum(d => d.Length), _data, (span, data) =>
        {
            int pos = 0;
            foreach (var item in data)
            {
                item.AsSpan().CopyTo(span.Slice(pos));
                pos += item.Length;
            }
        });
    }
}

// Run with: dotnet run -c Release
*/

// =============================================
// 2. VALUEOPTIMIZATION AND INLINING
// =============================================

public static class OptimizationHelpers
{
    // AggressiveInlining - force JIT to inline
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FastSquare(int x) => x * x;

    // NoInlining - prevent inlining (useful for debugging)
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void NoInlineMethod()
    {
        Console.WriteLine("This won't be inlined");
    }

    // AggressiveOptimization - hint to optimize
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static double ComputeDistance(double x1, double y1, double x2, double y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    // Unsafe code for performance
    public unsafe static int UnsafeStringLength(string* str)
    {
        // Direct pointer access - bypass bounds checking
        return *str != null ? (*str).Length : 0;
    }
}

// =============================================
// 3. SIMD VECTORIZATION
// =============================================

public static class SimdHelper
{
    // Scalar version (slow)
    public static int SumScalar(int[] array)
    {
        int sum = 0;
        for (int i = 0; i < array.Length; i++)
            sum += array[i];
        return sum;
    }

    // SIMD version (fast - uses CPU vector instructions)
    public static int SumSimd(int[] array)
    {
        int i = 0;
        int sum = 0;
        int vectorSize = Vector<int>.Count;

        // Process vectors
        if (array.Length >= vectorSize)
        {
            var vectorSum = Vector<int>.Zero;

            for (i = 0; i <= array.Length - vectorSize; i += vectorSize)
            {
                var vector = new Vector<int>(array, i);
                vectorSum = Vector.Add(vectorSum, vector);
            }

            // Accumulate vector result
            for (int j = 0; j < vectorSize; j++)
                sum += vectorSum[j];
        }

        // Process remaining elements
        for (; i < array.Length; i++)
            sum += array[i];

        return sum;
    }

    // Alternative using System.Numerics.Tensors.TensorPrimitives (.NET 8+)
    /*
    public static int SumTensorPrimitives(int[] array) =>
        TensorPrimitives.Sum(array);
    */
}

// =============================================
// 4. ARRAY POOLING AND STACK ALLOCATION
// =============================================

public static class ArrayPooling
{
    // BAD: Allocates new array each time
    public static byte[] ProcessBad(byte[] input)
    {
        byte[] buffer = new byte[input.Length * 2];
        // Process...
        return buffer;
    }

    // GOOD: Rent from pool
    public static byte[] ProcessGood(byte[] input)
    {
        var pool = ArrayPool<byte>.Shared;
        byte[] buffer = pool.Rent(input.Length * 2);

        try
        {
            // Process...
            Array.Copy(input, buffer, input.Length);

            // Copy to exact-sized result
            byte[] result = new byte[input.Length * 2];
            Array.Copy(buffer, result, input.Length);
            return result;
        }
        finally
        {
            pool.Return(buffer, clearArray: false);
        }
    }

    // stackalloc for small temporary arrays
    public static int Checksum(ReadOnlySpan<byte> data)
    {
        const int StackAllocThreshold = 256;

        if (data.Length <= StackAllocThreshold)
        {
            return ComputeChecksumStackalloc(data);
        }
        else
        {
            return ComputeChecksumPooled(data);
        }
    }

    private static int ComputeChecksumStackalloc(ReadOnlySpan<byte> data)
    {
        Span<byte> buffer = stackalloc byte[16];
        // Use buffer for computation
        return data.Length;
    }

    private static int ComputeChecksumPooled(ReadOnlySpan<byte> data)
    {
        var pool = ArrayPool<byte>.Shared;
        byte[] buffer = pool.Rent(16);

        try
        {
            return data.Length;
        }
        finally
        {
            pool.Return(buffer);
        }
    }
}

// =============================================
// 5. STRING PERFORMANCE
// =============================================

public static class StringOptimizations
{
    // GOOD: Use spans instead of substrings
    public static string[] SplitBySpan(ReadOnlySpan<char> input, char delimiter)
    {
        var parts = new List<string>();
        int start = 0;

        while (true)
        {
            int index = input.Slice(start).IndexOf(delimiter);
            if (index < 0)
            {
                parts.Add(input.Slice(start).ToString());
                break;
            }

            parts.Add(input.Slice(start, index).ToString());
            start += index + 1;
        }

        return parts.ToArray();
    }

    // GOOD: Compare with spans
    public static bool StartsWithSpan(string text, string prefix) =>
        text.AsSpan().StartsWith(prefix.AsSpan(), StringComparison.OrdinalIgnoreCase);

    // GOOD: Use stackalloc for small string operations
    public static bool IsValidHex(ReadOnlySpan<char> value)
    {
        if (value.Length == 0 || value.Length > 8)
            return false;

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool isHex = (c >= '0' && c <= '9') ||
                        (c >= 'a' && c <= 'f') ||
                        (c >= 'A' && c <= 'F');

            if (!isHex)
                return false;
        }

        return true;
    }

    // GOOD: Use string.Create for complex operations
    public static string ReverseWithCreate(string input)
    {
        return string.Create(input.Length, input, (span, str) =>
        {
            int i = 0;
            int j = span.Length - 1;

            while (i < j)
            {
                span[i] = str[j];
                span[j] = str[i];
                i++;
                j--;
            }
        });
    }
}

// =============================================
// 6. CACHING STRATEGIES
// =============================================

public interface ICache<TKey, TValue> where TKey : notnull
{
    TValue? Get(TKey key);
    void Set(TKey key, TValue value);
    void Remove(TKey key);
}

// Memory cache with size-based eviction
public class MemoryCache<TKey, TValue> : ICache<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, CacheEntry> _cache = new();
    private readonly LinkedList<TKey> _lruList = new();
    private readonly int _maxSize;
    private readonly object _lock = new();

    public MemoryCache(int maxSize)
    {
        _maxSize = maxSize;
    }

    public TValue? Get(TKey key)
    {
        lock (_lock)
        {
            if (_cache.TryGetValue(key, out var entry))
            {
                // Move to front (most recently used)
                _lruList.Remove(key);
                _lruList.AddFirst(key);

                if (entry.ExpiresAt < DateTime.UtcNow)
                {
                    Remove(key);
                    return default;
                }

                return entry.Value;
            }
            return default;
        }
    }

    public void Set(TKey key, TValue value, TimeSpan? ttl = null)
    {
        lock (_lock)
        {
            // Remove existing entry
            if (_cache.ContainsKey(key))
            {
                _lruList.Remove(key);
            }

            // Evict if necessary
            while (_cache.Count >= _maxSize && _lruList.Count > 0)
            {
                var lruKey = _lruList.Last!.Value;
                Remove(lruKey);
            }

            var entry = new CacheEntry
            {
                Value = value,
                ExpiresAt = ttl.HasValue ? DateTime.UtcNow.Add(ttl.Value) : DateTime.MaxValue
            };

            _cache[key] = entry;
            _lruList.AddFirst(key);
        }
    }

    public void Remove(TKey key)
    {
        lock (_lock)
        {
            if (_cache.Remove(key))
            {
                _lruList.Remove(key);
            }
        }
    }

    private class CacheEntry
    {
        public TValue? Value { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}

// =============================================
// 7. OBJECT POOLING
// =============================================

public interface IObjectPool<T> where T : class
{
    T Rent();
    void Return(T obj);
}

public class ObjectPool<T> : IObjectPool<T> where T : class
{
    private readonly ConcurrentBag<T> _objects;
    private readonly Func<T> _factory;
    private readonly Action<T>? _reset;
    private readonly int _maxSize;

    public ObjectPool(Func<T> factory, Action<T>? reset = null, int maxSize = 100)
    {
        _factory = factory;
        _reset = reset;
        _maxSize = maxSize;
        _objects = new ConcurrentBag<T>();
    }

    public T Rent()
    {
        if (_objects.TryTake(out var item))
            return item;

        return _factory();
    }

    public void Return(T obj)
    {
        if (_objects.Count < _maxSize)
        {
            _reset?.Invoke(obj);
            _objects.Add(obj);
        }
    }
}

// Usage example for StringBuilder pool
public static class StringBuilderPool
{
    private static readonly ObjectPool<StringBuilder> _pool = new(
        () => new StringBuilder(256),
        sb => sb.Clear(),
        maxSize: Environment.ProcessorCount * 2);

    public static string RentAndReturn(Action<StringBuilder> action)
    {
        var sb = _pool.Rent();
        try
        {
            action(sb);
            return sb.ToString();
        }
        finally
        {
            _pool.Return(sb);
        }
    }
}

// =============================================
// 8. PERFORMANCE MONITORING
// =============================================

public class PerformanceMonitor
{
    private readonly ActivitySource _activitySource;
    private readonly Meter _meter;
    private readonly Counter<int> _operationCounter;
    private readonly Histogram<double> _operationDuration;

    public PerformanceMonitor()
    {
        _activitySource = new ActivitySource("MyApp");
        _meter = new Meter("MyApp");

        _operationCounter = _meter.CreateCounter<int>(
            "operations.count",
            description: "Number of operations performed");

        _operationDuration = _meter.CreateHistogram<double>(
            "operations.duration",
            unit: "ms",
            description: "Operation duration in milliseconds");
    }

    public T Execute<T>(string operationName, Func<T> func)
    {
        using var activity = _activitySource.StartActivity(operationName);

        var sw = Stopwatch.StartNew();
        try
        {
            var result = func();
            _operationCounter.Add(1, new KeyValuePair<string, object?>("operation", operationName));
            return result;
        }
        finally
        {
            var duration = sw.ElapsedMilliseconds;
            _operationDuration.Record(
                duration,
                new KeyValuePair<string, object?>("operation", operationName));

            activity?.SetTag("duration_ms", duration);
        }
    }

    public async Task<T> ExecuteAsync<T>(string operationName, Func<Task<T>> func)
    {
        using var activity = _activitySource.StartActivity(operationName);

        var sw = Stopwatch.StartNew();
        try
        {
            var result = await func();
            _operationCounter.Add(1, new KeyValuePair<string, object?>("operation", operationName));
            return result;
        }
        finally
        {
            var duration = sw.ElapsedMilliseconds;
            _operationDuration.Record(
                duration,
                new KeyValuePair<string, object?>("operation", operationName));

            activity?.SetTag("duration_ms", duration);
        }
    }
}

// =============================================
// 9. LAZY INITIALIZATION
// =============================================

public class LazyInitialization
{
    // Lazy<T> is thread-safe by default
    private readonly Lazy<ExpensiveObject> _lazyObject = new(() => new ExpensiveObject());

    public ExpensiveObject ExpensiveObject => _lazyObject.Value;

    // Lazy with LazyThreadSafetyMode
    private readonly Lazy<ExpensiveObject> _lazyNoLock = new(
        () => new ExpensiveObject(),
        LazyThreadSafetyMode.PublicationOnly); // Multiple threads can initialize, first wins

    // Async lazy initialization
    private readonly AsyncLazy<ExpensiveObject> _asyncLazy = new(async () =>
    {
        await Task.Delay(100); // Simulate async initialization
        return new ExpensiveObject();
    });
}

public class AsyncLazy<T>
{
    private readonly Lazy<Task<T>> _instance;

    public AsyncLazy(Func<Task<T>> factory)
    {
        _instance = new Lazy<Task<T>>(() => Task.Run(factory));
    }

    public Task<T> Value => _instance.Value;
}

public class ExpensiveObject
{
    public ExpensiveObject()
    {
        // Expensive initialization
    }
}

// =============================================
// 10. SPECIALIZED COLLECTIONS FOR PERFORMANCE
// =============================================

public static class CollectionOptimizations
{
    // For small collections, use struct-based alternatives
    public static int SumWithValueList(List<int> values)
    {
        int sum = 0;
        foreach (var value in values)
            sum += value;
        return sum;
    }

    // For immutable scenarios, use ImmutableArray
    public static int SumWithImmutableArray(ImmutableArray<int> values)
    {
        int sum = 0;
        foreach (var value in values)
            sum += value;
        return sum;
    }

    // For frequently searched collections, use frozen dictionary (.NET 8+)
    public static bool LookupFrozen(System.Collections.Frozen.FrozenDictionary<string, int> dict, string key) =>
        dict.TryGetValue(key, out _);

    // For index-heavy operations, use arrays instead of lists
    public static int ProcessInPlace(int[] data)
    {
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = data[i] * 2;
        }
        return data.Sum();
    }
}

// =============================================
// 11. REF STRUCT FOR PERFORMANCE
// =============================================

public ref struct StackOnlyParser
{
    private readonly ReadOnlySpan<char> _input;
    private int _position;

    public StackOnlyParser(ReadOnlySpan<char> input)
    {
        _input = input;
        _position = 0;
    }

    public bool TryReadLine(out ReadOnlySpan<char> line)
    {
        int start = _position;
        int length = 0;

        while (_position < _input.Length)
        {
            char c = _input[_position++];
            if (c == '\n')
            {
                line = _input.Slice(start, length);
                return true;
            }
            length++;
        }

        if (length > 0)
        {
            line = _input.Slice(start, length);
            return true;
        }

        line = default;
        return false;
    }
}
