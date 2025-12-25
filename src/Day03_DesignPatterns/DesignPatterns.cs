namespace Day03_DesignPatterns;

/// <summary>
/// Day 3: Design Patterns Every Senior Developer Should Know
///
/// Learning Objectives:
/// 1. Creational Patterns: Factory, Builder, Singleton (thread-safe)
/// 2. Structural Patterns: Adapter, Decorator, Proxy, Facade
/// 3. Behavioral Patterns: Strategy, Observer, Command, Chain of Responsibility
/// 4. When to use patterns vs over-engineering
/// 5. Pattern implementation specifics for C#
/// </summary>

// =============================================
// 1. SINGLETON PATTERN (Thread-Safe)
// =============================================

// GOOD: Lazy<T> provides thread-safe lazy initialization
public sealed class Singleton
{
    private static readonly Lazy<Singleton> _instance = new(() => new Singleton());

    public static Singleton Instance => _instance.Value;

    private Singleton()
    {
        // Private constructor prevents instantiation
    }

    public void DoSomething() => Console.WriteLine("Singleton action");
}

// ADVANCED: Generic singleton with DI support
public sealed class Singleton<T> where T : class, new()
{
    private static readonly Lazy<T> _instance = new(() => new T());

    public static T Instance => _instance.Value;
}

// =============================================
// 2. FACTORY PATTERN
// =============================================

public enum PaymentType
{
    CreditCard,
    PayPal,
    BankTransfer
}

public interface IPaymentProcessor
{
    Task ProcessPayment(decimal amount);
}

public class CreditCardProcessor : IPaymentProcessor
{
    public Task ProcessPayment(decimal amount) => Task.CompletedTask;
}

public class PayPalProcessor : IPaymentProcessor
{
    public Task ProcessPayment(decimal amount) => Task.CompletedTask;
}

public class BankTransferProcessor : IPaymentProcessor
{
    public Task ProcessPayment(decimal amount) => Task.CompletedTask;
}

// Factory class
public static class PaymentProcessorFactory
{
    private static readonly Dictionary<PaymentType, IPaymentProcessor> _processors = new()
    {
        { PaymentType.CreditCard, new CreditCardProcessor() },
        { PaymentType.PayPal, new PayPalProcessor() },
        { PaymentType.BankTransfer, new BankTransferProcessor() }
    };

    public static IPaymentProcessor Create(PaymentType type) =>
        _processors.TryGetValue(type, out var processor)
            ? processor
            : throw new ArgumentException($"Unknown payment type: {type}");
}

// ADVANCED: Generic factory with registration
public interface IFactory<TKey, TValue>
{
    TValue Create(TKey key);
    void Register(TKey key, Func<TValue> factory);
}

public class Factory<TKey, TValue> : IFactory<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, Func<TValue>> _factories = new();

    public TValue Create(TKey key) =>
        _factories.TryGetValue(key, out var factory)
            ? factory()
            : throw new KeyNotFoundException($"No factory registered for key: {key}");

    public void Register(TKey key, Func<TValue> factory) => _factories[key] = factory;
}

// =============================================
// 3. BUILDER PATTERN (Fluent Interface)
// =============================================

public class HttpRequest
{
    public string Method { get; init; } = "GET";
    public string Url { get; init; } = string.Empty;
    public Dictionary<string, string> Headers { get; init; } = new();
    public string? Body { get; init; }
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}

public class HttpRequestBuilder
{
    private string _method = "GET";
    private string _url = string.Empty;
    private readonly Dictionary<string, string> _headers = new();
    private string? _body;
    private TimeSpan _timeout = TimeSpan.FromSeconds(30);

    public HttpRequestBuilder WithMethod(string method)
    {
        _method = method;
        return this;
    }

    public HttpRequestBuilder WithUrl(string url)
    {
        _url = url;
        return this;
    }

    public HttpRequestBuilder WithHeader(string key, string value)
    {
        _headers[key] = value;
        return this;
    }

    public HttpRequestBuilder WithBody(string body)
    {
        _body = body;
        return this;
    }

    public HttpRequestBuilder WithTimeout(TimeSpan timeout)
    {
        _timeout = timeout;
        return this;
    }

    public HttpRequest Build() => new()
    {
        Method = _method,
        Url = _url,
        Headers = _headers,
        Body = _body,
        Timeout = _timeout
    };
}

// Usage:
// var request = new HttpRequestBuilder()
//     .WithMethod("POST")
//     .WithUrl("https://api.example.com")
//     .WithHeader("Authorization", "Bearer token")
//     .WithBody("{\"data\": \"value\"}")
//     .Build();

// =============================================
// 4. STRATEGY PATTERN
// =============================================

public interface IDiscountStrategy
{
    decimal ApplyDiscount(decimal originalPrice);
}

public class NoDiscountStrategy : IDiscountStrategy
{
    public decimal ApplyDiscount(decimal originalPrice) => originalPrice;
}

public class PercentageDiscountStrategy : IDiscountStrategy
{
    private readonly decimal _percentage;

    public PercentageDiscountStrategy(decimal percentage)
    {
        if (percentage < 0 || percentage > 100)
            throw new ArgumentException("Percentage must be between 0 and 100");

        _percentage = percentage;
    }

    public decimal ApplyDiscount(decimal originalPrice) =>
        originalPrice * (1 - _percentage / 100);
}

public class FixedAmountDiscountStrategy : IDiscountStrategy
{
    private readonly decimal _discountAmount;

    public FixedAmountDiscountStrategy(decimal discountAmount)
    {
        if (discountAmount < 0)
            throw new ArgumentException("Discount amount cannot be negative");

        _discountAmount = discountAmount;
    }

    public decimal ApplyDiscount(decimal originalPrice) =>
        Math.Max(0, originalPrice - _discountAmount);
}

public class Order
{
    private readonly List<OrderItem> _items = new();
    private IDiscountStrategy _discountStrategy = new NoDiscountStrategy();

    public void AddItem(OrderItem item) => _items.Add(item);

    public void SetDiscountStrategy(IDiscountStrategy strategy) =>
        _discountStrategy = strategy;

    public decimal CalculateTotal()
    {
        decimal subtotal = _items.Sum(i => i.Price * i.Quantity);
        return _discountStrategy.ApplyDiscount(subtotal);
    }
}

public record OrderItem(string Name, decimal Price, int Quantity);

// =============================================
// 5. OBSERVER PATTERN (IObservable<T>/IObserver<T>)
// =============================================

public sealed class MarketDataFeed : IObservable<Quote>
{
    private readonly List<IObserver<Quote>> _observers = new();

    public IDisposable Subscribe(IObserver<Quote> observer)
    {
        if (!_observers.Contains(observer))
            _observers.Add(observer);
        return new Unsubscriber(_observers, observer);
    }

    public void PublishQuote(Quote quote)
    {
        foreach (var observer in _observers)
            observer.OnNext(quote);
    }

    public void Complete()
    {
        foreach (var observer in _observers)
            observer.OnCompleted();
        _observers.Clear();
    }

    private class Unsubscriber : IDisposable
    {
        private readonly List<IObserver<Quote>> _observers;
        private readonly IObserver<Quote> _observer;

        public Unsubscriber(List<IObserver<Quote>> observers, IObserver<Quote> observer)
        {
            _observers = observers;
            _observer = observer;
        }

        public void Dispose()
        {
            if (_observer != null)
                _observers.Remove(_observer);
        }
    }
}

public record Quote(string Symbol, decimal Price, DateTime Timestamp);

// Example observer
public class QuoteMonitor : IObserver<Quote>
{
    private readonly string _name;

    public QuoteMonitor(string name) => _name = name;

    public void OnNext(Quote quote)
    {
        Console.WriteLine($"[{_name}] {quote.Symbol}: {quote.Price}");
    }

    public void OnError(Exception error)
    {
        Console.WriteLine($"[{_name}] Error: {error.Message}");
    }

    public void OnCompleted()
    {
        Console.WriteLine($"[{_name}] Stream completed");
    }
}

// =============================================
// 6. COMMAND PATTERN
// =============================================

public interface ICommand
{
    Task ExecuteAsync(CancellationToken ct = default);
    Task UndoAsync(CancellationToken ct = default);
}

public class CreateUserCommand : ICommand
{
    private readonly IUserRepository _repository;
    private readonly string _username;
    private readonly string _email;

    public CreateUserCommand(IUserRepository repository, string username, string email)
    {
        _repository = repository;
        _username = username;
        _email = email;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        await _repository.CreateAsync(new User(_username, _email), ct);
    }

    public async Task UndoAsync(CancellationToken ct = default)
    {
        await _repository.DeleteAsync(_username, ct);
    }
}

public interface IUserRepository
{
    Task CreateAsync(User user, CancellationToken ct);
    Task DeleteAsync(string username, CancellationToken ct);
}

public record User(string Username, string Email);

// Command Invoker
public class CommandInvoker
{
    private readonly Stack<ICommand> _history = new();

    public async Task ExecuteAndTrackAsync(ICommand command, CancellationToken ct = default)
    {
        await command.ExecuteAsync(ct);
        _history.Push(command);
    }

    public async Task UndoLastAsync(CancellationToken ct = default)
    {
        if (_history.Count == 0)
            return;

        var command = _history.Pop();
        await command.UndoAsync(ct);
    }
}

// =============================================
// 7. CHAIN OF RESPONSIBILITY
// =============================================

public abstract class ApprovalHandler
{
    protected ApprovalHandler? Next { get; private set; }

    public ApprovalHandler SetNext(ApprovalHandler next)
    {
        Next = next;
        return next;
    }

    public abstract Task<ApprovalResult> HandleAsync(ApprovalRequest request);
}

public record ApprovalRequest(decimal Amount, string Purpose);
public record ApprovalResult(bool Approved, string? Reason = null);

public class ManagerApprovalHandler : ApprovalHandler
{
    private const decimal MaxAmount = 1000;

    public override async Task<ApprovalResult> HandleAsync(ApprovalRequest request)
    {
        if (request.Amount <= MaxAmount)
            return new ApprovalResult(true, "Approved by Manager");

        return Next is not null
            ? await Next.HandleAsync(request)
            : new ApprovalResult(false, "Amount exceeds all limits");
    }
}

public class DirectorApprovalHandler : ApprovalHandler
{
    private const decimal MaxAmount = 10000;

    public override async Task<ApprovalResult> HandleAsync(ApprovalRequest request)
    {
        if (request.Amount <= MaxAmount)
            return new ApprovalResult(true, "Approved by Director");

        return Next is not null
            ? await Next.HandleAsync(request)
            : new ApprovalResult(false, "Amount exceeds all limits");
    }
}

public class CEOApprovalHandler : ApprovalHandler
{
    private const decimal MaxAmount = 100000;

    public override async Task<ApprovalResult> HandleAsync(ApprovalRequest request)
    {
        if (request.Amount <= MaxAmount)
            return new ApprovalResult(true, "Approved by CEO");

        return new ApprovalResult(false, "Amount exceeds CEO limit");
    }
}

// =============================================
// 8. DECORATOR PATTERN
// =============================================

public interface ILogger
{
    void Log(string message);
}

public class ConsoleLogger : ILogger
{
    public void Log(string message) => Console.WriteLine($"[LOG] {message}");
}

public class TimestampDecorator : ILogger
{
    private readonly ILogger _logger;

    public TimestampDecorator(ILogger logger) => _logger = logger;

    public void Log(string message)
    {
        _logger.Log($"[{DateTime.UtcNow:O}] {message}");
    }
}

public class ErrorFilterDecorator : ILogger
{
    private readonly ILogger _logger;

    public ErrorFilterDecorator(ILogger logger) => _logger = logger;

    public void Log(string message)
    {
        if (message.Contains("ERROR", StringComparison.OrdinalIgnoreCase))
            _logger.Log(message);
    }
}

// Usage:
// var logger = new ConsoleLogger();
// var timestampLogger = new TimestampDecorator(logger);
// var filteredLogger = new ErrorFilterDecorator(timestampLogger);
// filteredLogger.Log("ERROR: Something went wrong");

// =============================================
// 9. ADAPTER PATTERN
// =============================================

// Legacy interface that we can't change
public interface ILegacyWeatherService
{
    string GetWeatherData(string zipCode);
}

// Legacy implementation
public class LegacyWeatherService : ILegacyWeatherService
{
    public string GetWeatherData(string zipCode)
    {
        return $"ZIP:{zipCode}|TEMP:72|CONDITION:Sunny";
    }
}

// Modern interface we want to use
public interface IWeatherService
{
    Task<WeatherInfo> GetWeatherAsync(string location);
}

public record WeatherInfo(string Location, double TemperatureF, string Condition);

// Adapter to bridge the two
public class WeatherServiceAdapter : IWeatherService
{
    private readonly ILegacyWeatherService _legacyService;

    public WeatherServiceAdapter(ILegacyWeatherService legacyService)
    {
        _legacyService = legacyService;
    }

    public Task<WeatherInfo> GetWeatherAsync(string location)
    {
        var rawData = _legacyService.GetWeatherData(location);
        var parts = rawData.Split('|');

        return Task.FromResult(new WeatherInfo(
            parts[0].Split(':')[1],
            double.Parse(parts[1].Split(':')[1]),
            parts[2].Split(':')[1]
        ));
    }
}

// =============================================
// 10. PROXY PATTERN
// =============================================

public interface IDataService
{
    Task<string> GetDataAsync(string key);
}

public class RemoteDataService : IDataService
{
    public async Task<string> GetDataAsync(string key)
    {
        // Simulate remote call
        await Task.Delay(1000);
        return $"Data for {key}";
    }
}

public class CachingDataProxy : IDataService
{
    private readonly IDataService _service;
    private readonly Dictionary<string, (string Data, DateTime Timestamp)> _cache = new();
    private readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(5);

    public CachingDataProxy(IDataService service) => _service = service;

    public async Task<string> GetDataAsync(string key)
    {
        if (_cache.TryGetValue(key, out var cached) &&
            DateTime.UtcNow - cached.Timestamp < _cacheDuration)
        {
            return cached.Data;
        }

        var data = await _service.GetDataAsync(key);
        _cache[key] = (data, DateTime.UtcNow);
        return data;
    }
}
