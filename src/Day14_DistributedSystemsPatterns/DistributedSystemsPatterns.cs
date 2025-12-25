namespace Day14_DistributedSystemsPatterns;

/// <summary>
/// Day 14: Distributed Systems Patterns
///
/// Learning Objectives:
/// 1. Retry patterns (exponential backoff, circuit breaker)
/// 2. Timeout patterns
/// 3. Bulkhead pattern (isolation)
/// 4. Idempotency
/// 5. Distributed transactions (Saga, 2PC)
/// 6. Eventual consistency
/// 7. Leader election
/// 8. Distributed locking
/// 9. Service discovery
/// 10. Health checks
/// </summary>

// =============================================
// 1. RETRY PATTERN WITH EXPONENTIAL BACKOFF
// =============================================

public interface IRetryPolicy
{
    Task<T> ExecuteAsync<T>(Func<Task<T>> operation, CancellationToken ct = default);
}

public class RetryPolicy : IRetryPolicy
{
    private readonly int _maxRetries;
    private readonly TimeSpan _initialDelay;
    private readonly TimeSpan _maxDelay;
    private readonly Func<Exception, bool>? _shouldRetry;

    public RetryPolicy(
        int maxRetries = 3,
        TimeSpan? initialDelay = null,
        TimeSpan? maxDelay = null,
        Func<Exception, bool>? shouldRetry = null)
    {
        _maxRetries = maxRetries;
        _initialDelay = initialDelay ?? TimeSpan.FromSeconds(1);
        _maxDelay = maxDelay ?? TimeSpan.FromSeconds(30);
        _shouldRetry = shouldRetry;
    }

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation, CancellationToken ct = default)
    {
        int attempt = 0;
        TimeSpan delay = _initialDelay;

        while (true)
        {
            attempt++;

            try
            {
                return await operation();
            }
            catch (Exception ex) when (attempt < _maxRetries && ShouldRetry(ex))
            {
                await Task.Delay(delay, ct);

                // Exponential backoff with jitter
                delay = TimeSpan.FromMilliseconds(Math.Min(
                    _maxDelay.TotalMilliseconds,
                    delay.TotalMilliseconds * 2 + Random.Shared.Next(0, 100)));
            }
        }
    }

    private bool ShouldRetry(Exception ex) =>
        _shouldRetry?.Invoke(ex) ??
        ex is TimeoutException or
           HttpRequestException or
           TaskCanceledException;
}

// Predefined retry policies
public static class RetryPolicies
{
    public static IRetryPolicy Immediate(int maxRetries = 3) =>
        new RetryPolicy(maxRetries, TimeSpan.Zero, TimeSpan.Zero);

    public static IRetryPolicy FixedDelay(int maxRetries, TimeSpan delay) =>
        new RetryPolicy(maxRetries, delay, delay);

    public static IRetryPolicy ExponentialBackoff(int maxRetries = 5) =>
        new RetryPolicy(maxRetries, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));

    public static IRetryPolicy ForTransientErrors(int maxRetries = 3) =>
        new RetryPolicy(maxRetries, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30),
            ex => ex is TimeoutException or HttpRequestException);
}

// =============================================
// 2. CIRCUIT BREAKER PATTERN
// =============================================

public enum CircuitState
{
    Closed,   // Normal operation
    Open,     // Circuit is open, requests fail fast
    HalfOpen  // Testing if service has recovered
}

public class CircuitBreaker
{
    private readonly int _failureThreshold;
    private readonly TimeSpan _openDuration;
    private readonly object _lock = new();

    private CircuitState _state = CircuitState.Closed;
    private int _failureCount;
    private DateTime? _openedAt;
    private DateTime? _lastSuccessTime;

    public CircuitBreaker(int failureThreshold = 5, TimeSpan? openDuration = null)
    {
        _failureThreshold = failureThreshold;
        _openDuration = openDuration ?? TimeSpan.FromSeconds(60);
    }

    public CircuitState State => _state;

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        lock (_lock)
        {
            if (_state == CircuitState.Open)
            {
                if (DateTime.UtcNow - _openedAt < _openDuration)
                    throw new CircuitBrokenException("Circuit is open");

                // Try to recover
                _state = CircuitState.HalfOpen;
            }
        }

        try
        {
            var result = await operation();
            RecordSuccess();
            return result;
        }
        catch
        {
            RecordFailure();
            throw;
        }
    }

    private void RecordSuccess()
    {
        lock (_lock)
        {
            _failureCount = 0;
            _lastSuccessTime = DateTime.UtcNow;
            _state = CircuitState.Closed;
        }
    }

    private void RecordFailure()
    {
        lock (_lock)
        {
            _failureCount++;
            _lastSuccessTime = null;

            if (_failureCount >= _failureThreshold)
            {
                _state = CircuitState.Open;
                _openedAt = DateTime.UtcNow;
            }
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _state = CircuitState.Closed;
            _failureCount = 0;
            _openedAt = null;
        }
    }
}

public class CircuitBrokenException : Exception
{
    public CircuitBrokenException(string message) : base(message) { }
}

// =============================================
// 3. BULKHEAD PATTERN (ISOLATION)
// =============================================

public class Bulkhead
{
    private readonly SemaphoreSlim _semaphore;
    private readonly int _maxConcurrency;
    private readonly int _queueLength;

    public Bulkhead(int maxConcurrency, int queueLength = 0)
    {
        _maxConcurrency = maxConcurrency;
        _queueLength = queueLength;
        _semaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency + queueLength);
    }

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> operation, CancellationToken ct = default)
    {
        // Try to acquire semaphore (with queue wait)
        if (!await _semaphore.WaitAsync(TimeSpan.FromSeconds(5), ct))
            throw new BulkheadRejectedException($"Bulkhead queue full: {_queueLength}");

        try
        {
            return await operation();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public int CurrentCount => _maxConcurrency - _semaphore.CurrentCount;
    public int AvailableCount => _semaphore.CurrentCount;
}

public class BulkheadRejectedException : Exception
{
    public BulkheadRejectedException(string message) : base(message) { }
}

// =============================================
// 4. TIMEOUT PATTERN
// =============================================

public static class TimeoutHelper
{
    public static async Task<T> WithTimeout<T>(
        Func<Task<T>> operation,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);

        try
        {
            return await operation().WaitAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Operation timed out after {timeout}");
        }
    }

    public static async Task WithTimeout(
        Func<Task> operation,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);

        try
        {
            await operation().WaitAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Operation timed out after {timeout}");
        }
    }
}

// =============================================
// 5. IDEMPOTENCY
// =============================================

public interface IIdempotentOperation
{
    string OperationId { get; }
    Task<T> ExecuteOnceAsync<T>(Func<Task<T>> operation);
}

public class IdempotentCache
{
    private readonly Dictionary<string, CacheEntry> _cache = new();
    private readonly TimeSpan _expiration;

    public IdempotentCache(TimeSpan? expiration = null)
    {
        _expiration = expiration ?? TimeSpan.FromHours(24);
    }

    public async Task<T> GetOrExecuteAsync<T>(
        string key,
        Func<Task<T>> operation,
        CancellationToken ct = default)
    {
        // Check cache
        lock (_cache)
        {
            if (_cache.TryGetValue(key, out var entry))
            {
                if (DateTime.UtcNow - entry.Timestamp < _expiration)
                {
                    return (T)entry.Result!;
                }
                else
                {
                    _cache.Remove(key);
                }
            }
        }

        // Execute operation
        var result = await operation();

        // Cache result
        lock (_cache)
        {
            _cache[key] = new CacheEntry
            {
                Result = result,
                Timestamp = DateTime.UtcNow
            };
        }

        return result;
    }

    public void Invalidate(string key)
    {
        lock (_cache)
        {
            _cache.Remove(key);
        }
    }

    private class CacheEntry
    {
        public object? Result { get; set; }
        public DateTime Timestamp { get; set; }
    }
}

// Idempotent HTTP request helper
public static class IdempotentHttpClient
{
    public static async Task<T> PostIdempotentAsync<T>(
        HttpClient client,
        string requestUri,
        string idempotencyKey,
        object content,
        CancellationToken ct = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
        request.Content = JsonContent.Create(content);
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>(ct: ct)
            ?? throw new InvalidOperationException("Failed to deserialize response");
    }
}

// =============================================
// 6. DISTRIBUTED LOCKING
// =============================================

public interface IDistributedLock
{
    Task<IDistributedLockHandle?> TryAcquireAsync(
        string key,
        TimeSpan expiry,
        TimeSpan? timeout = null,
        CancellationToken ct = default);
}

public interface IDistributedLockHandle : IDisposable
{
    string Key { get; }
    DateTime ExpiresAt { get; }
}

// In-memory distributed lock (for single instance)
public class InMemoryDistributedLock : IDistributedLock
{
    private readonly Dictionary<string, LockEntry> _locks = new();
    private readonly object _lockObj = new();

    public async Task<IDistributedLockHandle?> TryAcquireAsync(
        string key,
        TimeSpan expiry,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        var timeoutTime = timeout.HasValue ? DateTime.UtcNow.Add(timeout.Value) : null;

        while (!ct.IsCancellationRequested)
        {
            lock (_lockObj)
            {
                // Clean expired locks
                var now = DateTime.UtcNow;
                foreach (var (k, v) in _locks.ToList())
                {
                    if (v.ExpiresAt < now)
                        _locks.Remove(k);
                }

                // Try to acquire
                if (!_locks.ContainsKey(key))
                {
                    _locks[key] = new LockEntry
                    {
                        Key = key,
                        ExpiresAt = DateTime.UtcNow.Add(expiry)
                    };

                    return new LockHandle(this, key, DateTime.UtcNow.Add(expiry));
                }
            }

            // Check timeout
            if (timeoutTime.HasValue && DateTime.UtcNow >= timeoutTime.Value)
                return null;

            await Task.Delay(50, ct);
        }

        return null;
    }

    public void Release(string key)
    {
        lock (_lockObj)
        {
            _locks.Remove(key);
        }
    }

    private class LockEntry
    {
        public string Key { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
    }

    private class LockHandle : IDistributedLockHandle
    {
        private readonly InMemoryDistributedLock _lock;
        private bool _disposed = false;

        public LockHandle(InMemoryDistributedLock @lock, string key, DateTime expiresAt)
        {
            _lock = @lock;
            Key = key;
            ExpiresAt = expiresAt;
        }

        public string Key { get; }
        public DateTime ExpiresAt { get; }

        public void Dispose()
        {
            if (!_disposed)
            {
                _lock.Release(Key);
                _disposed = true;
            }
        }
    }
}

// =============================================
// 7. LEADER ELECTION
// =============================================

public interface ILeaderElection
{
    Task<bool> IsLeaderAsync(CancellationToken ct = default);
    Task<string?> GetLeaderIdAsync(CancellationToken ct = default);
    Task ParticipateAsync(CancellationToken ct = default);
}

public class LeaderElection : ILeaderElection
{
    private readonly string _instanceId;
    private readonly IDistributedLock _lock;
    private readonly TimeSpan _lockTtl;
    private readonly TimeSpan _renewInterval;

    public LeaderElection(
        string instanceId,
        IDistributedLock lock,
        TimeSpan lockTtl,
        TimeSpan? renewInterval = null)
    {
        _instanceId = instanceId;
        _lock = lock;
        _lockTtl = lockTtl;
        _renewInterval = renewInterval ?? TimeSpan.FromSeconds(5);
    }

    public async Task<bool> IsLeaderAsync(CancellationToken ct = default)
    {
        var leaderId = await GetLeaderIdAsync(ct);
        return leaderId == _instanceId;
    }

    public async Task<string?> GetLeaderIdAsync(CancellationToken ct = default)
    {
        // This would read from a distributed store
        return null;
    }

    public async Task ParticipateAsync(CancellationToken ct = default)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var handle = await _lock.TryAcquireAsync("leader-election", _lockTtl, timeout: TimeSpan.Zero, ct);

                if (handle != null)
                {
                    // We are the leader
                    using (handle)
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            // Renew leadership periodically
                            await Task.Delay(_renewInterval, ct);

                            // Extend lock
                            handle.Dispose();
                            handle = await _lock.TryAcquireAsync("leader-election", _lockTtl, timeout: TimeSpan.FromSeconds(1), ct);

                            if (handle == null)
                                break; // Lost leadership
                        }
                    }
                }

                // Wait before retrying
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }
}

// =============================================
// 8. HEALTH CHECKS
// =============================================

public record HealthCheckResult(bool IsHealthy, string? Description = null, Dictionary<string, object>? Data = null);

public interface IHealthCheck
{
    string Name { get; }
    Task<HealthCheckResult> CheckAsync(CancellationToken ct = default);
}

public class HealthChecker
{
    private readonly List<IHealthCheck> _checks = new();

    public void RegisterCheck(IHealthCheck check) => _checks.Add(check);

    public async Task<Dictionary<string, HealthCheckResult>> CheckAllAsync(CancellationToken ct = default)
    {
        var results = new Dictionary<string, HealthCheckResult>();

        var tasks = _checks.Select(async check =>
        {
            try
            {
                var result = await check.CheckAsync(ct);
                return (check.Name, Result: result);
            }
            catch (Exception ex)
            {
                return (check.Name, Result: new HealthCheckResult(false, ex.Message));
            }
        });

        await Task.WhenAll(tasks.Select(t => t.AsTask()));

        foreach (var task in tasks)
        {
            var (name, result) = await task;
            results[name] = result;
        }

        return results;
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        var results = await CheckAllAsync(ct);
        return results.Values.All(r => r.IsHealthy);
    }
}

// Sample health checks
public class DatabaseHealthCheck : IHealthCheck
{
    public string Name => "database";

    public async Task<HealthCheckResult> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            // Try to connect to database
            // await _dbConnection.ExecuteAsync("SELECT 1", ct);

            await Task.Delay(10, ct); // Simulate check

            return new HealthCheckResult(true, "Database is healthy",
                new Dictionary<string, object> { ["latency_ms"] = 10 });
        }
        catch (Exception ex)
        {
            return new HealthCheckResult(false, $"Database error: {ex.Message}");
        }
    }
}

public class ExternalServiceHealthCheck : IHealthCheck
{
    private readonly HttpClient _httpClient;
    private readonly string _serviceUrl;

    public ExternalServiceHealthCheck(HttpClient httpClient, string serviceUrl)
    {
        _httpClient = httpClient;
        _serviceUrl = serviceUrl;
        Name = $"external-{serviceUrl}";
    }

    public string Name { get; }

    public async Task<HealthCheckResult> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetAsync(_serviceUrl + "/health", ct);
            return response.IsSuccessStatusCode
                ? new HealthCheckResult(true)
                : new HealthCheckResult(false, $"Status: {response.StatusCode}");
        }
        catch (Exception ex)
        {
            return new HealthCheckResult(false, ex.Message);
        }
    }
}

// =============================================
// 9. SERVICE DISCOVERY
// =============================================

public record ServiceInstance(string Id, string Address, int Port, IReadOnlyDictionary<string, string> Tags);

public interface IServiceRegistry
{
    Task RegisterAsync(ServiceInstance instance, CancellationToken ct = default);
    Task DeregisterAsync(string instanceId, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceInstance>> DiscoverAsync(string serviceName, CancellationToken ct = default);
}

public class InMemoryServiceRegistry : IServiceRegistry
{
    private readonly Dictionary<string, List<ServiceInstance>> _services = new();

    public Task RegisterAsync(ServiceInstance instance, CancellationToken ct = default)
    {
        lock (_services)
        {
            if (!_services.ContainsKey(instance.Address))
                _services[instance.Address] = new List<ServiceInstance>();

            _services[instance.Address].Add(instance);
        }

        return Task.CompletedTask;
    }

    public Task DeregisterAsync(string instanceId, CancellationToken ct = default)
    {
        lock (_services)
        {
            foreach (var (serviceName, instances) in _services.ToList())
            {
                instances.RemoveAll(i => i.Id == instanceId);
                if (instances.Count == 0)
                    _services.Remove(serviceName);
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ServiceInstance>> DiscoverAsync(string serviceName, CancellationToken ct = default)
    {
        lock (_services)
        {
            return Task.FromResult<IReadOnlyList<ServiceInstance>>(
                _services.GetValueOrDefault(serviceName, new List<ServiceInstance>()).ToList());
        }
    }
}

// Load balancer with service discovery
public class ServiceLoadBalancer
{
    private readonly IServiceRegistry _registry;
    private readonly string _serviceName;
    private LoadBalancingMode _mode = LoadBalancingMode.RoundRobin;
    private int _roundRobinIndex = 0;

    public ServiceLoadBalancer(IServiceRegistry registry, string serviceName)
    {
        _registry = registry;
        _serviceName = serviceName;
    }

    public async Task<Uri?> GetServiceAddressAsync(CancellationToken ct = default)
    {
        var instances = await _registry.DiscoverAsync(_serviceName, ct);
        if (instances.Count == 0)
            return null;

        return _mode switch
        {
            LoadBalancingMode.RoundRobin => GetRoundRobin(instances),
            LoadBalancingMode.Random => GetRandom(instances),
            LoadBalancingMode.LeastConnections => GetLeastConnections(instances),
            _ => GetRoundRobin(instances)
        };
    }

    private Uri GetRoundRobin(List<ServiceInstance> instances)
    {
        var instance = instances[_roundRobinIndex % instances.Count];
        _roundRobinIndex++;
        return new Uri($"http://{instance.Address}:{instance.Port}");
    }

    private Uri GetRandom(List<ServiceInstance> instances)
    {
        var instance = instances[Random.Shared.Next(instances.Count)];
        return new Uri($"http://{instance.Address}:{instance.Port}");
    }

    private Uri GetLeastConnections(List<ServiceInstance> instances)
    {
        // This would track active connections per instance
        return GetRoundRobin(instances);
    }
}

public enum LoadBalancingMode
{
    RoundRobin,
    Random,
    LeastConnections,
    IpHash
}

// =============================================
// 10. REQUEST CORRELATION (DISTRIBUTED TRACING)
// =============================================

public static class CorrelationContext
{
    private static readonly AsyncLocal<string> _correlationId = new();

    public static string CorrelationId
    {
        get => _correlationId.Value ?? Guid.NewGuid().ToString();
        set => _correlationId.Value = value;
    }

    public static IDisposable BeginScope(string? correlationId = null)
    {
        var parentId = _correlationId.Value;
        _correlationId.Value = correlationId ?? Guid.NewGuid().ToString();

        return new Scope(parentId);
    }

    private class Scope : IDisposable
    {
        private readonly string? _previousId;

        public Scope(string? previousId)
        {
            _previousId = previousId;
        }

        public void Dispose()
        {
            _correlationId.Value = _previousId;
        }
    }
}

public class CorrelationMiddleware
{
    private readonly RequestDelegate _next;

    public CorrelationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Extract or generate correlation ID
        var correlationId = context.Request.Headers.TryGetValue("X-Correlation-ID", out var values)
            ? values.FirstOrDefault()
            : Guid.NewGuid().ToString();

        CorrelationContext.CorrelationId = correlationId;

        // Add to response
        context.Response.Headers.Append("X-Correlation-ID", correlationId);

        await _next(context);
    }
}
