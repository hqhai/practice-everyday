using System.Buffers;
using System.Collections.Frozen;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Day15_CSharpExpertFeatures;

/// <summary>
/// Day 15: Expert C# Features and Modern Techniques
///
/// Learning Objectives:
/// 1. Pattern matching enhancements (C# 8-12)
/// 2. Records and positional records
/// 3. Nullable reference types best practices
/// 4. Span<T> and Memory<T> deep dive
/// 5. Unsafe code and pointers
/// 6. Function pointers and delegate optimizations
/// 7. Required properties and init-only properties
/// 8. Generic math and interfaces (C# 11)
/// 9. Raw string literals (C# 11)
/// 10. Pattern-based array building
/// 11. ref struct and stackalloc
/// 12. Caller argument expressions (C# 12)
/// </summary>

// =============================================
// 1. PATTERN MATCHING MASTERY
// =============================================

public static class PatternMatching
{
    // Type pattern with declaration
    public static int GetLength(object input) => input switch
    {
        string s => s.Length,
        int[] arr => arr.Length,
        IList<int> list => list.Count,
        null => 0,
        _ => throw new ArgumentException("Unknown type")
    };

    // Property pattern
    public static bool IsPremiumOrder(Order order) => order switch
    {
        { Total: > 1000, IsVip: true } => true,
        { Total: > 5000 } => true,
        _ => false
    };

    // Positional pattern with deconstruction
    public static string DescribePoint(Point p) => p switch
    {
        (0, 0) => "Origin",
        (0, _) => "On Y axis",
        (_, 0) => "On X axis",
        var (x, y) when x == y => "Diagonal",
        var (x, y) when x < 0 && y < 0 => "Bottom left",
        _ => "Other"
    };

    // List pattern (C# 11)
    public static bool IsValidSequence(int[] numbers) => numbers switch
    {
        [0, .., 0] => true,  // Starts and ends with 0
        [1, 2, 3] => true,    // Exactly [1, 2, 3]
        [_, .., _] => true,   // At least 2 elements
        [] => false,          // Empty
        _ => false
    };

    // Relational pattern
    public static string GetGrade(int score) => score switch
    {
        >= 90 => "A",
        >= 80 => "B",
        >= 70 => "C",
        >= 60 => "D",
        _ => "F"
    };

    // Logical pattern (C# 9+)
    public static bool IsWeekend(DayOfWeek day) => day is
        DayOfWeek.Saturday or DayOfWeek.Sunday;

    // Not pattern
    public static bool IsNotNull(object? obj) => obj is not null;
}

public record Order(decimal Total, bool IsVip);
public record Point(int X, int Y);

// =============================================
// 2. RECORDS AND INHERITANCE
// =============================================

public abstract record Shape(string Name)
{
    public abstract double Area();
}

public record Circle(double Radius) : Shape("Circle")
{
    public override double Area() => Math.PI * Radius * Radius;
}

public record Rectangle(double Width, double Height) : Shape("Rectangle")
{
    public override double Area() => Width * Height;
}

// Record with validation
public record EmailAddress
{
    public string Value { get; }

    public EmailAddress(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.Contains('@'))
            throw new ArgumentException("Invalid email", nameof(value));
        Value = value;
    }

    public static implicit operator string(EmailAddress email) => email.Value;
    public static explicit operator EmailAddress(string value) => new(value);
}

// Record struct (C# 10)
public readonly record struct Money(decimal Amount, string Currency)
{
    public Money Add(Money other)
    {
        if (Currency != other.Currency)
            throw new InvalidOperationException("Cannot add different currencies");
        return new Money(Amount + other.Amount, Currency);
    }
}

// =============================================
// 3. NULLABLE REFERENCE TYPES - EXPERT LEVEL
// =============================================

public class UserService
{
    private readonly IUserRepository? _optionalRepo;
    private readonly IUserRepository _requiredRepo;

    public UserService(IUserRepository repo, IUserRepository? optional = null)
    {
        _requiredRepo = repo;
        _optionalRepo = optional;
    }

    // Null forgiving operator when you're sure
    public User? GetUser(int id)
    {
        return _optionalRepo?.Find(id) ?? _requiredRepo.Find(id);
    }

    // Null check with pattern matching
    public string GetUserName(User? user) =>
        user?.Name ?? "Unknown";

    // Guard clause pattern
    public void ProcessUser(User? user)
    {
        ArgumentNullException.ThrowIfNull(user);

        // user is guaranteed non-null here
        Console.WriteLine(user.Name);
    }
}

// Maybe monad pattern for nullable handling
public readonly struct Maybe<T>
{
    private readonly T? _value;
    public bool HasValue { get; }
    public T Value => HasValue ? _value! : throw new InvalidOperationException("No value");

    private Maybe(T? value)
    {
        _value = value;
        HasValue = value != null;
    }

    public static Maybe<T> Some(T value) => new(value);
    public static Maybe<T> None() => new(default);

    public Maybe<TResult> Map<TResult>(Func<T, TResult> map) where TResult : notnull =>
        HasValue ? new(map(_value!)) : Maybe<TResult>.None();

    public Maybe<TResult> FlatMap<TResult>(Func<T, Maybe<TResult>> map) where TResult : notnull =>
        HasValue ? map(_value!) : Maybe<TResult>.None();

    public T OrElse(T fallback) => HasValue ? _value! : fallback;
    public T OrElse(Func<T> fallback) => HasValue ? _value! : fallback();

    public Maybe<T> Where(Func<T, bool> predicate) =>
        HasValue && predicate(_value!) ? this : None();
}

// =============================================
// 4. SPAN<T> AND MEMORY<T> DEEP DIVE
// =============================================

public static class SpanExtensions
{
    // Parse without allocations
    public static int ParseInt(ReadOnlySpan<char> span)
    {
        int result = 0;
        foreach (char c in span)
        {
            if (c < '0' || c > '9')
                throw new FormatException();
            result = result * 10 + (c - '0');
        }
        return result;
    }

    // Split without allocations
    public static SpanSplitter SplitLines(ReadOnlySpan<char> input)
    {
        return new SpanSplitter(input);
    }

    public ref struct SpanSplitter
    {
        private ReadOnlySpan<char> _input;

        public SpanSplitter(ReadOnlySpan<char> input)
        {
            _input = input;
        }

        public bool TryGetNext(out ReadOnlySpan<char> line)
        {
            if (_input.IsEmpty)
            {
                line = default;
                return false;
            }

            int newline = _input.IndexOfAny('\r', '\n');
            if (newline < 0)
            {
                line = _input;
                _input = default;
                return true;
            }

            line = _input[..newline];
            _input = _input[(newline + 1)..];

            // Handle CRLF
            if (_input.StartsWith('\n') && line.EndsWith('\r'))
            {
                _input = _input[1..];
            }

            return true;
        }
    }
}

// =============================================
// 5. REQUIRED PROPERTIES (C# 11)
// =============================================

public class PersonWithRequired
{
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public int? Age { get; init; }

    public string FullName => $"{FirstName} {LastName}";
}

// With required members and sets
public class OrderWithRequired
{
    public required Guid Id { get; init; }
    public required string CustomerName { get; init; }
    public required List<OrderLine> Lines { get; init; } = new();
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}

public record OrderLine(string Product, int Quantity, decimal Price);

// =============================================
// 6. GENERIC MATH (C# 11)
// =============================================

public static class MathOperations
    where T : INumber<T>
{
    public static T Sum(IEnumerable<T> values)
    {
        T result = T.Zero;
        foreach (var value in values)
            result += value;
        return result;
    }

    public static T Average(IEnumerable<T> values)
    {
        var list = values.ToList();
        if (list.Count == 0)
            throw new InvalidOperationException("Cannot average empty collection");

        T sum = Sum(list);
        return sum / T.CreateChecked(list.Count);
    }

    public static T Max(T a, T b) => a > b ? a : b;
    public static T Min(T a, T b) => a < b ? a : b;
}

// Generic with multiple constraints
public static class VectorOperations<T>
    where T : struct, INumber<T>
{
    public static T[] Add(T[] left, T[] right)
    {
        if (left.Length != right.Length)
            throw new ArgumentException("Arrays must be same length");

        T[] result = new T[left.Length];
        for (int i = 0; i < left.Length; i++)
            result[i] = left[i] + right[i];

        return result;
    }
}

// =============================================
// 7. RAW STRING LITERALS (C# 11)
// =============================================

public class RawStringExamples
{
    public string GetJson()
    {
        // Raw string literal - triple quotes
        return """
            {
                "name": "John",
                "age": 30,
                "address": {
                    "street": "123 Main St",
                    "city": "Anytown"
                }
            }
            """;
    }

    public string GetSql()
    {
        // With interpolation - 4 $ signs for { inside
        var tableName = "Users";
        var userId = 42;

        return $$"""
            SELECT *
            FROM {{tableName}}
            WHERE Id = {{userId}}
            """;
    }

    // XML example
    public string GetXml(string content)
    {
        return $"""
            <document>
                <title>Sample</title>
                <content><![CDATA[{{content}}]]></content>
            </document>
            """;
    }
}

// =============================================
// 8. FILE-SCOPED TYPES AND USINGS
// =============================================

// File-scoped namespace (no braces)
namespace ExpertFeatures;

// Global usings (would be in a separate file)
// global using System;
// global using System.Collections.Generic;
// global using System.Linq;
// global using System.Threading.Tasks;

// =============================================
// 9. UNSAFE CODE AND POINTERS
// =============================================

public static unsafe class UnsafeOperations
{
    // Fast memory operations
    public static void CopyMemory(void* destination, void* source, int length)
    {
        byte* src = (byte*)source;
        byte* dst = (byte*)destination;

        for (int i = 0; i < length; i++)
            dst[i] = src[i];
    }

    // Stackalloc for performance
    public static int Checksum(ReadOnlySpan<byte> data)
    {
        const int StackThreshold = 256;

        Span<byte> buffer = data.Length <= StackThreshold
            ? stackalloc byte[16]
            : new byte[16];

        // Compute checksum using buffer
        return data.Length;
    }

    // Pointer iteration for speed
    public static int SumArray(int[] array)
    {
        fixed (int* ptr = array)
        {
            int sum = 0;
            int* end = ptr + array.Length;

            while (ptr < end)
            {
                sum += *ptr;
                ptr++;
            }

            return sum;
        }
    }

    // Using Unsafe for zero-allocation casts
    public static T[] AsArrayOf<T>(ReadOnlySpan<byte> bytes) where T : unmanaged
    {
        var result = new T[bytes.Length / sizeof(T)];
        bytes.CopyTo(MemoryMarshal.AsBytes(result.AsSpan()));
        return result;
    }
}

// =============================================
// 10. CALLER ARGUMENT EXPRESSION (C# 12)
// =============================================

public static class ValidationHelper
{
    public static void RequireNotNull<T>(
        T? value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
        where T : class
    {
        if (value is null)
            throw new ArgumentNullException(paramName);
    }

    public static void RequireInRange(
        int value,
        int min,
        int max,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(paramName, $"{paramName} must be between {min} and {max}");
    }
}

// Usage example
public class ExampleUsage
{
    public void Process(int count, string? name)
    {
        ValidationHelper.RequireNotNull(name);
        ValidationHelper.RequireInRange(count, 1, 100);

        // Error messages will use actual parameter names automatically
    }
}

// =============================================
// 11. COLLECTION EXPRESSIONS (C# 12)
// =============================================

public class CollectionExpressions
{
    // Empty collection
    public int[] Empty() => [];

    // Single element
    public List<string> Single() => ["item"];

    // Spread operator
    public int[] Combined()
    {
        int[] a = [1, 2, 3];
        int[] b = [4, 5, 6];
        return [.. a, .. b];
    }

    // Various collection types
    public void Examples()
    {
        // Array
        int[] arr = [1, 2, 3];

        // List
        List<string> list = ["a", "b", "c"];

        // Span
        Span<int> span = [1, 2, 3];

        // Dictionary
        Dictionary<string, int> dict = [["one", 1], ["two", 2]];
    }
}

// =============================================
// 12. PRIMARY CONSTRUCTORS (C# 12)
// =============================================

public class Product(string name, decimal price)
{
    // Primary constructor parameters are captured
    public string Name => name.ToUpper();
    public decimal Price => price;

    // Can add additional properties
    public string Description => $"{name} - ${price:F2}";
}

// Record with primary constructor
public record Customer(string Name, string Email)
{
    public string Initials => $"{Name[0]}.{Email[0]}";
}

// =============================================
// 13. INTERCEPTORS (ADVANCED PREVIEW)
// =============================================

// Interceptors allow runtime code generation
// This is a preview feature requiring unsafe blocks

/*
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class InterceptsLocationAttribute : Attribute
    {
        public InterceptsLocationAttribute(string filePath, int line, int column)
        {
        }
    }
}
*/

// =============================================
// 14. EXTENDED PROPERTY PATTERNS
// =============================================

public static class AdvancedPatterns
{
    // Nested property access
    public static bool IsPremiumUser(User user) => user switch
    {
        { Account.Type: AccountType.Premium } => true,
        { Account.RenewalDate.Month: >= 1, Account.RenewalDate.Month: <= 3 } => true,
        _ => false
    };

    // With list patterns
    public static bool IsValidOrder(OrderLine[] lines) => lines switch
    {
        [] => false,
        [{ Price: > 0 }, ..] => true,
        [{ Quantity: 0 }, ..] => false,
        _ => true
    };
}

public record User(string Name, Account Account);
public record Account(AccountType Type, DateTime RenewalDate);
public enum AccountType { Free, Premium, Enterprise }

// =============================================
// 15. SIMD FOR PERFORMANCE
// =============================================

public class SimdCalculator
{
    // Scalar version
    public static int[] MultiplyScalar(int[] a, int[] b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException("Arrays must be same length");

        int[] result = new int[a.Length];
        for (int i = 0; i < a.Length; i++)
            result[i] = a[i] * b[i];
        return result;
    }

    // SIMD version (uses CPU vector instructions)
    public static int[] MultiplySimd(int[] a, int[] b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException("Arrays must be same length");

        int[] result = new int[a.Length];
        int vectorSize = Vector<int>.Count;

        int i = 0;
        for (i = 0; i <= a.Length - vectorSize; i += vectorSize)
        {
            var va = new Vector<int>(a, i);
            var vb = new Vector<int>(b, i);
            (va * vb).CopyTo(result, i);
        }

        // Handle remaining elements
        for (; i < a.Length; i++)
            result[i] = a[i] * b[i];

        return result;
    }
}

// =============================================
// 16. PIPELINE OPERATIONS (BUILDER)
// =============================================

public delegate TResult PipeFunc<T, TResult>(T input);

public static class PipelineExtensions
{
    public static TResult Pipe<T, TResult>(this T source, PipeFunc<T, TResult> func) =>
        func(source);

    public static T Pipe<T>(this T source, Action<T> action)
    {
        action(source);
        return source;
    }

    public static IEnumerable<T> WhereNotNull<T>(this IEnumerable<T?> source) where T : class =>
        source.Where(x => x != null)!;
}

// Usage example
public class PipelineExample
{
    public void Process()
    {
        var result = "hello"
            .Pipe(s => s.ToUpper())
            .Pipe(s => $"{s} world")
            .Pipe(s => s.Length);

        // Fluent chain
        var items = new int[] { 1, 2, null, 3, null, 4 }
            .WhereNotNull()
            .Select(x => x * 2)
            .ToList();
    }
}
