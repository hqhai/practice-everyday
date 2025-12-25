using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Web;

namespace Day13_SecurityBestPractices;

/// <summary>
/// Day 13: Security Best Practices for Senior Developers
///
/// Learning Objectives:
/// 1. Password hashing and verification
/// 2. Secure token generation (JWT, API keys)
/// 3. Encryption/Decryption (symmetric, asymmetric)
/// 4. Input validation and sanitization
/// 5. SQL Injection prevention
/// 6. XSS prevention
/// 7. CSRF protection
/// 8. Secure configuration management
/// 9. Secrets management
/// 10. Secure communication (HTTPS, certificate pinning)
/// </summary>

// =============================================
// 1. PASSWORD HASHING WITH PBKDF2/BCRYPT/ARGON2
// =============================================

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public class PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 10000;
    private static readonly HashAlgorithmName _hashAlgorithm = HashAlgorithmName.SHA256;

    public string Hash(string password)
    {
        // Generate random salt
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);

        // Create hash
        var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, _hashAlgorithm);
        byte[] hash = pbkdf2.GetBytes(HashSize);

        // Combine salt and hash
        byte[] hashBytes = new byte[SaltSize + HashSize];
        Array.Copy(salt, 0, hashBytes, 0, SaltSize);
        Array.Copy(hash, 0, hashBytes, SaltSize, HashSize);

        return Convert.ToBase64String(hashBytes);
    }

    public bool Verify(string password, string hash)
    {
        byte[] hashBytes = Convert.FromBase64String(hash);

        // Extract salt
        byte[] salt = new byte[SaltSize];
        Array.Copy(hashBytes, 0, salt, 0, SaltSize);

        // Compute hash of provided password
        var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, _hashAlgorithm);
        byte[] computedHash = pbkdf2.GetBytes(HashSize);

        // Compare
        for (int i = 0; i < HashSize; i++)
        {
            if (hashBytes[SaltSize + i] != computedHash[i])
                return false;
        }

        return true;
    }
}

// For production, use bcrypt or Argon2 (requires NuGet packages)
// Example: Install-Package BCrypt.Net-Next

// =============================================
// 2. SECURE RANDOM GENERATION
// =============================================

public static class SecureRandom
{
    // GOOD: Cryptographically secure random
    public static string GenerateToken(int byteLength = 32)
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(byteLength);
        return Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');
    }

    public static string GenerateApiKey()
    {
        // Prefix + random bytes + checksum
        string prefix = "pk_";
        byte[] randomBytes = RandomNumberGenerator.GetBytes(16);
        string randomPart = Convert.ToHexString(randomBytes).ToLower();
        return $"{prefix}{randomPart}";
    }

    public static string GenerateOTP(int digits = 6)
    {
        // Using cryptographically secure random
        Span<byte> bytes = stackalloc byte[4];
        RandomNumberGenerator.GetBytes(bytes);

        uint value = BitConverter.ToUInt32(bytes);
        uint otp = value % (uint)Math.Pow(10, digits);

        return otp.ToString().PadLeft(digits, '0');
    }

    // BAD: Don't use Random for security
    // public static string BadToken() => Guid.NewGuid().ToString(); // Predictable in some scenarios
    // public static string BadRandom() => new Random().Next().ToString(); // Not secure
}

// =============================================
// 3. ENCRYPTION/DECRYPTION
// =============================================

public interface IEncryptionService
{
    string Encrypt(string plaintext);
    string Decrypt(string ciphertext);
}

public class AesEncryptionService : IEncryptionService
{
    private readonly byte[] _key;
    private readonly byte[] _iv;

    public AesEncryptionService(string keyBase64)
    {
        _key = Convert.FromBase64String(keyBase64);
        _iv = new byte[16]; // IV should be unique per encryption

        // For production: use different IV per message and store it with the ciphertext
    }

    public string Encrypt(string plaintext)
    {
        using var aes = Aes.Create();
        aes.Key = _key;
        aes.IV = _iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        byte[] plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] ciphertext = encryptor.TransformFinalBlock(plaintextBytes, 0, plaintextBytes.Length);

        // Return IV + ciphertext for decryption
        byte[] result = new byte[aes.IV.Length + ciphertext.Length];
        Array.Copy(aes.IV, 0, result, 0, aes.IV.Length);
        Array.Copy(ciphertext, 0, result, aes.IV.Length, ciphertext.Length);

        return Convert.ToBase64String(result);
    }

    public string Decrypt(string ciphertext)
    {
        byte[] ciphertextBytes = Convert.FromBase64String(ciphertext);

        using var aes = Aes.Create();
        aes.Key = _key;

        // Extract IV from ciphertext
        Array.Copy(ciphertextBytes, 0, aes.IV, 0, aes.IV.Length);

        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var decryptor = aes.CreateDecryptor();
        byte[] ciphertextOnly = new byte[ciphertextBytes.Length - aes.IV.Length];
        Array.Copy(ciphertextBytes, aes.IV.Length, ciphertextOnly, 0, ciphertextOnly.Length);

        byte[] plaintext = decryptor.TransformFinalBlock(ciphertextOnly, 0, ciphertextOnly.Length);
        return Encoding.UTF8.GetString(plaintext);
    }
}

// Asymmetric encryption (RSA)
public class RsaKeyGenerator
{
    public static (string PublicKey, string PrivateKey) GenerateKeyPair(int keySize = 2048)
    {
        using var rsa = RSA.Create(keySize);

        string publicKey = ExportPublicKey(rsa);
        string privateKey = ExportPrivateKey(rsa);

        return (publicKey, privateKey);
    }

    private static string ExportPublicKey(RSA rsa)
    {
        byte[] publicKeyBytes = rsa.ExportSubjectPublicKeyInfo();
        return Convert.ToBase64String(publicKeyBytes);
    }

    private static string ExportPrivateKey(RSA rsa)
    {
        byte[] privateKeyBytes = rsa.ExportRSAPrivateKey();
        return Convert.ToBase64String(privateKeyBytes);
    }
}

public class RsaEncryption
{
    private readonly RSA _rsa;

    public RsaEncryption(string publicKeyBase64)
    {
        _rsa = RSA.Create();
        _rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKeyBase64), out _);
    }

    public byte[] Encrypt(byte[] data)
    {
        return _rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA256);
    }

    public void Dispose() => _rsa.Dispose();
}

// =============================================
// 4. INPUT VALIDATION AND SANITIZATION
// =============================================

public class InputValidator
{
    public class ValidationResult
    {
        public bool IsValid { get; init; }
        public List<string> Errors { get; init; } = new();

        public static ValidationResult Valid() => new() { IsValid = true };
        public static ValidationResult Invalid(string error) => new()
        {
            IsValid = false,
            Errors = new() { error }
        };
    }

    public static ValidationResult ValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return ValidationResult.Invalid("Email is required");

        // Basic validation - use proper email validation library for production
        if (!email.Contains('@') || !email.Contains('.'))
            return ValidationResult.Invalid("Invalid email format");

        if (email.Length > 254)
            return ValidationResult.Invalid("Email too long");

        return ValidationResult.Valid();
    }

    public static ValidationResult ValidatePassword(string password)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(password))
            errors.Add("Password is required");

        if (password.Length < 12)
            errors.Add("Password must be at least 12 characters");

        if (!password.Any(char.IsUpper))
            errors.Add("Password must contain uppercase letter");

        if (!password.Any(char.IsLower))
            errors.Add("Password must contain lowercase letter");

        if (!password.Any(char.IsDigit))
            errors.Add("Password must contain digit");

        if (password.Contains(' '))
            errors.Add("Password cannot contain spaces");

        return errors.Count == 0
            ? ValidationResult.Valid()
            : new ValidationResult { IsValid = false, Errors = errors };
    }

    public static string SanitizeHtml(string input)
    {
        // For production: use HtmlSanitizer library
        // Basic sanitization - encode HTML
        return System.Net.WebUtility.HtmlEncode(input);
    }

    public static string SanitizeSql(string input)
    {
        // For production: Use parameterized queries!
        // This is just for illustration
        return input.Replace("'", "''");
    }
}

// =============================================
// 5. SQL INJECTION PREVENTION
// =============================================

// BAD: String concatenation - vulnerable to SQL injection
public class BadUserRepository
{
    public User GetUser(string username, string password)
    {
        string sql = $"SELECT * FROM Users WHERE Username = '{username}' AND Password = '{password}'";
        // Execute SQL - VULNERABLE!
        return new User();
    }

    private record User();
}

// GOOD: Parameterized queries
public class GoodUserRepository
{
    public User GetUser(string username, string password)
    {
        // Use Dapper, EF Core, or other ORM with parameterization
        // string sql = "SELECT * FROM Users WHERE Username = @Username AND Password = @Password";
        // return connection.QuerySingle<User>(sql, new { Username = username, Password = password });

        return new User();
    }

    private record User();
}

// =============================================
// 6. XSS PREVENTION
// =============================================

public class XssPrevention
{
    // When outputting user input to HTML, always encode
    public static string EncodeForHtml(string input)
    {
        return System.Net.WebUtility.HtmlEncode(input);
    }

    // For JavaScript context
    public static string EncodeForJavaScript(string input)
    {
        return System.Web.HttpUtility.JavaScriptStringEncode(input);
    }

    // For URL context
    public static string EncodeForUrl(string input)
    {
        return System.Net.WebUtility.UrlEncode(input);
    }

    // Content Security Policy headers should be set
    public static string GetCspHeader() =>
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'";
}

// =============================================
// 7. CSRF PROTECTION
// =============================================

public interface IAntiForgeryService
{
    string GenerateToken();
    bool ValidateToken(string token);
}

public class AntiForgeryService : IAntiForgeryService
{
    private readonly IHttpContextAccessor _contextAccessor;

    public AntiForgeryService(IHttpContextAccessor contextAccessor)
    {
        _contextAccessor = contextAccessor;
    }

    public string GenerateToken()
    {
        // In ASP.NET Core, use built-in antiforgery
        // var tokens = _antiforgery.GetAndStoreTokens(_contextAccessor.HttpContext);
        // return tokens.RequestToken;

        // Custom implementation (simplified)
        var token = SecureRandom.GenerateToken(32);
        // Store in session/cookie
        return token;
    }

    public bool ValidateToken(string token)
    {
        // Validate against stored token
        // In production: Use framework's built-in validation
        return true;
    }
}

// =============================================
// 8. SECURE CONFIGURATION
// =============================================

public class SecurityHeaders
{
    public static void ApplySecurityHeaders(HttpContext context)
    {
        // Prevent clickjacking
        context.Response.Headers.Append("X-Frame-Options", "DENY");

        // Prevent MIME type sniffing
        context.Response.Headers.Append("X-Content-Type-Options", "nosniff");

        // Enable browser XSS filter
        context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");

        // Content Security Policy
        context.Response.Headers.Append("Content-Security-Policy",
            "default-src 'self'; " +
            "script-src 'self' 'unsafe-inline' 'unsafe-eval'; " +
            "style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data: https:; " +
            "font-src 'self';");

        // Strict Transport Security (only over HTTPS)
        context.Response.Headers.Append("Strict-Transport-Security", "max-age=31536000; includeSubDomains");

        // Referrer Policy
        context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");

        // Permissions Policy
        context.Response.Headers.Append("Permissions-Policy",
            "geolocation=(), " +
            "microphone=(), " +
            "camera=()");
    }
}

// =============================================
// 9. SECRETS MANAGEMENT
// =============================================

public interface ISecretProvider
{
    Task<string> GetSecretAsync(string secretName);
}

// Azure Key Vault example pattern
public class KeyVaultSecretProvider : ISecretProvider
{
    private readonly SecretClient _secretClient;

    public KeyVaultSecretProvider(string vaultUri, TokenCredential credential)
    {
        _secretClient = new SecretClient(new Uri(vaultUri), credential);
    }

    public async Task<string> GetSecretAsync(string secretName)
    {
        KeyVaultSecret secret = await _secretClient.GetSecretAsync(secretName);
        return secret.Value;
    }
}

// Environment variable fallback
public class EnvironmentSecretProvider : ISecretProvider
{
    public Task<string> GetSecretAsync(string secretName)
    {
        // Check environment variable with secure name
        string envName = $"SECRET_{secretName.ToUpper().Replace("-", "_")}";
        string? value = Environment.GetEnvironmentVariable(envName);

        return value != null
            ? Task.FromResult(value)
            : throw new InvalidOperationException($"Secret {secretName} not found");
    }
}

// Secret provider with fallback chain
public class ChainedSecretProvider : ISecretProvider
{
    private readonly List<ISecretProvider> _providers;

    public ChainedSecretProvider(params ISecretProvider[] providers)
    {
        _providers = providers.ToList();
    }

    public async Task<string> GetSecretAsync(string secretName)
    {
        foreach (var provider in _providers)
        {
            try
            {
                return await provider.GetSecretAsync(secretName);
            }
            catch
            {
                // Try next provider
            }
        }

        throw new InvalidOperationException($"Secret {secretName} not found in any provider");
    }
}

// =============================================
// 10. JWT TOKEN HANDLING
// =============================================

public interface IJwtService
{
    string GenerateToken(Claim[] claims, TimeSpan expiration);
    ClaimsPrincipal? ValidateToken(string token);
}

public class JwtService : IJwtService
{
    private readonly byte[] _secret;
    private readonly string _issuer;
    private readonly string _audience;

    public JwtService(string secretBase64, string issuer, string audience)
    {
        _secret = Convert.FromBase64String(secretBase64);
        _issuer = issuer;
        _audience = audience;
    }

    public string GenerateToken(Claim[] claims, TimeSpan expiration)
    {
        // In production: Use System.IdentityModel.Tokens.Jwt library
        // var tokenHandler = new JwtSecurityTokenHandler();
        // var key = new SymmetricSecurityKey(_secret);
        // var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        //
        // var token = new JwtSecurityToken(
        //     issuer: _issuer,
        //     audience: _audience,
        //     claims: claims,
        //     expires: DateTime.UtcNow.Add(expiration),
        //     signingCredentials: credentials);
        //
        // return tokenHandler.WriteToken(token);

        return "jwt_token_here";
    }

    public ClaimsPrincipal? ValidateToken(string token)
    {
        // Implement JWT validation
        // return tokenHandler.ValidateToken(token, validationParameters, out _);
        return null;
    }
}

// =============================================
// 11. RATE LIMITING
// =============================================

public interface IRateLimiter
{
    Task<bool> IsAllowedAsync(string key, CancellationToken ct = default);
}

public class SlidingWindowRateLimiter : IRateLimiter
{
    private readonly ConcurrentDictionary<string, RateLimitEntry> _entries = new();
    private readonly int _maxRequests;
    private readonly TimeSpan _windowSize;

    public SlidingWindowRateLimiter(int maxRequests, TimeSpan windowSize)
    {
        _maxRequests = maxRequests;
        _windowSize = windowSize;
    }

    public async Task<bool> IsAllowedAsync(string key, CancellationToken ct = default)
    {
        var entry = _entries.AddOrUpdate(
            key,
            _ => new RateLimitEntry(),
            (_, existing) => existing
        );

        var now = DateTime.UtcNow;

        // Clean old entries
        var cutoff = now.Subtract(_windowSize);
        entry.Lock.EnterWriteLock();
        try
        {
            entry.Timestamps = entry.Timestamps
                .Where(t => t > cutoff)
                .ToList();

            if (entry.Timestamps.Count >= _maxRequests)
                return false;

            entry.Timestamps.Add(now);
            return true;
        }
        finally
        {
            entry.Lock.ExitWriteLock();
        }
    }

    private class RateLimitEntry
    {
        public List<DateTime> Timestamps { get; set; } = new();
        public ReaderWriterLockSlim Lock { get; } = new();
    }
}

// =============================================
// 12. SECURE API KEY VALIDATION
// =============================================

public class ApiKeyValidator
{
    private readonly HashSet<string> _validKeys;
    private readonly Dictionary<string, ApiKeyMetadata> _keyMetadata;

    public ApiKeyValidator()
    {
        _validKeys = new HashSet<string>();
        _keyMetadata = new Dictionary<string, ApiKeyMetadata>();
    }

    public bool ValidateKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return false;

        return _validKeys.Contains(apiKey);
    }

    public bool ValidateKeyWithPermissions(string apiKey, string requiredPermission)
    {
        if (!ValidateKey(apiKey))
            return false;

        if (_keyMetadata.TryGetValue(apiKey, out var metadata))
        {
            return metadata.Permissions.Contains(requiredPermission);
        }

        return false;
    }

    public void RegisterKey(string apiKey, ApiKeyMetadata metadata)
    {
        _validKeys.Add(apiKey);
        _keyMetadata[apiKey] = metadata;
    }
}

public record ApiKeyMetadata(
    string Owner,
    HashSet<string> Permissions,
    DateTime ExpiresAt
);

// =============================================
// 13. SECURE DATA MASKING
// =============================================

public static class DataMasker
{
    public static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "***";

        var parts = email.Split('@');
        if (parts.Length != 2)
            return "***";

        string username = parts[0];
        string domain = parts[1];

        if (username.Length <= 2)
            return $"***@{domain}";

        return $"{username[..2]}{new string('*', username.Length - 2)}@{domain}";
    }

    public static string MaskCreditCard(string cardNumber)
    {
        if (string.IsNullOrWhiteSpace(cardNumber))
            return "****";

        cardNumber = cardNumber.Replace(" ", "").Replace("-", "");
        if (cardNumber.Length < 4)
            return "****";

        return $"****{new string('*', cardNumber.Length - 4)}{cardNumber[^4..]}";
    }

    public static string MaskPhoneNumber(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return "***";

        // Mask all but last 4 digits
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length <= 4)
            return new string('*', digits.Length);

        return $"{new string('*', digits.Length - 4)}{digits[^4..]}";
    }
}
