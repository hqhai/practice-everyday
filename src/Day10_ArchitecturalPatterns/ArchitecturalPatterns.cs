namespace Day10_ArchitecturalPatterns;

/// <summary>
/// Day 10: Architectural Patterns for Senior Developers
///
/// Learning Objectives:
/// 1. Clean Architecture (Onion)
/// 2. CQRS (Command Query Responsibility Segregation)
/// 3. Event Sourcing patterns
/// 4. Repository and Unit of Work patterns
/// 5. Domain-Driven Design basics
/// 6. Vertical Slice Architecture
/// 7. Hexagonal (Ports and Adapters) Architecture
/// 8. Microservices patterns
/// </summary>

// =============================================
// 1. CLEAN ARCHITECTURE (ONION) - LAYERS
// =============================================

// DOMAIN LAYER (Center) - No dependencies
namespace Domain
{
    public abstract class Entity
    {
        public Guid Id { get; protected set; }
        public DateTime CreatedAt { get; protected set; }
        public DateTime? UpdatedAt { get; protected set; }
    }

    public abstract class AggregateRoot : Entity
    {
        private readonly List<DomainEvent> _domainEvents = new();

        public IReadOnlyCollection<DomainEvent> DomainEvents => _domainEvents.AsReadOnly();

        protected void AddDomainEvent(DomainEvent @event) => _domainEvents.Add(@event);

        public void ClearDomainEvents() => _domainEvents.Clear();
    }

    public abstract record DomainEvent;

    public abstract class ValueObject
    {
        protected abstract IEnumerable<object?> GetEqualityComponents();

        public override bool Equals(object? obj)
        {
            if (obj == null || obj.GetType() != GetType()) return false;

            var other = (ValueObject)obj;
            return GetEqualityComponents().SequenceEqual(other.GetEqualityComponents());
        }

        public override int GetHashCode() =>
            GetEqualityComponents().Select(x => x?.GetHashCode()).Aggregate((a, b) => a ^ b);
    }

    // Example Value Objects
    public record Email(string Value)
    {
        public static Email Of(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || !value.Contains('@'))
                throw new ArgumentException("Invalid email", nameof(value));
            return new Email(value);
        }
    }

    public record Money(decimal Amount, string Currency)
    {
        public static Money Usd(decimal amount) => new(amount, "USD");
        public static Money Eur(decimal amount) => new(amount, "EUR");

        public Money Add(Money other)
        {
            if (Currency != other.Currency)
                throw new InvalidOperationException("Cannot add different currencies");
            return new Money(Amount + other.Amount, Currency);
        }
    }

    // Example Entities
    public class Order : AggregateRoot
    {
        public OrderId OrderId { get; }
        public CustomerId CustomerId { get; }
        private readonly List<OrderItem> _items = new();
        public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();
        public OrderStatus Status { get; private set; }
        public Money Total { get; private set; }

        public Order(OrderId orderId, CustomerId customerId)
        {
            OrderId = orderId;
            CustomerId = customerId;
            Status = OrderStatus.Draft;
            Total = Money.Usd(0);
            CreatedAt = DateTime.UtcNow;
        }

        public void AddItem(ProductId product, int quantity, Money unitPrice)
        {
            if (Status != OrderStatus.Draft)
                throw new InvalidOperationException("Cannot modify confirmed order");

            var existingItem = _items.FirstOrDefault(i => i.ProductId == product);
            if (existingItem != null)
            {
                existingItem = existingItem with { Quantity = existingItem.Quantity + quantity };
                _items.Remove(existingItem);
                _items.Add(existingItem);
            }
            else
            {
                _items.Add(new OrderItem(product, quantity, unitPrice));
            }

            RecalculateTotal();
        }

        public void Confirm()
        {
            if (Status != OrderStatus.Draft)
                throw new InvalidOperationException("Only draft orders can be confirmed");

            if (_items.Count == 0)
                throw new InvalidOperationException("Cannot confirm empty order");

            Status = OrderStatus.Confirmed;
            AddDomainEvent(new OrderConfirmedEvent(OrderId, CustomerId));
        }

        private void RecalculateTotal()
        {
            Total = _items.Aggregate(Money.Usd(0), (sum, item) =>
                sum.Add(new Money(item.UnitPrice.Amount * item.Quantity, item.UnitPrice.Currency)));
        }
    }

    public record OrderItem(ProductId ProductId, int Quantity, Money UnitPrice);

    public record OrderId(Guid Value);
    public record CustomerId(Guid Value);
    public record ProductId(Guid Value);

    public enum OrderStatus { Draft, Confirmed, Shipped, Delivered, Cancelled }

    public record OrderConfirmedEvent(OrderId OrderId, CustomerId CustomerId) : DomainEvent;
}

// APPLICATION LAYER - Use cases
namespace Application
{
    using Domain;

    public interface IUseCase<TRequest, TResponse>
    {
        Task<TResponse> ExecuteAsync(TRequest request, CancellationToken ct = default);
    }

    public record CreateOrderRequest(CustomerId CustomerId);
    public record CreateOrderResponse(OrderId OrderId);

    public class CreateOrderUseCase : IUseCase<CreateOrderRequest, CreateOrderResponse>
    {
        private readonly IOrderRepository _orderRepository;
        private readonly ICustomerRepository _customerRepository;

        public CreateOrderUseCase(
            IOrderRepository orderRepository,
            ICustomerRepository customerRepository)
        {
            _orderRepository = orderRepository;
            _customerRepository = customerRepository;
        }

        public async Task<CreateOrderResponse> ExecuteAsync(CreateOrderRequest request, CancellationToken ct)
        {
            // Verify customer exists
            var customer = await _customerRepository.GetAsync(request.CustomerId, ct);
            if (customer == null)
                throw new CustomerNotFoundException(request.CustomerId);

            // Create order
            var order = new Order(OrderId.New(), request.CustomerId);
            await _orderRepository.SaveAsync(order, ct);

            return new CreateOrderResponse(order.OrderId);
        }
    }

    public record AddItemRequest(OrderId OrderId, ProductId ProductId, int Quantity);
    public record AddItemResponse(bool Success);

    public class AddItemUseCase : IUseCase<AddItemRequest, AddItemResponse>
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;

        public AddItemUseCase(IOrderRepository orderRepository, IProductRepository productRepository)
        {
            _orderRepository = orderRepository;
            _productRepository = productRepository;
        }

        public async Task<AddItemResponse> ExecuteAsync(AddItemRequest request, CancellationToken ct)
        {
            var order = await _orderRepository.GetAsync(request.OrderId, ct);
            if (order == null)
                throw new OrderNotFoundException(request.OrderId);

            var product = await _productRepository.GetAsync(request.ProductId, ct);
            if (product == null)
                throw new ProductNotFoundException(request.ProductId);

            order.AddItem(request.ProductId, request.Quantity, product.Price);
            await _orderRepository.SaveAsync(order, ct);

            return new AddItemResponse(true);
        }
    }

    // Repository Interfaces (in Application layer)
    public interface IOrderRepository
    {
        Task<Order?> GetAsync(OrderId id, CancellationToken ct);
        Task SaveAsync(Order order, CancellationToken ct);
    }

    public interface ICustomerRepository
    {
        Task<Customer?> GetAsync(CustomerId id, CancellationToken ct);
    }

    public interface IProductRepository
    {
        Task<Product?> GetAsync(ProductId id, CancellationToken ct);
    }

    public record Customer(CustomerId Id, Email Email);
    public record Product(ProductId Id, string Name, Money Price);

    // Exceptions
    public class OrderNotFoundException : Exception
    {
        public OrderNotFoundException(OrderId id) : base($"Order {id} not found") { }
    }

    public class CustomerNotFoundException : Exception
    {
        public CustomerNotFoundException(CustomerId id) : base($"Customer {id} not found") { }
    }

    public class ProductNotFoundException : Exception
    {
        public ProductNotFoundException(ProductId id) : base($"Product {id} not found") { }
    }

    public static class OrderIdExtensions
    {
        public static OrderId New() => new(Guid.NewGuid());
    }
}

// INFRASTRUCTURE LAYER - Implementation details
namespace Infrastructure
{
    using Application;
    using Domain;

    public class InMemoryOrderRepository : IOrderRepository
    {
        private readonly Dictionary<OrderId, Order> _orders = new();

        public Task<Order?> GetAsync(OrderId id, CancellationToken ct) =>
            Task.FromResult(_orders.GetValueOrDefault(id));

        public Task SaveAsync(Order order, CancellationToken ct)
        {
            _orders[order.OrderId] = order;
            return Task.CompletedTask;
        }
    }

    public class InMemoryCustomerRepository : ICustomerRepository
    {
        private readonly Dictionary<CustomerId, Customer> _customers = new();

        public Task<Customer?> GetAsync(CustomerId id, CancellationToken ct) =>
            Task.FromResult(_customers.GetValueOrDefault(id));
    }

    public class InMemoryProductRepository : IProductRepository
    {
        private readonly Dictionary<ProductId, Product> _products = new();

        public Task<Product?> GetAsync(ProductId id, CancellationToken ct) =>
            Task.FromResult(_products.GetValueOrDefault(id));
    }
}

// =============================================
// 2. CQRS - COMMAND QUERY RESPONSIBILITY SEGREGATION
// =============================================

// Commands - Intent to change state
public interface ICommandHandler<TCommand>
{
    Task HandleAsync(TCommand command, CancellationToken ct = default);
}

public interface ICommand<TResult>
{
}

public interface ICommand
{
}

// Queries - Intent to read state (no side effects)
public interface IQueryHandler<TQuery, TResult>
{
    Task<TResult> HandleAsync(TQuery query, CancellationToken ct = default);
}

// Example Commands
public record CreateCustomerCommand(Guid Id, string Email, string Name) : ICommand;

public class CreateCustomerCommandHandler : ICommandHandler<CreateCustomerCommand>
{
    private readonly ICustomerRepositoryCQRS _repository;

    public CreateCustomerCommandHandler(ICustomerRepositoryCQRS repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(CreateCustomerCommand command, CancellationToken ct)
    {
        var customer = new CustomerCQRS(command.Id, command.Email, command.Name);
        await _repository.SaveAsync(customer, ct);
    }
}

// Example Queries
public record GetCustomerQuery(Guid Id);

public record CustomerDto(Guid Id, string Email, string Name, string Status);

public class GetCustomerQueryHandler : IQueryHandler<GetCustomerQuery, CustomerDto?>
{
    private readonly ICustomerReadModel _readModel;

    public GetCustomerQueryHandler(ICustomerReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<CustomerDto?> HandleAsync(GetCustomerQuery query, CancellationToken ct)
    {
        return await _readModel.GetCustomerAsync(query.Id, ct);
    }
}

// Separate read/write models
public interface ICustomerRepositoryCQRS
{
    Task SaveAsync(CustomerCQRS customer, CancellationToken ct);
}

public interface ICustomerReadModel
{
    Task<CustomerDto?> GetCustomerAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CustomerDto>> ListCustomersAsync(CancellationToken ct);
}

public record CustomerCQRS(Guid Id, string Email, string Name);

// =============================================
// 3. REPOSITORY PATTERN (ADVANCED)
// =============================================

public interface IRepository<T, TKey> where T : AggregateRoot
{
    Task<T?> GetByIdAsync(TKey id, CancellationToken ct = default);
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    Task UpdateAsync(T entity, CancellationToken ct = default);
    Task DeleteAsync(TKey id, CancellationToken ct = default);

    // Specification pattern support
    Task<IReadOnlyList<T>> FindAsync(ISpecification<T> specification, CancellationToken ct = default);
    Task<int> CountAsync(ISpecification<T> specification, CancellationToken ct = default);
}

public interface ISpecification<T>
{
    Expression<Func<T, bool>> ToExpression();
}

public abstract class Specification<T> : ISpecification<T>
{
    public abstract Expression<Func<T, bool>> ToExpression();

    public static implicit operator Expression<Func<T, bool>>(Specification<T> spec) =>
        spec.ToExpression();
}

// Example specifications
public class ActiveOrdersSpecification : Specification<Order>
{
    public override Expression<Func<T, bool>> ToExpression() =>
        order => order.Status == OrderStatus.Confirmed;
}

public class OrdersByCustomerSpecification : Specification<Order>
{
    private readonly CustomerId _customerId;

    public OrdersByCustomerSpecification(CustomerId customerId)
    {
        _customerId = customerId;
    }

    public override Expression<Func<T, bool>> ToExpression() =>
        order => order.CustomerId == _customerId;
}

public class OrdersInDateRangeSpecification : Specification<Order>
{
    private readonly DateTime _from;
    private readonly DateTime _to;

    public OrdersInDateRangeSpecification(DateTime from, DateTime to)
    {
        _from = from;
        _to = to;
    }

    public override Expression<Func<T, bool>> ToExpression() =>
        order => order.CreatedAt >= _from && order.CreatedAt <= _to;
}

// Composable specifications
public static class SpecificationExtensions
{
    public static ISpecification<T> And<T>(this ISpecification<T> left, ISpecification<T> right)
    {
        return new CompositeSpecification<T>(left, right, Expression.AndAlso);
    }

    public static ISpecification<T> Or<T>(this ISpecification<T> left, ISpecification<T> right)
    {
        return new CompositeSpecification<T>(left, right, Expression.OrElse);
    }
}

public class CompositeSpecification<T> : ISpecification<T>
{
    private readonly ISpecification<T> _left;
    private readonly ISpecification<T> _right;
    private readonly Func<Expression, Expression, Expression> _combiner;

    public CompositeSpecification(
        ISpecification<T> left,
        ISpecification<T> right,
        Func<Expression, Expression, Expression> combiner)
    {
        _left = left;
        _right = right;
        _combiner = combiner;
    }

    public Expression<Func<T, bool>> ToExpression()
    {
        var leftExpr = _left.ToExpression();
        var rightExpr = _right.ToExpression();

        var combined = _combiner(leftExpr.Body, rightExpr.Body);
        return Expression.Lambda<Func<T, bool>>(
            combined,
            leftExpr.Parameters.Single());
    }
}

// =============================================
// 4. UNIT OF WORK PATTERN
// =============================================

public interface IUnitOfWork : IDisposable
{
    IRepository<T, TKey> GetRepository<T, TKey>() where T : AggregateRoot;
    Task<int> CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

public class UnitOfWork : IUnitOfWork
{
    private readonly DbContext _dbContext;
    private readonly Dictionary<Type, object> _repositories = new();
    private bool _disposed;

    public UnitOfWork(DbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public IRepository<T, TKey> GetRepository<T, TKey>() where T : AggregateRoot
    {
        var type = typeof(T);

        if (!_repositories.TryGetValue(type, out var repo))
        {
            repo = new EfRepository<T, TKey>(_dbContext);
            _repositories[type] = repo;
        }

        return (IRepository<T, TKey>)repo;
    }

    public async Task<int> CommitAsync(CancellationToken ct = default)
    {
        return await _dbContext.SaveChangesAsync(ct);
    }

    public Task RollbackAsync(CancellationToken ct = default)
    {
        // EF Core tracks changes, we can just not save
        // For explicit rollback with transactions:
        // await _dbContext.Database.RollbackTransactionAsync(ct);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _dbContext.Dispose();
            _disposed = true;
        }
    }
}

// =============================================
// 5. VERTICAL SLICE ARCHITECTURE
// =============================================

// Instead of layering (Controllers → Services → Repositories),
// organize by feature/use case

namespace Features.CreateOrder
{
    // All code related to "Create Order" feature in one place

    // Request/Response
    public record Request(string CustomerEmail, List<OrderItemDto> Items);
    public record Response(Guid OrderId);

    public record OrderItemDto(Guid ProductId, int Quantity);

    // Endpoint
    public class Endpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPost("/api/orders", async (Request request, Handler handler) =>
            {
                var response = await handler.HandleAsync(request);
                return Results.Created($"/api/orders/{response.OrderId}", response);
            })
            .WithName("CreateOrder")
            .WithTags("Orders");
        }
    }

    // Handler
    public class Handler
    {
        private readonly AppDbContext _dbContext;
        private readonly ITimeProvider _timeProvider;

        public Handler(AppDbContext dbContext, ITimeProvider timeProvider)
        {
            _dbContext = dbContext;
            _timeProvider = timeProvider;
        }

        public async Task<Response> HandleAsync(Request request)
        {
            // All logic for creating order lives here
            // No need to navigate through layers

            var order = new OrderD
            {
                Id = Guid.NewGuid(),
                CustomerEmail = request.CustomerEmail,
                Status = "Draft",
                CreatedAt = _timeProvider.UtcNow
            };

            // ... process items, save, etc.

            await _dbContext.Orders.AddAsync(order);
            await _dbContext.SaveChangesAsync();

            return new Response(order.Id);
        }
    }

    // Database model specific to this feature
    public class OrderD
    {
        public Guid Id { get; set; }
        public string CustomerEmail { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}

public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}

public interface ITimeProvider
{
    DateTime UtcNow { get; }
}

// =============================================
// 6. HEXAGONAL ARCHITECTURE (PORTS & ADAPTERS)
// =============================================

// PORT (Interface) - defined by domain
namespace Ports
{
    public interface IProductServicePort
    {
        Task<ProductP> GetProductAsync(Guid id, CancellationToken ct);
        Task<IEnumerable<ProductP>> ListProductsAsync(CancellationToken ct);
    }

    public record ProductP(Guid Id, string Name, decimal Price);
}

// ADAPTER (Implementation) - external technology
namespace Adapters
{
    using Ports;

    public class ProductRepositoryAdapter : IProductServicePort
    {
        private readonly ExternalProductApi _api;

        public ProductRepositoryAdapter(ExternalProductApi api)
        {
            _api = api;
        }

        public async Task<ProductP> GetProductAsync(Guid id, CancellationToken ct)
        {
            var apiProduct = await _api.GetProductAsync(id, ct);
            return new ProductP(apiProduct.Id, apiProduct.Name, apiProduct.Price);
        }

        public async Task<IEnumerable<ProductP>> ListProductsAsync(CancellationToken ct)
        {
            var products = await _api.ListProductsAsync(ct);
            return products.Select(p => new ProductP(p.Id, p.Name, p.Price));
        }
    }

    // External dependency (we don't control)
    public class ExternalProductApi
    {
        public Task<ApiProduct> GetProductAsync(Guid id, CancellationToken ct) => Task.FromResult(new ApiProduct());
        public Task<List<ApiProduct>> ListProductsAsync(CancellationToken ct) => Task.FromResult(new List<ApiProduct>());
    }

    public record ApiProduct(Guid Id, string Name, decimal Price);
}

// Domain uses the port
namespace HexagonalDomain
{
    using Ports;

    public class OrderServiceH
    {
        private readonly IProductServicePort _productService;

        public OrderServiceH(IProductServicePort productService)
        {
            _productService = productService;
        }

        public async Task<bool> CanCreateOrderAsync(Guid productId, CancellationToken ct)
        {
            var product = await _productService.GetProductAsync(productId, ct);
            return product != null;
        }
    }
}

// =============================================
// 7. EVENT-DRIVEN ARCHITECTURE PATTERNS
// =============================================

public interface IEventBus
{
    Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct = default) where TEvent : class;
    Task SubscribeAsync<TEvent>(IEventHandler<TEvent> handler, CancellationToken ct = default) where TEvent : class;
}

public interface IEventHandler<TEvent>
{
    Task HandleAsync(TEvent @event, CancellationToken ct = default);
}

// Domain Event
public record OrderPlacedEvent(Guid OrderId, string CustomerEmail, decimal Total, DateTime OccurredAt);

// Event Handlers
public class SendOrderConfirmationEmailHandler : IEventHandler<OrderPlacedEvent>
{
    public Task HandleAsync(OrderPlacedEvent @event, CancellationToken ct)
    {
        // Send email
        Console.WriteLine($"Sending confirmation to {@event.CustomerEmail}");
        return Task.CompletedTask;
    }
}

public class UpdateInventoryHandler : IEventHandler<OrderPlacedEvent>
{
    public Task HandleAsync(OrderPlacedEvent @event, CancellationToken ct)
    {
        // Update inventory
        Console.WriteLine($"Updating inventory for order {@event.OrderId}");
        return Task.CompletedTask;
    }
}

// In-Memory Event Bus (for development/testing)
public class InMemoryEventBus : IEventBus
{
    private readonly Dictionary<Type, List<object>> _handlers = new();

    public Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct = default) where TEvent : class
    {
        var eventType = typeof(TEvent);

        if (_handlers.TryGetValue(eventType, out var handlers))
        {
            var tasks = handlers.Cast<IEventHandler<TEvent>>()
                .Select(h => h.HandleAsync(@event, ct));

            return Task.WhenAll(tasks);
        }

        return Task.CompletedTask;
    }

    public Task SubscribeAsync<TEvent>(IEventHandler<TEvent> handler, CancellationToken ct = default) where TEvent : class
    {
        var eventType = typeof(TEvent);

        if (!_handlers.ContainsKey(eventType))
            _handlers[eventType] = new List<object>();

        _handlers[eventType].Add(handler);
        return Task.CompletedTask;
    }
}

// =============================================
// 8. MICROSERVICES PATTERNS
// =============================================

// API Gateway pattern
public class ApiGateway
{
    private readonly IHttpClientFactory _httpClientFactory;

    public ApiGateway(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public async Task<AggregatedProductData> GetProductDetailsAsync(Guid productId, CancellationToken ct)
    {
        // Call multiple services in parallel
        var basicInfoTask = GetBasicInfoAsync(productId, ct);
        var inventoryTask = GetInventoryAsync(productId, ct);
        var reviewsTask = GetReviewsAsync(productId, ct);

        await Task.WhenAll(basicInfoTask, inventoryTask, reviewsTask);

        return new AggregatedProductData(
            await basicInfoTask,
            await inventoryTask,
            await reviewsTask);
    }

    private async Task<ProductBasicInfo> GetBasicInfoAsync(Guid id, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient("CatalogService");
        var response = await client.GetFromJsonAsync<ProductBasicInfo>($"/api/products/{id}", ct);
        return response ?? throw new InvalidOperationException("Failed to get product info");
    }

    private async Task<InventoryInfo> GetInventoryAsync(Guid id, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient("InventoryService");
        var response = await client.GetFromJsonAsync<InventoryInfo>($"/api/inventory/{id}", ct);
        return response ?? new InventoryInfo(0);
    }

    private async Task<List<Review>> GetReviewsAsync(Guid id, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient("ReviewService");
        var response = await client.GetFromJsonAsync<List<Review>>($"/api/reviews/{id}", ct);
        return response ?? new List<Review>();
    }
}

public record AggregatedProductData(ProductBasicInfo BasicInfo, InventoryInfo Inventory, List<Review> Reviews);
public record ProductBasicInfo(Guid Id, string Name, decimal Price);
public record InventoryInfo(int StockLevel);
public record Review(int Rating, string Comment);

// Saga pattern for distributed transactions
public abstract class SagaOrchestrator<TSagaData>
{
    protected abstract Task<SagaResult> ExecuteStepAsync(TSagaData data, CancellationToken ct);

    protected abstract Task CompensateAsync(TSagaData data, CancellationToken ct);

    public async Task<bool> ExecuteAsync(TSagaData data, CancellationToken ct)
    {
        try
        {
            var result = await ExecuteStepAsync(data, ct);
            return result.IsSuccess;
        }
        catch
        {
            await CompensateAsync(data, ct);
            return false;
        }
    }
}

public record SagaResult(bool IsSuccess);
