using System.Text.RegularExpressions;

namespace Day04_LINQPerformance;

/// <summary>
/// Day 4: LINQ Performance and Optimization
///
/// Learning Objectives:
/// 1. Deferred vs Immediate execution
/// 2. Multiple enumeration issues
/// 3. LINQ to Objects vs LINQ to SQL/EF performance
/// 4. Choosing the right collection type
/// 5. Using Span<T> for high-performance scenarios
/// 6. Parallel LINQ (PLINQ)
/// 7. Common LINQ performance pitfalls
/// </summary>
public static class LINQPerformance
{
    // =============================================
    // 1. DEFERRED VS IMMEDIATE EXECUTION
    // =============================================

    // Deferred execution: query executes when enumerated
    public static IEnumerable<int> GetEvenNumbers(IEnumerable<int> numbers)
    {
        return numbers.Where(n => n % 2 == 0); // Not executed yet!
    }

    // Immediate execution with ToList()
    public static List<int> GetEvenNumbersImmediately(IEnumerable<int> numbers)
    {
        return numbers.Where(n => n % 2 == 0).ToList(); // Executes now
    }

    // Example of deferred execution gotcha:
    public static void DeferredExecutionGotcha()
    {
        var numbers = new List<int> { 1, 2, 3, 4, 5 };

        var query = numbers.Where(n => n > 3); // Query defined, not executed

        numbers.Add(6); // Modifying source after query definition

        // Query executes NOW - includes the newly added 6
        var result = query.ToList(); // Result: 4, 5, 6
    }

    // =============================================
    // 2. MULTIPLE ENUMERATION PITFALL
    // =============================================

    // BAD: Multiple enumeration of IEnumerable
    public static void BadMultipleEnumeration(IEnumerable<int> numbers)
    {
        // First enumeration
        var count = numbers.Count();

        // Second enumeration - may cause database query twice!
        var first = numbers.First();

        // Third enumeration
        var sum = numbers.Sum();
    }

    // GOOD: Materialize once, reuse
    public static void GoodMultipleEnumeration(IEnumerable<int> numbers)
    {
        var materialized = numbers.ToList(); // Single enumeration

        var count = materialized.Count;
        var first = materialized.First;
        var sum = materialized.Sum;
    }

    // =============================================
    // 3. CHOOSING THE RIGHT LINQ OPERATORS
    // =============================================

    // SCENARIO: Checking if collection has elements

    // BAD: Uses more memory
    public static bool HasElements_Bad<T>(IEnumerable<T> source) =>
        source.ToList().Count > 0;

    // GOOD: Efficient - stops at first element
    public static bool HasElements_Good<T>(IEnumerable<T> source) =>
        source.Any();

    // SCENARIO: Getting first element or default

    // GOOD: FirstOrDefault() is efficient for IEnumerable
    public static T? GetFirstOrEmpty<T>(IEnumerable<T> source) =>
        source.FirstOrDefault();

    // SCENARIO: Getting single element

    // BAD: Multiple enumeration
    public static T? GetSingle_Bad<T>(IEnumerable<T> source) =>
        source.Count() == 1 ? source.First() : default;

    // GOOD: SingleOrDefault does it in one pass
    public static T? GetSingle_Good<T>(IEnumerable<T> source) =>
        source.SingleOrDefault();

    // =============================================
    // 4. PERFORMANCE COMPARISON: INDEXER VS LINQ
    // =============================================

    public static int FindValue_ByIndexer(List<int> list, int value)
    {
        // O(n) but with minimal overhead
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
                return i;
        }
        return -1;
    }

    public static int FindValue_ByLINQ(List<int> list, int value)
    {
        // O(n) with delegate overhead
        return list.FindIndex(x => x == value);
    }

    // SCENARIO: Dictionary lookup vs LINQ

    // BAD: O(n) - linear search
    public static string? GetValue_LINQ(List<KeyValuePair<string, string>> list, string key) =>
        list.FirstOrDefault(x => x.Key == key).Value;

    // GOOD: O(1) - hash lookup
    public static string? GetValue_Dictionary(Dictionary<string, string> dict, string key) =>
        dict.TryGetValue(key, out var value) ? value : null;

    // =============================================
    // 5. OPTIMIZING WHERE CLAUSES
    // =============================================

    public record User(int Id, string Name, bool IsActive, DateTime CreatedAt);

    // BAD: Multiple Where clauses (multiple enumerations when chained)
    public static IEnumerable<User> FilterUsers_Bad(List<User> users)
    {
        return users
            .Where(u => u.IsActive)
            .Where(u => u.CreatedAt > DateTime.UtcNow.AddYears(-1))
            .Where(u => u.Name.StartsWith("A"));
    }

    // GOOD: Single Where with combined condition
    public static IEnumerable<User> FilterUsers_Good(List<User> users)
    {
        return users.Where(u =>
            u.IsActive &&
            u.CreatedAt > DateTime.UtcNow.AddYears(-1) &&
            u.Name.StartsWith("A"));
    }

    // =============================================
    // 6. SELECTMANY vs NESTED LOOPS
    // =============================================

    public record Order(int Id, List<OrderItem> Items);
    public record OrderItem(string Product, int Quantity);

    // BAD: Nested foreach loops
    public static List<OrderItem> GetAllItems_Bad(List<Order> orders)
    {
        var result = new List<OrderItem>();
        foreach (var order in orders)
        {
            foreach (var item in order.Items)
            {
                result.Add(item);
            }
        }
        return result;
    }

    // GOOD: SelectMany
    public static List<OrderItem> GetAllItems_Good(List<Order> orders) =>
        orders.SelectMany(o => o.Items).ToList();

    // =============================================
    // 7. USING INDEX WITH LINQ (C# 8.0+)
    // =============================================

    // BAD: Using Select with index then Where
    public static IEnumerable<string> TakeThirdItems_Bad(List<string> items) =>
        items.Select((item, index) => new { item, index })
             .Where(x => x.index % 3 == 2)
             .Select(x => x.item);

    // GOOD: Direct access with loop for this scenario
    public static List<string> TakeThirdItems_Good(List<string> items)
    {
        var result = new List<string>();
        for (int i = 2; i < items.Count; i += 3)
        {
            result.Add(items[i]);
        }
        return result;
    }

    // =============================================
    // 8. PARALLEL LINQ (PLINQ)
    // =============================================

    // Use PLINQ for CPU-bound operations on large collections
    public static int[] ProcessLargeCollection_Plinq(int[] data)
    {
        return data
            .AsParallel() // Enable parallel processing
            .AsOrdered()  // Preserve original order (adds overhead)
            .Select(x => ExpensiveOperation(x))
            .ToArray();
    }

    public static int[] ProcessLargeCollection_PlinqUnordered(int[] data)
    {
        return data
            .AsParallel() // Enable parallel processing
            // No AsOrdered() - faster, but order not preserved
            .Select(x => ExpensiveOperation(x))
            .OrderBy(x => x) // Sort at the end if needed
            .ToArray();
    }

    // With degree of parallelism and cancellation
    public static int[] ProcessWithCancellation(
        int[] data,
        CancellationToken cancellationToken)
    {
        return data
            .AsParallel()
            .WithDegreeOfParallelism(Environment.ProcessorCount)
            .WithCancellation(cancellationToken)
            .Select(x => ExpensiveOperation(x))
            .ToArray();
    }

    private static int ExpensiveOperation(int x)
    {
        // Simulate CPU-intensive work
        Thread.SpinWait(1000);
        return x * 2;
    }

    // CAUTION: PLINQ is NOT faster for I/O or simple operations
    public static void PlinqUsageGuidelines()
    {
        var items = Enumerable.Range(1, 10000).ToList();

        // GOOD: CPU-bound operations benefit from PLINQ
        var processed1 = items.AsParallel()
                              .Select(x => x * x) // Too simple - PLINQ overhead > benefit
                              .ToList();

        // BETTER: Use PLINQ for expensive operations
        var processed2 = items.AsParallel()
                              .Select(x => Math.Sqrt(x) * Math.Sin(x))
                              .ToList();

        // BAD: Don't use PLINQ for I/O operations
        // var urls = new List<string>();
        // var results = urls.AsParallel().Select(Download).ToList(); // Wrong!
    }

    // =============================================
    // 9. LOOKUP VS DICTIONARY VS GROUPBY
    // =============================================

    public record Student(string Name, string Grade);

    // BAD: GroupBy - creates groups in memory
    public static Dictionary<string, List<Student>> GroupByGrade_Bad(List<Student> students) =>
        students.GroupBy(s => s.Grade)
                .ToDictionary(g => g.Key, g => g.ToList());

    // GOOD: Use Lookup when you only need to query, not modify
    public static ILookup<string, Student> GroupByGrade_Lookup(List<Student> students) =>
        students.ToLookup(s => s.Grade);

    // Lookup usage example
    public static List<Student> GetStudentsByGrade(ILookup<string, Student> lookup, string grade) =>
        lookup[grade].ToList();

    // =============================================
    // 10. AVOIDING LINQ IN HOT PATHS
    // =============================================

    // BAD: LINQ allocation in tight loop
    public static double SumSquared_LINQ(List<double> values)
    {
        double sum = 0;
        foreach (var value in values)
        {
            // This allocates an enumerator on every iteration!
            sum += values.Where(v => v > 0).Sum(v => v * v);
        }
        return sum;
    }

    // GOOD: Direct computation
    public static double SumSquared_Direct(List<double> values)
    {
        double sum = 0;
        foreach (var value in values)
        {
            if (value > 0)
                sum += value * value;
        }
        return sum;
    }

    // =============================================
    // 11. USING SPAN<T> INSTEAD OF LINQ FOR STRINGS
    // =============================================

    // BAD: LINQ creates allocations
    public static string ReverseString_LINQ(string input) =>
        new string(input.Reverse().ToArray());

    // GOOD: Zero-allocation with Span
    public static string ReverseString_Span(string input)
    {
        var span = input.ToCharArray().AsSpan();
        span.Reverse();
        return new string(span);
    }

    // BAD: Multiple string allocations
    public static string TrimAndUpper_LINQ(string input)
    {
        return new string(input.Trim().Select(char.ToUpper).ToArray());
    }

    // GOOD: Single allocation
    public static string TrimAndUpper_Span(string input)
    {
        return string.Create(input.Length, input, (span, str) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                span[i] = char.ToUpperInvariant(str[i]);
            }
        }).Trim();
    }

    // =============================================
    // 12. LINQ WITH REGEX PRE-COMPILATION
    // =============================================

    // BAD: Compiling regex on every call
    public static IEnumerable<string> ExtractEmails_Bad(List<string> texts)
    {
        var pattern = @"[\w.-]+@[\w.-]+\.\w+";
        return texts.Where(t => Regex.IsMatch(t, pattern));
    }

    // GOOD: Pre-compiled regex
    private static readonly Regex EmailRegex = new(
        @"[\w.-]+@[\w.-]+\.\w+",
        RegexOptions.Compiled);

    public static IEnumerable<string> ExtractEmails_Good(List<string> texts)
    {
        return texts.Where(t => EmailRegex.IsMatch(t));
    }

    // =============================================
    // 13. PERFORMANCE BENCHMARK EXAMPLES
    // =============================================

    public static void PerformanceExample()
    {
        var users = Enumerable.Range(1, 10000)
            .Select(i => new User(i, $"User{i}", i % 2 == 0, DateTime.UtcNow))
            .ToList();

        // Scenario 1: Filter then project
        var result1 = users
            .Where(u => u.IsActive)
            .Select(u => u.Name)
            .ToList();

        // Scenario 2: Project then filter (less efficient - processes more data)
        var result2 = users
            .Select(u => new { u.Name, u.IsActive })
            .Where(x => x.IsActive)
            .Select(x => x.Name)
            .ToList();

        // Scenario 3: Use ValueTuple for anonymous types in hot paths
        foreach (var (name, isActive) in users.Select(u => (u.Name, u.IsActive)))
        {
            if (isActive)
            {
                // Process active user
            }
        }
    }

    // =============================================
    // 14. USING YIELD RETURN FOR CUSTOM ENUMERATORS
    // =============================================

    // GOOD: Custom iterator without allocating full list
    public static IEnumerable<int> GetPrimes(int max)
    {
        if (max >= 2) yield return 2;

        var sieve = new bool[max + 1];
        for (int i = 3; i <= max; i += 2)
        {
            if (!sieve[i])
            {
                yield return i;
                for (int j = i * 3; j <= max; j += i * 2)
                    sieve[j] = true;
            }
        }
    }

    // Early termination example - stops processing when condition met
    public static int FindFirstDivisible(int start, int by, int max)
    {
        foreach (var num in Enumerable.Range(start, max))
        {
            if (num % by == 0)
                return num; // Found it, no more iteration
        }
        return -1;
    }
}
