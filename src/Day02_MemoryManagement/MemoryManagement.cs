using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;

namespace Day02_MemoryManagement;

/// <summary>
/// Day 2: Memory Management for Senior Developers
///
/// Learning Objectives:
/// 1. Understanding Stack vs Heap allocation
/// 2. Value types vs Reference types implications
/// 3. Boxing/Unboxing overhead
/// 4. Memory leaks in .NET (event handlers, static collections)
/// 5. Using Span<T> and Memory<T> for zero-allocation operations
/// 6. ArrayPool<T> for reducing allocations
/// 7. IDisposable and finalizers pattern
/// 8. Large Object Heap (LOH) fragmentation
/// </summary>
public static class MemoryManagement
{
    // =============================================
    // 1. VALUE TYPES VS REFERENCE TYPES
    // =============================================

    // Value type (stack allocated, no GC pressure)
    public struct PointStruct
    {
        public double X;
        public double Y;
    }

    // Reference type (heap allocated, GC managed)
    public class PointClass
    {
        public double X;
        public double Y;
    }

    // GOOD: Use struct for small, immutable data
    public readonly struct PointReadOnly
    {
        public readonly double X;
        public readonly double Y;

        public PointReadOnly(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    // AVOID: Boxing (converting value type to reference type)
    public void AvoidBoxing()
    {
        // BAD: Boxing - value type allocated on heap
        object boxed = 42;

        // GOOD: Use generic overload
        ProcessValue(42); // Generic - no boxing
        ProcessObject(boxed); // Boxing occurs
    }

    private void ProcessValue<T>(T value) where T : struct { }
    private void ProcessObject(object obj) { }

    // =============================================
    // 2. SPAN<T> - ZERO ALLOCATION SLICING
    // =============================================

    // GOOD: Using Span<T> for parsing without allocations
    public static int ParseInt(ReadOnlySpan<char> input)
    {
        int result = 0;
        foreach (char c in input)
        {
            if (c < '0' || c > '9')
                throw new FormatException();
            result = result * 10 + (c - '0');
        }
        return result;
    }

    // Usage examples:
    public static void SpanExamples()
    {
        // Span over stack-allocated array
        Span<int> stackArray = stackalloc int[10];

        // Span over heap array (no allocation)
        int[] heapArray = new int[100];
        Span<int> span = heapArray;

        // Slice without allocation
        Span<int> firstFive = span.Slice(0, 5);

        // Parse string without allocation
        string numberString = "12345";
        int number = ParseInt(numberString.AsSpan());
    }

    // GOOD: Using Memory<T> for async scenarios
    public static async Task ProcessLargeDataAsync(byte[] data)
    {
        Memory<byte> memory = data;
        await ProcessChunkAsync(memory.Slice(0, 100));
    }

    private static Task ProcessChunkAsync(Memory<byte> chunk) => Task.CompletedTask;

    // =============================================
    // 3. ARRAYPOOL<T> - REDUCING ALLOCATIONS
    // =============================================

    // GOOD: Rent array from pool instead of allocating
    public static byte[] ProcessWithPool(byte[] input)
    {
        var pool = ArrayPool<byte>.Shared;
        byte[] buffer = pool.Rent(input.Length * 2); // May return larger array

        try
        {
            // Process data
            for (int i = 0; i < input.Length; i++)
                buffer[i] = (byte)(input[i] * 2);

            // Copy to exact-sized result
            byte[] result = new byte[input.Length];
            Array.Copy(buffer, result, input.Length);
            return result;
        }
        finally
        {
            pool.Return(buffer, clearArray: false); // Return to pool
        }
    }

    // ADVANCED: Using ArrayPool with IMemoryOwner<T>
    public sealed class PooledBuffer : IMemoryOwner<byte>, IDisposable
    {
        private byte[]? _buffer;
        private readonly ArrayPool<byte> _pool;

        public PooledBuffer(int minimumLength)
        {
            _pool = ArrayPool<byte>.Shared;
            _buffer = _pool.Rent(minimumLength);
        }

        public Memory<byte> Memory => _buffer;

        public void Dispose()
        {
            if (_buffer != null)
            {
                _pool.Return(_buffer, clearArray: false);
                _buffer = null;
            }
        }
    }

    // =============================================
    // 4. MEMORY LEAK PATTERNS TO AVOID
    // =============================================

    // BAD: Event handler causing memory leak
    public class EventPublisher
    {
        public event EventHandler? SomethingHappened;
        public void Publish() => SomethingHappened?.Invoke(this, EventArgs.Empty);
    }

    public class EventSubscriber
    {
        // This reference prevents garbage collection
        public void Subscribe(EventPublisher publisher)
        {
            publisher.SomethingHappened += HandleEvent;
        }

        private void HandleEvent(object? sender, EventArgs e) { }

        // GOOD: Always unsubscribe
        public void Unsubscribe(EventPublisher publisher)
        {
            publisher.SomethingHappened -= HandleEvent;
        }
    }

    // GOOD: Weak event pattern (alternative approach)
    public class WeakEventSubscriber
    {
        private readonly WeakReference<EventPublisher> _publisherRef;

        public WeakEventSubscriber(EventPublisher publisher)
        {
            _publisherRef = new WeakReference<EventPublisher>(publisher);
            publisher.SomethingHappened += HandleEvent;
        }

        private void HandleEvent(object? sender, EventArgs e)
        {
            // Check if publisher is still alive
            if (_publisherRef.TryGetTarget(out var publisher))
            {
                // Handle event
            }
            else
            {
                // Publisher was GC'd, clean up
                if (sender is EventPublisher pub)
                    pub.SomethingHappened -= HandleEvent;
            }
        }
    }

    // BAD: Static collection growing indefinitely
    public static class BadCache
    {
        private static readonly Dictionary<string, object> _cache = new();

        public static void Add(string key, object value) => _cache[key] = value;
    }

    // GOOD: Using ConcurrentDictionary with size limit
    public static class GoodCache
    {
        private static readonly ConcurrentDictionary<string, object> _cache = new();
        private const int MaxCacheSize = 1000;

        public static void Add(string key, object value)
        {
            // Remove oldest entries if cache is full
            while (_cache.Count >= MaxCacheSize)
            {
                _cache.TryRemove(_cache.Keys.First(), out _);
            }
            _cache[key] = value;
        }
    }

    // BETTER: Use MemoryCache for automatic expiration
    // public static void AddWithExpiration(string key, object value, TimeSpan expiration) { }

    // =============================================
    // 5. IDISPOSABLE PATTERN (BEST PRACTICE)
    // =============================================

    public class DisposableResource : IDisposable
    {
        private bool _disposed = false;
        private IntPtr _nativeResource;
        private Stream? _managedResource;

        public DisposableResource()
        {
            _nativeResource = Marshal.AllocHGlobal(1024);
            _managedResource = new MemoryStream();
        }

        public void DoSomething()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            // Use resources
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    // Dispose managed resources
                    _managedResource?.Dispose();
                }

                // Free unmanaged resources
                if (_nativeResource != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_nativeResource);
                    _nativeResource = IntPtr.Zero;
                }

                _disposed = true;
            }
        }

        // Finalizer only needed if class has unmanaged resources
        ~DisposableResource()
        {
            Dispose(false);
        }
    }

    // =============================================
    // 6. STRING CONCATENATION & MEMORY
    // =============================================

    // BAD: String concatenation in loop
    public static string BadConcatenation(string[] items)
    {
        string result = "";
        foreach (var item in items)
            result += item; // Creates new string each iteration
        return result;
    }

    // GOOD: Using StringBuilder
    public static string GoodConcatenation(string[] items)
    {
        var sb = new StringBuilder();
        foreach (var item in items)
            sb.Append(item);
        return sb.ToString();
    }

    // EXCELLENT: Using string.Create with Span
    public static string ExcellentConcatenation(ReadOnlySpan<string> items)
    {
        // Calculate total length
        int totalLength = 0;
        foreach (var item in items)
            totalLength += item.Length;

        return string.Create(totalLength, items, (span, items) =>
        {
            int position = 0;
            foreach (var item in items)
            {
                item.AsSpan().CopyTo(span.Slice(position));
                position += item.Length;
            }
        });
    }

    // =============================================
    // 7. FINALIZATION AND LARGE OBJECT HEAP
    // =============================================

    // Large objects (>85,000 bytes) go to LOH
    // LOH is NOT compacted by default (causes fragmentation)
    public static byte[] CreateLargeArray() => new byte[100_000]; // LOH

    // GOOD: Use ArrayPool for large temporary arrays
    public static void ProcessLargeArrayWithoutLOH()
    {
        var pool = ArrayPool<byte>.Shared;
        byte[] largeArray = pool.Rent(100_000);

        try
        {
            // Use array
        }
        finally
        {
            pool.Return(largeArray);
        }
    }

    // GOOD: Enable LOH compaction (GC settings)
    // Start: GCSettings.LOHCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
}

// =============================================
// 8. REF STRUCTS (STACK-ONLY TYPES)
// =============================================

// ref struct can only exist on stack (cannot be boxed, cannot be field in class)
public ref struct StackOnlyParser
{
    private readonly ReadOnlySpan<char> _input;

    public StackOnlyParser(ReadOnlySpan<char> input)
    {
        _input = input;
    }

    public ReadOnlySpan<char> ParseNext(char delimiter)
    {
        int index = _input.IndexOf(delimiter);
        if (index < 0)
            return _input;

        return _input.Slice(0, index);
    }

    // ref struct cannot implement interfaces (including IDisposable)
    // But can have Dispose method for using pattern
    public void Dispose() { }
}

// Example ref struct that manages a stack-allocated resource
public ref struct StackArrayScope<T>
{
    private readonly Span<T> _span;
    private bool _returned;

    public StackArrayScope(int length)
    {
        _span = new T[length];
        _returned = false;
    }

    public Span<T> Span => _span;

    public void Dispose()
    {
        if (!_returned)
        {
            _returned = true;
            // Return to pool if needed
        }
    }
}
