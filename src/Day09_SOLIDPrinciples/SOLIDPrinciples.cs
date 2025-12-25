namespace Day09_SOLIDPrinciples;

/// <summary>
/// Day 9: SOLID Principles in Practice
///
/// Learning Objectives:
/// 1. Single Responsibility Principle (SRP)
/// 2. Open/Closed Principle (OCP)
/// 3. Liskov Substitution Principle (LSP)
/// 4. Interface Segregation Principle (ISP)
/// 5. Dependency Inversion Principle (DIP)
/// 6. Recognizing and fixing SOLID violations
/// 7. Refactoring toward SOLID
/// </summary>

// =============================================
// 1. SINGLE RESPONSIBILITY PRINCIPLE (SRP)
// A class should have one reason to change
// =============================================

// BAD: Class has multiple responsibilities
public class BadUserService
{
    public void RegisterUser(string email, string password)
    {
        // Validation
        if (string.IsNullOrWhiteSpace(email) || password.Length < 8)
            throw new ArgumentException("Invalid input");

        // Save to database
        // SaveToFile(email, password); // Wrong responsibility

        // Send email
        // SendWelcomeEmail(email); // Wrong responsibility

        // Log
        // LogRegistration(email); // Wrong responsibility
    }
}

// GOOD: Each class has single responsibility
public class UserService
{
    private readonly IUserValidator _validator;
    private readonly IUserRepository _repository;

    public UserService(IUserValidator validator, IUserRepository repository)
    {
        _validator = validator;
        _repository = repository;
    }

    public void RegisterUser(string email, string password)
    {
        _validator.Validate(email, password);
        _repository.Save(new User(email, password));
    }
}

public interface IUserValidator
{
    void Validate(string email, string password);
}

public class UserValidator : IUserValidator
{
    public void Validate(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required", nameof(email));

        if (password.Length < 8)
            throw new ArgumentException("Password must be at least 8 characters", nameof(password));
    }
}

public interface IUserRepository
{
    void Save(User user);
}

public record User(string Email, string Password);

// Email service - separate responsibility
public interface IEmailService
{
    Task SendWelcomeEmailAsync(string email);
}

// Logging service - separate responsibility
public interface ILogService
{
    void Log(string message);
}

// =============================================
// 2. OPEN/CLOSED PRINCIPLE (OCP)
// Open for extension, closed for modification
// =============================================

// BAD: Must modify to add new shapes
public class BadAreaCalculator
{
    public double CalculateArea(object shape)
    {
        if (shape is Rectangle r)
            return r.Width * r.Height;

        if (shape is Circle c)
            return Math.PI * c.Radius * c.Radius;

        // Must modify this class to add new shapes
        throw new ArgumentException("Unknown shape");
    }
}

// GOOD: Open for extension via polymorphism
public interface IShape
{
    double CalculateArea();
}

public record Rectangle(double Width, double Height) : IShape
{
    public double CalculateArea() => Width * Height;
}

public record Circle(double Radius) : IShape
{
    public double CalculateArea() => Math.PI * Radius * Radius;
}

public record Triangle(double Base, double Height) : IShape
{
    public double CalculateArea() => 0.5 * Base * Height;
}

public class AreaCalculator
{
    public double CalculateTotalArea(IEnumerable<IShape> shapes) =>
        shapes.Sum(s => s.CalculateArea());
}

// Strategy pattern for OCP
public interface IDiscountStrategy
{
    bool AppliesTo(Customer customer);
    decimal Apply(decimal originalPrice);
}

public class DiscountCalculator
{
    private readonly IEnumerable<IDiscountStrategy> _strategies;

    public DiscountCalculator(IEnumerable<IDiscountStrategy> strategies)
    {
        _strategies = strategies;
    }

    public decimal CalculateDiscount(Customer customer, decimal originalPrice)
    {
        return _strategies
            .Where(s => s.AppliesTo(customer))
            .OrderByDescending(s => s.Apply(originalPrice))
            .FirstOrDefault()?.Apply(originalPrice) ?? 0;
    }
}

public record Customer(string Email, bool IsVip, DateTime RegistrationDate);

// Can add new discounts without modifying DiscountCalculator
public class VipDiscount : IDiscountStrategy
{
    public bool AppliesTo(Customer customer) => customer.IsVip;
    public decimal Apply(decimal originalPrice) => originalPrice * 0.2m;
}

public class LoyaltyDiscount : IDiscountStrategy
{
    public bool AppliesTo(Customer customer) =>
        (DateTime.UtcNow - customer.RegistrationDate).TotalDays > 365;

    public decimal Apply(decimal originalPrice) => originalPrice * 0.1m;
}

// =============================================
// 3. LISKOV SUBSTITUTION PRINCIPLE (LSP)
// Subtypes must be substitutable for their base types
// =============================================

// BAD: Violates LSP - Rectangle cannot be substituted for Square
public class BadRectangle
{
    public virtual int Width { get; set; }
    public virtual int Height { get; set; }

    public int Area() => Width * Height;
}

public class BadSquare : BadRectangle
{
    // Violation: setting Width affects Height, changing expected behavior
    public override int Width
    {
        get => base.Width;
        set { base.Width = value; base.Height = value; }
    }

    public override int Height
    {
        get => base.Height;
        set { base.Width = value; base.Height = value; }
    }
}

// GOOD: Separate shapes with proper inheritance
public abstract class ShapeLSP
{
    public abstract double Area();
}

public class RectangleLSP : ShapeLSP
{
    public double Width { get; set; }
    public double Height { get; set; }

    public override double Area() => Width * Height;
}

public class SquareLSP : ShapeLSP
{
    public double Side { get; set; }

    public override double Area() => Side * Side;
}

// Another LSP violation example
public class Bird
{
    public virtual void Fly() => Console.WriteLine("Flying...");
}

// BAD: Penguin cannot fly, violates LSP
public class BadPenguin : Bird
{
    public override void Fly() => throw new NotSupportedException("Penguins can't fly");
}

// GOOD: Separate flying and non-flying birds
public abstract class BirdLSP
{
    public abstract void Move();
}

public class FlyingBird : BirdLSP
{
    public override void Move() => Console.WriteLine("Flying...");
}

public class Penguin : BirdLSP
{
    public override void Move() => Console.WriteLine("Swimming...");
}

// =============================================
// 4. INTERFACE SEGREGATION PRINCIPLE (ISP)
// Clients shouldn't depend on interfaces they don't use
// =============================================

// BAD: Fat interface - forces implementers to implement unused methods
public interface IMultiFunctionDevice
{
    void Print();
    void Scan();
    void Fax();
}

public class BasicPrinter : IMultiFunctionDevice
{
    public void Print() { /* ... */ }
    public void Scan() { /* Not supported! */ }
    public void Fax() { /* Not supported! */ }
}

// GOOD: Segregated interfaces
public interface IPrinter
{
    void Print(string document);
}

public interface IScanner
{
    string Scan();
}

public interface IFax
{
    void Fax(string number, string document);
}

public class AdvancedPrinter : IPrinter, IScanner, IFax
{
    public void Print(string document) { /* ... */ }
    public string Scan() { /* ... */ return ""; }
    public void Fax(string number, string document) { /* ... */ }
}

public class SimplePrinter : IPrinter
{
    public void Print(string document) { /* ... */ }
}

// Another ISP example
public interface IReadOnlyRepository<T>
{
    T? GetById(int id);
    IEnumerable<T> GetAll();
}

public interface IWriteOnlyRepository<T>
{
    void Add(T entity);
    void Update(T entity);
    void Delete(int id);
}

public interface IRepository<T> : IReadOnlyRepository<T>, IWriteOnlyRepository<T>
{
}

// Some clients only need read access
public class ReportService
{
    private readonly IReadOnlyRepository<Order> _repository;

    public ReportService(IReadOnlyRepository<Order> repository)
    {
        _repository = repository;
    }

    public void GenerateReport()
    {
        var orders = _repository.GetAll();
        // Generate report...
    }
}

public record Order(int Id, string Customer);

// =============================================
// 5. DEPENDENCY INVERSION PRINCIPLE (DIP)
// Depend on abstractions, not concretions
// =============================================

// BAD: High-level module depends on low-level details
public class BadLightSwitch
{
    private readonly LightBulb _bulb = new();

    public void Toggle()
    {
        if (_bulb.IsOn)
            _bulb.TurnOff();
        else
            _bulb.TurnOn();
    }
}

public class LightBulb
{
    public bool IsOn { get; private set; }

    public void TurnOn() => IsOn = true;
    public void TurnOff() => IsOn = false;
}

// GOOD: Depend on abstraction
public interface ISwitchable
{
    void TurnOn();
    void TurnOff();
    bool IsOn { get; }
}

public class LightBulbDIP : ISwitchable
{
    public bool IsOn { get; private set; }

    public void TurnOn() => IsOn = true;
    public void TurnOff() => IsOn = false;
}

public class Fan : ISwitchable
{
    public bool IsOn { get; private set; }

    public void TurnOn() => IsOn = true;
    public void TurnOff() => IsOn = false;
}

public class Switch
{
    private readonly ISwitchable _device;

    public Switch(ISwitchable device)
    {
        _device = device;
    }

    public void Toggle()
    {
        if (_device.IsOn)
            _device.TurnOff();
        else
            _device.TurnOn();
    }
}

// =============================================
// 6. COMBINING SOLID - REFACTORING EXAMPLE
// =============================================

// Initial code: Violates multiple SOLID principles
public class BadOrderProcessor
{
    public void ProcessOrder(OrderSOLID order)
    {
        // SRP violation: validation, processing, notification, logging mixed
        if (string.IsNullOrEmpty(order.CustomerEmail))
            throw new Exception("Invalid email");

        if (order.Items.Count == 0)
            throw new Exception("No items");

        // Processing logic
        var total = order.Items.Sum(i => i.Price * i.Quantity);
        Console.WriteLine($"Processing order: {total}");

        // Payment
        if (order.PaymentMethod == "CreditCard")
        {
            // Credit card processing
        }

        // Notification
        Console.WriteLine($"Email sent to {order.CustomerEmail}");

        // Logging
        Console.WriteLine($"Order processed at {DateTime.UtcNow}");
    }
}

public record OrderSOLID(List<OrderItem> Items, string CustomerEmail, string PaymentMethod);
public record OrderItem(string Name, decimal Price, int Quantity);

// Refactored: Follows SOLID

// Validation (SRP)
public interface IOrderValidator
{
    ValidationResult Validate(OrderSOLID order);
}

public record ValidationResult(bool IsValid, string? ErrorMessage = null);

public class OrderValidator : IOrderValidator
{
    public ValidationResult Validate(OrderSOLID order)
    {
        if (string.IsNullOrEmpty(order.CustomerEmail))
            return ValidationResult.Invalid("Email is required");

        if (order.Items.Count == 0)
            return ValidationResult.Invalid("Order must have items");

        return ValidationResult.Valid();
    }
}

// Pricing (SRP)
public interface IOrderPricingService
{
    decimal CalculateTotal(OrderSOLID order);
}

public class OrderPricingService : IOrderPricingService
{
    public decimal CalculateTotal(OrderSOLID order) =>
        order.Items.Sum(i => i.Price * i.Quantity);
}

// Payment (OCP - strategy pattern)
public interface IPaymentProcessor
{
    bool CanProcess(string method);
    Task<bool> ProcessAsync(decimal amount);
}

// Notification (SRP, DIP)
public interface INotificationService
{
    Task NotifyAsync(string recipient, string message);
}

// Logging (SRP, DIP)
public interface ILoggerDIP
{
    void Log(string message);
}

// Orchestrator (DIP - depends on abstractions)
public class OrderProcessorSOLID
{
    private readonly IOrderValidator _validator;
    private readonly IOrderPricingService _pricingService;
    private readonly IEnumerable<IPaymentProcessor> _paymentProcessors;
    private readonly INotificationService _notificationService;
    private readonly ILoggerDIP _logger;

    public OrderProcessorSOLID(
        IOrderValidator validator,
        IOrderPricingService pricingService,
        IEnumerable<IPaymentProcessor> paymentProcessors,
        INotificationService notificationService,
        ILoggerDIP logger)
    {
        _validator = validator;
        _pricingService = pricingService;
        _paymentProcessors = paymentProcessors;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<bool> ProcessOrderAsync(OrderSOLID order)
    {
        // Validate
        var validation = _validator.Validate(order);
        if (!validation.IsValid)
        {
            _logger.Log($"Validation failed: {validation.ErrorMessage}");
            return false;
        }

        // Calculate total
        var total = _pricingService.CalculateTotal(order);

        // Process payment
        var processor = _paymentProcessors.FirstOrDefault(p => p.CanProcess(order.PaymentMethod));
        if (processor == null)
        {
            _logger.Log($"No payment processor for {order.PaymentMethod}");
            return false;
        }

        var paymentSuccess = await processor.ProcessAsync(total);
        if (!paymentSuccess)
        {
            _logger.Log("Payment failed");
            return false;
        }

        // Notify
        await _notificationService.NotifyAsync(order.CustomerEmail, $"Order processed: {total:C}");

        _logger.Log("Order processed successfully");
        return true;
    }
}

// =============================================
// 7. SOLID VIOLATION DETECTION
// =============================================

public class CodeSmellDetector
{
    // Signs of SRP violation:
    // - Class name has "And", "Or", or multiple verbs
    // - Class has multiple reasons to change
    // - Too many dependencies
    // - Long methods with multiple responsibilities

    // Signs of OCP violation:
    // - Many if/else or switch statements checking types
    // - Need to modify existing code to add features
    // - Type casting throughout code

    // Signs of LSP violation:
    // - Subclasses throw NotSupportedException
    // - Subclasses return null unexpectedly
    // - Client code checks type before using

    // Signs of ISP violation:
    // - Interface implementers throw NotSupportedException
    // - Interface has many methods
    // - Clients only use subset of interface

    // Signs of DIP violation:
    // - Direct instantiation of concrete classes
    // - High-level modules depend on low-level modules
    // - Hard to swap implementations
}

// =============================================
// 8. TEMPLATE METHOD (SOLID COMPLIANT)
// =============================================

public abstract class DataExporter
{
    // Template method - defines algorithm structure
    public async Task ExportAsync<T>(IEnumerable<T> data, string destination)
    {
        ValidateData(data);
        var formatted = FormatData(data);
        await WriteDataAsync(formatted, destination);
        await NotifyCompleteAsync(destination);
    }

    protected virtual void ValidateData<T>(IEnumerable<T> data)
    {
        if (data == null || !data.Any())
            throw new ArgumentException("Data cannot be empty");
    }

    protected abstract string FormatData<T>(IEnumerable<T> data);

    protected abstract Task WriteDataAsync(string formattedData, string destination);

    protected virtual Task NotifyCompleteAsync(string destination)
    {
        Console.WriteLine($"Export complete: {destination}");
        return Task.CompletedTask;
    }
}

public class CsvExporter : DataExporter
{
    protected override string FormatData<T>(IEnumerable<T> data)
    {
        // Convert to CSV format
        return "csv,data";
    }

    protected override Task WriteDataAsync(string formattedData, string destination)
    {
        return File.WriteAllTextAsync(destination, formattedData);
    }
}

public class JsonExporter : DataExporter
{
    protected override string FormatData<T>(IEnumerable<T> data)
    {
        return System.Text.Json.JsonSerializer.Serialize(data);
    }

    protected override Task WriteDataAsync(string formattedData, string destination)
    {
        return File.WriteAllTextAsync(destination, formattedData);
    }
}
