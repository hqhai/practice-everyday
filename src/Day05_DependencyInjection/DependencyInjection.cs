namespace Day05_DependencyInjection;

/// <summary>
/// Day 5: Dependency Injection and Inversion of Control
///
/// Learning Objectives:
/// 1. Understanding DI Container lifetimes (Transient, Scoped, Singleton)
/// 2. Constructor Injection vs Property Injection
/// 3. Service Locator anti-pattern
/// 4. Disposable lifetime management
/// 5. Generic service registration
/// 6. Factory pattern with DI
/// 7. Options pattern for configuration
/// 8. Circular dependency resolution
/// </summary>

// =============================================
// 1. SERVICE LIFETIMES DEMONSTRATION
// =============================================

// Transient: New instance each time
public interface ITransientService { Guid GetId(); }
public class TransientService : ITransientService
{
    private readonly Guid _id = Guid.NewGuid();
    public Guid GetId() => _id;
}

// Scoped: One instance per scope
public interface IScopedService { Guid GetId(); }
public class ScopedService : IScopedService
{
    private readonly Guid _id = Guid.NewGuid();
    public Guid GetId() => _id;
}

// Singleton: One instance for app lifetime
public interface ISingletonService { Guid GetId(); }
public class SingletonService : ISingletonService
{
    private readonly Guid _id = Guid.NewGuid();
    public Guid GetId() => _id;
}

// Example demonstrating lifetime differences
public class LifetimeDemo
{
    private readonly ITransientService _transient1;
    private readonly ITransientService _transient2;
    private readonly IScopedService _scoped1;
    private readonly IScopedService _scoped2;
    private readonly ISingletonService _singleton1;
    private readonly ISingletonService _singleton2;

    // Multiple injections of same interface to demonstrate behavior
    public LifetimeDemo(
        ITransientService transient1,
        ITransientService transient2,
        IScopedService scoped1,
        IScopedService scoped2,
        ISingletonService singleton1,
        ISingletonService singleton2)
    {
        _transient1 = transient1;
        _transient2 = transient2;
        _scoped1 = scoped1;
        _scoped2 = scoped2;
        _singleton1 = singleton1;
        _singleton2 = singleton2;
    }

    public void ShowLifetimes()
    {
        // Transient: Different IDs
        Console.WriteLine($"Transient1: {_transient1.GetId()}");
        Console.WriteLine($"Transient2: {_transient2.GetId()}");

        // Scoped: Same ID within scope
        Console.WriteLine($"Scoped1: {_scoped1.GetId()}");
        Console.WriteLine($"Scoped2: {_scoped2.GetId()}");

        // Singleton: Same ID everywhere
        Console.WriteLine($"Singleton1: {_singleton1.GetId()}");
        Console.WriteLine($"Singleton2: {_singleton2.GetId()}");
    }
}

// =============================================
// 2. CONSTRUCTOR INJECTION (BEST PRACTICE)
// =============================================

public class OrderService
{
    private readonly IInventoryService _inventoryService;
    private readonly IPaymentService _paymentService;
    private readonly INotificationService _notificationService;
    private readonly ILogger _logger;

    // Constructor injection makes dependencies explicit
    public OrderService(
        IInventoryService inventoryService,
        IPaymentService paymentService,
        INotificationService notificationService,
        ILogger logger)
    {
        _inventoryService = inventoryService;
        _paymentService = paymentService;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<bool> ProcessOrderAsync(Order order)
    {
        try
        {
            if (!await _inventoryService.CheckStockAsync(order.ProductId, order.Quantity))
            {
                _logger.Log("Insufficient stock");
                return false;
            }

            await _inventoryService.ReserveAsync(order.ProductId, order.Quantity);
            await _paymentService.ChargeAsync(order.Amount);

            await _notificationService.NotifyAsync(order.CustomerEmail, "Order confirmed");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Order processing failed: {ex.Message}");
            return false;
        }
    }
}

public record Order(int ProductId, int Quantity, decimal Amount, string CustomerEmail);

// =============================================
// 3. SERVICE LOCATOR ANTI-PATTERN
// =============================================

// BAD: Service Locator pattern
public class BadOrderService
{
    private readonly IServiceProvider _serviceProvider;

    public BadOrderService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task<bool> ProcessOrderAsync(Order order)
    {
        // BAD: Dependencies hidden, not clear what this class needs
        var inventory = _serviceProvider.GetRequiredService<IInventoryService>();
        var payment = _serviceProvider.GetRequiredService<IPaymentService>();
        var notification = _serviceProvider.GetRequiredService<INotificationService>();

        // Cannot detect missing dependencies at compile time
        return true;
    }
}

// =============================================
// 4. DISPOSABLE SCOPED SERVICES
// =============================================

public class DbContext : IDisposable
{
    private bool _disposed = false;

    public void SaveChanges() => Console.WriteLine("Saving changes...");

    public void Dispose()
    {
        if (!_disposed)
        {
            Console.WriteLine("Disposing DbContext...");
            _disposed = true;
        }
    }
}

// Factory that creates disposable resources
public interface IDbContextFactory
{
    DbContext CreateDbContext();
}

public class DbContextFactory : IDbContextFactory
{
    public DbContext CreateDbContext() => new DbContext();
}

// Service that uses disposable resources correctly
public class Repository
{
    private readonly IDbContextFactory _contextFactory;

    public Repository(IDbContextFactory contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public void SaveData()
    {
        // Create, use, and dispose in same scope
        using var context = _contextFactory.CreateDbContext();
        context.SaveChanges();
    }
}

// =============================================
// 5. GENERIC SERVICE REGISTRATION
// =============================================

public interface IRepository<T> where T : class
{
    Task<T?> GetByIdAsync(int id);
    Task<IEnumerable<T>> GetAllAsync();
    Task AddAsync(T entity);
}

public class Repository<T> : IRepository<T> where T : class
{
    protected readonly DbContext _context;

    public Repository(DbContext context)
    {
        _context = context;
    }

    public virtual Task<T?> GetByIdAsync(int id) => Task.FromResult(default(T?));
    public virtual Task<IEnumerable<T>> GetAllAsync() => Task.FromResult(Enumerable.Empty<T>());
    public virtual Task AddAsync(T entity) => Task.CompletedTask;
}

// Generic registration in DI:
// services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

// =============================================
// 6. FACTORY PATTERN WITH DI
// =============================================

public interface IReportFactory
{
    IReportGenerator CreateGenerator(ReportType type);
}

public enum ReportType { Pdf, Excel, Html }

public class ReportFactory : IReportFactory
{
    private readonly IServiceProvider _serviceProvider;

    public ReportFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public IReportGenerator CreateGenerator(ReportType type)
    {
        return type switch
        {
            ReportType.Pdf => _serviceProvider.GetRequiredService<PdfReportGenerator>(),
            ReportType.Excel => _serviceProvider.GetRequiredService<ExcelReportGenerator>(),
            ReportType.Html => _serviceProvider.GetRequiredService<HtmlReportGenerator>(),
            _ => throw new ArgumentException($"Unknown report type: {type}")
        };
    }
}

public interface IReportGenerator
{
    Task<byte[]> GenerateAsync(ReportData data);
}

public class PdfReportGenerator : IReportGenerator
{
    public Task<byte[]> GenerateAsync(ReportData data) => Task.FromResult(Array.Empty<byte>());
}

public class ExcelReportGenerator : IReportGenerator
{
    public Task<byte[]> GenerateAsync(ReportData data) => Task.FromResult(Array.Empty<byte>());
}

public class HtmlReportGenerator : IReportGenerator
{
    public Task<byte[]> GenerateAsync(ReportData data) => Task.FromResult(Array.Empty<byte>());
}

public record ReportData(string Title, DateTime From, DateTime To);

// =============================================
// 7. OPTIONS PATTERN
// =============================================

public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 25;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool UseSsl { get; set; } = true;
}

public class EmailService
{
    private readonly SmtpOptions _options;

    // IOptions<T> for singleton that reads configuration once
    // IOptionsSnapshot<T> for scoped (reads on each request)
    // IOptionsMonitor<T> for singleton with updates (watches for changes)
    public EmailService(IOptions<SmtpOptions> options)
    {
        _options = options.Value;
    }

    public async Task SendEmailAsync(string to, string subject, string body)
    {
        // Use _options to configure SMTP
        await Task.CompletedTask;
    }
}

// Options validation
public class SmtpOptionsValidator : IValidateOptions<SmtpOptions>
{
    public ValidateOptionsResult Validate(string? name, SmtpOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Host))
            return ValidateOptionsResult.Fail("Host is required");

        if (options.Port <= 0 || options.Port > 65535)
            return ValidateOptionsResult.Fail("Port must be between 1 and 65535");

        return ValidateOptionsResult.Success;
    }
}

// =============================================
// 8. DECORATOR PATTERN WITH DI
// =============================================

public interface ICommandHandler<TCommand>
{
    Task HandleAsync(TCommand command);
}

public class CreateOrderCommand
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public string CustomerEmail { get; set; } = string.Empty;
}

// Base handler
public class CreateOrderHandler : ICommandHandler<CreateOrderCommand>
{
    public async Task HandleAsync(CreateOrderCommand command)
    {
        await Task.Delay(100);
        Console.WriteLine($"Order created: Product {command.ProductId}, Qty: {command.Quantity}");
    }
}

// Decorator: Adds logging
public class LoggingCommandHandlerDecorator<TCommand> : ICommandHandler<TCommand>
{
    private readonly ICommandHandler<TCommand> _inner;
    private readonly ILogger _logger;

    public LoggingCommandHandlerDecorator(
        ICommandHandler<TCommand> inner,
        ILogger logger)
    {
        _inner = inner;
        _logger = logger;
    }

    public async Task HandleAsync(TCommand command)
    {
        var commandType = typeof(TCommand).Name;
        _logger.Log($"Executing {commandType}");

        try
        {
            await _inner.HandleAsync(command);
            _logger.Log($"{commandType} completed successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError($"{commandType} failed: {ex.Message}");
            throw;
        }
    }
}

// Decorator: Adds retry logic
public class RetryCommandHandlerDecorator<TCommand> : ICommandHandler<TCommand>
{
    private readonly ICommandHandler<TCommand> _inner;
    private readonly ILogger _logger;
    private readonly int _maxRetries = 3;

    public RetryCommandHandlerDecorator(
        ICommandHandler<TCommand> inner,
        ILogger logger)
    {
        _inner = inner;
        _logger = logger;
    }

    public async Task HandleAsync(TCommand command)
    {
        for (int attempt = 1; attempt <= _maxRetries; attempt++)
        {
            try
            {
                await _inner.HandleAsync(command);
                return;
            }
            catch when (attempt < _maxRetries)
            {
                var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
                _logger.Log($"Retry {attempt} after {delay.TotalSeconds}s");
                await Task.Delay(delay);
            }
        }

        await _inner.HandleAsync(command); // Final attempt
    }
}

// Decorator registration (using Scrutor or manual):
// services.Decorate<ICommandHandler<CreateOrderCommand>, LoggingCommandHandlerDecorator<CreateOrderCommand>>();

// =============================================
// 9. CIRCULAR DEPENDENCY RESOLUTION
// =============================================

// PROBLEM: Circular dependency
// public class ServiceA
// {
//     public ServiceA(ServiceB serviceB) { }
// }
// public class ServiceB
// {
//     public ServiceB(ServiceA serviceA) { }
// }

// SOLUTION 1: Introduce an interface
public interface IServiceA { }
public interface IServiceB { }

public class ServiceA : IServiceA
{
    public ServiceA(IServiceB serviceB) { }
}

public class ServiceB : IServiceB
{
    public ServiceB(IServiceA serviceA) { }
}

// SOLUTION 2: Use lazy initialization
public class ServiceAFixed : IServiceA
{
    private readonly Lazy<IServiceB> _serviceB;

    public ServiceAFixed(Lazy<IServiceB> serviceB)
    {
        _serviceB = serviceB;
    }

    public IServiceB ServiceB => _serviceB.Value;
}

public class ServiceBFixed : IServiceB
{
    private readonly Lazy<IServiceA> _serviceA;

    public ServiceBFixed(Lazy<IServiceA> serviceA)
    {
        _serviceA = serviceA;
    }

    public IServiceA ServiceA => _serviceA.Value;
}

// SOLUTION 3: Use a mediator/event pattern
public interface IEventDispatcher
{
    Task PublishAsync<TEvent>(TEvent @event) where TEvent : class;
}

public class OrderCreatedEvent
{
    public Guid OrderId { get; set; }
}

public class OrderService
{
    private readonly IEventDispatcher _eventDispatcher;

    public OrderService(IEventDispatcher eventDispatcher)
    {
        _eventDispatcher = eventDispatcher;
    }

    public async Task CreateOrderAsync()
    {
        var orderId = Guid.NewGuid();
        await _eventDispatcher.PublishAsync(new OrderCreatedEvent { OrderId = orderId });
    }
}

public class InventoryService
{
    public Task HandleAsync(OrderCreatedEvent @event)
    {
        Console.WriteLine($"Reserving inventory for order {@event.OrderId}");
        return Task.CompletedTask;
    }
}

// =============================================
// 10. DEPENDENCY INJECTION CONTAINER SIMULATION
// =============================================

public interface IServiceProvider
{
    T GetService<T>();
    T GetRequiredService<T>();
}

public interface IServiceScope : IDisposable
{
    IServiceProvider ServiceProvider { get; }
}

public interface IServiceScopeFactory
{
    IServiceScope CreateScope();
}

// Sample container registration
public class ServiceCollection
{
    private readonly List<ServiceDescriptor> _descriptors = new();

    public ServiceCollection AddTransient<TService, TImplementation>()
        where TImplementation : class, TService
        where TService : class
    {
        _descriptors.Add(new ServiceDescriptor(typeof(TService), typeof(TImplementation), ServiceLifetime.Transient));
        return this;
    }

    public ServiceCollection AddScoped<TService, TImplementation>()
        where TImplementation : class, TService
        where TService : class
    {
        _descriptors.Add(new ServiceDescriptor(typeof(TService), typeof(TImplementation), ServiceLifetime.Scoped));
        return this;
    }

    public ServiceCollection AddSingleton<TService, TImplementation>()
        where TImplementation : class, TService
        where TService : class
    {
        _descriptors.Add(new ServiceDescriptor(typeof(TService), typeof(TImplementation), ServiceLifetime.Singleton));
        return this;
    }

    public IServiceProvider BuildServiceProvider() => new DIContainer(_descriptors);
}

public enum ServiceLifetime { Transient, Scoped, Singleton }

public record ServiceDescriptor(Type ServiceType, Type ImplementationType, ServiceLifetime Lifetime);

// Interfaces for this example
public interface IInventoryService { Task<bool> CheckStockAsync(int productId, int quantity); Task ReserveAsync(int productId, int quantity); }
public interface IPaymentService { Task ChargeAsync(decimal amount); }
public interface INotificationService { Task NotifyAsync(string email, string message); }
public interface ILogger { void Log(string message); void LogError(string message); }

// =============================================
// 11. TEMPLATE METHOD PATTERN WITH DI
// =============================================

public abstract class RequestHandler<TRequest, TResponse>
{
    private readonly IEnumerable<IRequestValidator<TRequest>> _validators;
    private readonly IEnumerable<IRequestPipeline<TRequest, TResponse>> _pipelines;

    protected RequestHandler(
        IEnumerable<IRequestValidator<TRequest>> validators,
        IEnumerable<IRequestPipeline<TRequest, TResponse>> pipelines)
    {
        _validators = validators;
        _pipelines = pipelines;
    }

    public async Task<TResponse> HandleAsync(TRequest request, CancellationToken ct = default)
    {
        // Validation phase
        foreach (var validator in _validators)
        {
            await validator.ValidateAsync(request, ct);
        }

        // Pre-processing
        foreach (var pipeline in _pipelines)
        {
            await pipeline.PreProcessAsync(request, ct);
        }

        // Main processing
        var response = await ProcessAsync(request, ct);

        // Post-processing
        foreach (var pipeline in _pipelines.Reverse())
        {
            await pipeline.PostProcessAsync(request, response, ct);
        }

        return response;
    }

    protected abstract Task<TResponse> ProcessAsync(TRequest request, CancellationToken ct);
}

public interface IRequestValidator<TRequest>
{
    Task ValidateAsync(TRequest request, CancellationToken ct);
}

public interface IRequestPipeline<TRequest, TResponse>
{
    Task PreProcessAsync(TRequest request, CancellationToken ct);
    Task PostProcessAsync(TRequest request, TResponse response, CancellationToken ct);
}
