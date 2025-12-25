using System.Collections.Frozen;

namespace Day07_CollectionsAndDataStructures;

/// <summary>
/// Day 7: Advanced Collections and Data Structures
///
/// Learning Objectives:
/// 1. Choosing the right collection for the job
/// 2. FrozenDictionary/FrozenSet (.NET 8+)
/// 3. PriorityQueue (.NET 6+)
/// 4. Immutable collections
/// 5. Custom comparers for dictionaries
/// 6. Circular buffers
/// 7. Bloom filters
/// 8. LRU Cache implementation
/// </summary>
public static class CollectionsAndDataStructures
{
    // =============================================
    // 1. COLLECTION SELECTION GUIDE
    // =============================================

    // List<T>: Fast access by index, slow insertion/removal in middle
    // LinkedList<T>: Fast insertion/removal, slow index access
    // Dictionary<K,V>: Fast key lookup, unordered
    // SortedDictionary<K,V>: Ordered lookup, slower than Dictionary
    // HashSet<T>: Fast membership testing, unique values
    // Queue<T>: FIFO
    // Stack<T>: LIFO
    // PriorityQueue<TElement,TPriority>: Priority-based processing

    // =============================================
    // 2. FROZEN DICTIONARY (.NET 8+)
    // =============================================

    public class MessageProcessor
    {
        // FrozenDictionary is optimized for read-heavy scenarios
        // Build once, read many - faster than regular Dictionary
        private static readonly FrozenDictionary<string, MessageType> _messageTypes;

        static MessageProcessor()
        {
            var types = new Dictionary<string, MessageType>
            {
                ["INFO"] = MessageType.Info,
                ["WARN"] = MessageType.Warning,
                ["ERROR"] = MessageType.Error,
                ["DEBUG"] = MessageType.Debug,
                ["FATAL"] = MessageType.Fatal
            };

            _messageTypes = types.ToFrozenDictionary();
        }

        public MessageType ParseMessageType(string type) =>
            _messageTypes.TryGetValue(type.ToUpper(), out var result)
                ? result
                : MessageType.Unknown;
    }

    public enum MessageType { Unknown, Info, Warning, Error, Debug, Fatal }

    // =============================================
    // 3. PRIORITY QUEUE (.NET 6+)
    // =============================================

    public class TaskScheduler
    {
        private readonly PriorityQueue<ScheduledTask, int> _queue = new();

        public void Schedule(ScheduledTask task, int priority)
        {
            // Lower number = higher priority
            _queue.Enqueue(task, priority);
        }

        public ScheduledTask? GetNext()
        {
            return _queue.TryDequeue(out var task, out _) ? task : null;
        }

        public IEnumerable<ScheduledTask> GetPendingTasks()
        {
            // Note: This doesn't respect priority order
            while (_queue.TryDequeue(out var task, out _))
            {
                yield return task;
            }
        }
    }

    public record ScheduledTask(string Name, Action Action);

    // Usage example:
    // var scheduler = new TaskScheduler();
    // scheduler.Schedule(new ScheduledTask("Task1", () => {}), priority: 3);
    // scheduler.Schedule(new ScheduledTask("Task2", () => {}), priority: 1); // Higher priority
    // var next = scheduler.GetNext(); // Returns Task2

    // =============================================
    // 4. IMMUTABLE COLLECTIONS
    // =============================================

    public class ImmutableUsage
    {
        // Immutable arrays - built once, never changed
        private static readonly ImmutableArray<string> _daysOfWeek = ImmutableArray.Create(
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday");

        // Immutable dictionary - thread-safe without locks
        private ImmutableDictionary<string, int> _scores = ImmutableDictionary<string, int>.Empty;

        public void UpdateScore(string player, int score)
        {
            // Creates a new dictionary, original unchanged
            ImmutableInterlocked.Update(ref _scores, scores =>
                scores.SetItem(player, score));
        }

        public int GetScore(string player) =>
            _scores.TryGetValue(player, out var score) ? score : 0;

        // Immutable stack - efficient prepend operations
        private static ImmutableList<int> PrependRange(IEnumerable<int> values)
        {
            var list = ImmutableList<int>.Empty;
            foreach (var value in values)
            {
                list = list.Add(value); // Efficient - structural sharing
            }
            return list;
        }
    }

    // =============================================
    // 5. CUSTOM COMPARERS
    // =============================================

    public class StringLengthComparer : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y)
        {
            if (x == y) return true;
            if (x == null || y == null) return false;
            return x.Length == y.Length;
        }

        public int GetHashCode(string obj) => obj.Length.GetHashCode();
    }

    public class CaseInsensitiveStringComparer : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y) =>
            string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(string obj) =>
            obj.ToUpperInvariant().GetHashCode();
    }

    public class TupleComparer<T1, T2> : IEqualityComparer<(T1, T2)>
    {
        public bool Equals((T1, T2) x, (T1, T2) y) =>
            EqualityComparer<T1>.Default.Equals(x.Item1, y.Item1) &&
            EqualityComparer<T2>.Default.Equals(x.Item2, y.Item2);

        public int GetHashCode((T1, T2) obj) =>
            HashCode.Combine(obj.Item1, obj.Item2);
    }

    // Usage:
    // var dict = new Dictionary<string, int>(new CaseInsensitiveStringComparer());
    // dict["Hello"] = 1;
    // Console.WriteLine(dict["hello"]); // Returns 1

    // =============================================
    // 6. CIRCULAR BUFFER
    // =============================================

    public class CircularBuffer<T>
    {
        private readonly T[] _buffer;
        private int _head = 0;
        private int _tail = 0;
        private int _count = 0;

        public CircularBuffer(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentException("Capacity must be positive", nameof(capacity));
            _buffer = new T[capacity];
        }

        public int Capacity => _buffer.Length;
        public int Count => _count;
        public bool IsFull => _count == _buffer.Length;
        public bool IsEmpty => _count == 0;

        public void Add(T item)
        {
            _buffer[_tail] = item;
            _tail = (_tail + 1) % _buffer.Length;

            if (_count == _buffer.Length)
                _head = (_head + 1) % _buffer.Length; // Overwrite oldest
            else
                _count++;
        }

        public T Peek()
        {
            if (_count == 0)
                throw new InvalidOperationException("Buffer is empty");
            return _buffer[_head];
        }

        public T Remove()
        {
            if (_count == 0)
                throw new InvalidOperationException("Buffer is empty");

            var item = _buffer[_head];
            _head = (_head + 1) % _buffer.Length;
            _count--;
            return item;
        }

        public IEnumerable<T> GetAll()
        {
            for (int i = 0; i < _count; i++)
            {
                yield return _buffer[(_head + i) % _buffer.Length];
            }
        }
    }

    // =============================================
    // 7. LRU CACHE (Least Recently Used)
    // =============================================

    public class LRUCache<TKey, TValue> where TKey : notnull
    {
        private readonly int _capacity;
        private readonly Dictionary<TKey, LinkedListNode<CacheItem>> _cache;
        private readonly LinkedList<CacheItem> _lruList;

        public LRUCache(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentException("Capacity must be positive", nameof(capacity));

            _capacity = capacity;
            _cache = new Dictionary<TKey, LinkedListNode<CacheItem>>();
            _lruList = new LinkedList<CacheItem>();
        }

        public int Count => _cache.Count;

        public bool TryGet(TKey key, out TValue? value)
        {
            if (_cache.TryGetValue(key, out var node))
            {
                // Move to front (most recently used)
                _lruList.Remove(node);
                _lruList.AddFirst(node);

                value = node.Value.Value;
                return true;
            }

            value = default;
            return false;
        }

        public void Set(TKey key, TValue value)
        {
            if (_cache.TryGetValue(key, out var node))
            {
                // Update existing
                node.Value.Value = value;
                _lruList.Remove(node);
                _lruList.AddFirst(node);
            }
            else
            {
                // Add new
                if (_cache.Count >= _capacity)
                {
                    // Remove least recently used
                    var lru = _lruList.Last!;
                    _cache.Remove(lru.Value.Key);
                    _lruList.RemoveLast();
                }

                var newItem = new CacheItem(key, value);
                var newNode = _lruList.AddFirst(newItem);
                _cache[key] = newNode;
            }
        }

        public void Invalidate(TKey key)
        {
            if (_cache.TryGetValue(key, out var node))
            {
                _cache.Remove(key);
                _lruList.Remove(node);
            }
        }

        public void Clear()
        {
            _cache.Clear();
            _lruList.Clear();
        }

        private record CacheItem(TKey Key, TValue Value);
    }

    // =============================================
    // 8. BLOOM FILTER (PROBABILISTIC DATA STRUCTURE)
    // =============================================

    public class BloomFilter
    {
        private readonly BitArray _bitArray;
        private readonly int _hashFunctionCount;
        private readonly HashFunction[] _hashFunctions;

        public BloomFilter(int expectedItemCount, double falsePositiveProbability = 0.01)
        {
            // Calculate optimal size and hash count
            var size = CalculateSize(expectedItemCount, falsePositiveProbability);
            _bitArray = new BitArray(size);
            _hashFunctionCount = CalculateHashCount(size, expectedItemCount);
            _hashFunctions = CreateHashFunctions(_hashFunctionCount);
        }

        public void Add(string item)
        {
            foreach (var hash in _hashFunctions)
            {
                var index = hash(item) % _bitArray.Count;
                _bitArray[(int)index] = true;
            }
        }

        public bool MightContain(string item)
        {
            foreach (var hash in _hashFunctions)
            {
                var index = hash(item) % _bitArray.Count;
                if (!_bitArray[(int)index])
                    return false; // Definitely not in set
            }
            return true; // Probably in set
        }

        private static int CalculateSize(int n, double p) =>
            (int)Math.Ceiling(-(n * Math.Log(p)) / (Math.Log(2) * Math.Log(2)));

        private static int CalculateHashCount(int m, int n) =>
            (int)Math.Ceiling((m / (double)n) * Math.Log(2));

        private static HashFunction[] CreateHashFunctions(int count)
        {
            var functions = new HashFunction[count];
            var random = new Random(42); // Fixed seed for reproducibility

            for (int i = 0; i < count; i++)
            {
                var seed = random.Next();
                functions[i] = item =>
                {
                    // Simple hash using different seeds
                    var hash = seed;
                    foreach (var c in item)
                        hash = hash * 31 + c;
                    return Math.Abs(hash);
                };
            }

            return functions;
        }

        private delegate int HashFunction(string item);
    }

    // =============================================
    // 9. TRIE (PREFIX TREE)
    // =============================================

    public class Trie
    {
        private readonly TrieNode _root = new();

        public void Insert(string word)
        {
            var node = _root;
            foreach (var c in word)
            {
                if (!node.Children.ContainsKey(c))
                    node.Children[c] = new TrieNode();
                node = node.Children[c];
            }
            node.IsEndOfWord = true;
        }

        public bool Search(string word)
        {
            var node = FindNode(word);
            return node?.IsEndOfWord ?? false;
        }

        public bool StartsWith(string prefix)
        {
            return FindNode(prefix) != null;
        }

        public IEnumerable<string> GetWordsWithPrefix(string prefix)
        {
            var node = FindNode(prefix);
            if (node == null)
                yield break;

            var stack = new Stack<(TrieNode, string)>();
            stack.Push((node, prefix));

            while (stack.Count > 0)
            {
                var (current, currentPrefix) = stack.Pop();

                if (current.IsEndOfWord)
                    yield return currentPrefix;

                foreach (var (childChar, childNode) in current.Children)
                    stack.Push((childNode, currentPrefix + childChar));
            }
        }

        private TrieNode? FindNode(string prefix)
        {
            var node = _root;
            foreach (var c in prefix)
            {
                if (!node.Children.TryGetValue(c, out var child))
                    return null;
                node = child;
            }
            return node;
        }

        private class TrieNode
        {
            public Dictionary<char, TrieNode> Children { get; } = new();
            public bool IsEndOfWord { get; set; }
        }
    }

    // =============================================
    // 10. RING BUFFER (LOCK-FREE SINGLE PRODUCER/CONSUMER)
    // =============================================

    public class RingBuffer<T> where T : class?
    {
        private readonly T?[] _buffer;
        private int _writeIndex = 0;
        private int _readIndex = 0;

        public RingBuffer(int capacity)
        {
            if (capacity <= 0 || (capacity & (capacity - 1)) != 0)
                throw new ArgumentException("Capacity must be a power of 2", nameof(capacity));

            _buffer = new T[capacity];
            Capacity = capacity;
            Mask = capacity - 1;
        }

        public int Capacity { get; }
        public int Mask { get; }

        public bool TryWrite(T item)
        {
            var nextWriteIndex = (_writeIndex + 1) & Mask;

            if (nextWriteIndex == _readIndex)
                return false; // Buffer full

            _buffer[_writeIndex] = item;
            _writeIndex = nextWriteIndex;
            return true;
        }

        public bool TryRead(out T? item)
        {
            if (_readIndex == _writeIndex)
            {
                item = default;
                return false; // Buffer empty
            }

            item = _buffer[_readIndex];
            _buffer[_readIndex] = default; // Help GC
            _readIndex = (_readIndex + 1) & Mask;
            return true;
        }

        public int Count
        {
            get
            {
                var diff = _writeIndex - _readIndex;
                return diff >= 0 ? diff : diff + Capacity;
            }
        }
    }

    // =============================================
    // 11. SKIP LIST (PROBABILISTIC ALTERNATIVE TO BALANCED TREES)
    // =============================================

    public class SkipList<TKey, TValue> where TKey : IComparable<TKey>
    {
        private readonly double _probability = 0.5;
        private readonly Random _random = new();
        private SkipListNode? _head;
        private int _level = 0;

        public SkipList()
        {
            _head = new SkipListNode(default!, default!, 0);
        }

        public void Add(TKey key, TValue value)
        {
            var update = new SkipListNode?[MaxLevel];
            var current = _head;

            // Find insertion point
            for (int i = _level; i >= 0; i--)
            {
                while (current!.Forward[i] != null &&
                       current.Forward[i]!.Key.CompareTo(key) < 0)
                    current = current.Forward[i];
                update[i] = current;
            }

            current = current!.Forward[0];

            if (current?.Key.CompareTo(key) == 0)
            {
                // Key exists, update value
                current.Value = value;
            }
            else
            {
                // Create new node with random level
                var newNodeLevel = RandomLevel();
                var newNode = new SkipListNode(key, value, newNodeLevel);

                // Update head level if needed
                if (newNodeLevel > _level)
                {
                    for (int i = _level + 1; i <= newNodeLevel; i++)
                        update[i] = _head;
                    _level = newNodeLevel;
                }

                // Update forward pointers
                for (int i = 0; i <= newNodeLevel; i++)
                {
                    newNode.Forward[i] = update[i]!.Forward[i];
                    update[i]!.Forward[i] = newNode;
                }
            }
        }

        public bool TryGetValue(TKey key, out TValue? value)
        {
            var current = _head;

            for (int i = _level; i >= 0; i--)
            {
                while (current!.Forward[i] != null &&
                       current.Forward[i]!.Key.CompareTo(key) < 0)
                    current = current.Forward[i];
            }

            current = current!.Forward[0];

            if (current?.Key.CompareTo(key) == 0)
            {
                value = current.Value;
                return true;
            }

            value = default;
            return false;
        }

        private const int MaxLevel = 16;

        private int RandomLevel()
        {
            int level = 0;
            while (_random.NextDouble() < _probability && level < MaxLevel)
                level++;
            return level;
        }

        private class SkipListNode
        {
            public TKey Key { get; }
            public TValue Value { get; set; }
            public SkipListNode?[] Forward { get; }

            public SkipListNode(TKey key, TValue value, int level)
            {
                Key = key;
                Value = value;
                Forward = new SkipListNode?[level + 1];
            }
        }
    }
}
