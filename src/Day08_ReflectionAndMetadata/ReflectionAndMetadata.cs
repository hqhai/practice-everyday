using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Metadata;
using System.Text.Json;

namespace Day08_ReflectionAndMetadata;

/// <summary>
/// Day 8: Reflection, Metadata, and Code Generation
///
/// Learning Objectives:
/// 1. Reflection fundamentals and performance considerations
/// 2. Custom attributes and attribute usage
/// 3. Expression trees for dynamic code generation
/// 4. Source generators introduction
/// 5. Roslyn code analysis
/// 6. Dynamic type usage and ExpandoObject
/// 7. Member access via reflection vs compiled delegates
/// 8. Assembly scanning and plugin architecture
/// </summary>

// =============================================
// 1. REFLECTION BASICS
// =============================================

public static class ReflectionHelper
{
    // GOOD: Cache reflection results for performance
    private static readonly Dictionary<Type, PropertyInfo[]> _propertyCache = new();

    public static PropertyInfo[] GetPropertiesCached(Type type)
    {
        return _propertyCache.TryGetValue(type, out var props)
            ? props
            : _propertyCache[type] = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
    }

    public static T CreateInstance<T>(params object[] args) where T : notnull
    {
        return (T)Activator.CreateInstance(typeof(T), args)!;
    }

    public static object? CallMethod(object instance, string methodName, params object[] args)
    {
        var method = instance.GetType().GetMethod(methodName,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

        if (method == null)
            throw new MissingMethodException($"Method {methodName} not found");

        return method.Invoke(instance, args);
    }

    // Get all properties with their values
    public static Dictionary<string, object?> GetPropertyValues(object obj)
    {
        var result = new Dictionary<string, object?>();
        foreach (var prop in obj.GetType().GetProperties())
        {
            if (prop.CanRead)
                result[prop.Name] = prop.GetValue(obj);
        }
        return result;
    }

    // Copy properties from one object to another
    public static void CopyProperties<T>(T source, T target) where T : class
    {
        var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        foreach (var prop in props)
        {
            if (prop.CanRead && prop.CanWrite)
                prop.SetValue(target, prop.GetValue(source));
        }
    }
}

// =============================================
// 2. CUSTOM ATTRIBUTES
// =============================================

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property)]
public class AuditedAttribute : Attribute
{
    public string? Description { get; set; }
    public bool LogParameters { get; set; }
}

[AttributeUsage(AttributeTargets.Class)]
public class VersionedAttribute : Attribute
{
    public int Major { get; }
    public int Minor { get; }
    public string? Author { get; set; }

    public VersionedAttribute(int major, int minor)
    {
        Major = major;
        Minor = minor;
    }
}

[AttributeUsage(AttributeTargets.Property)]
public class DefaultValueAttribute : Attribute
{
    public object Value { get; }

    public DefaultValueAttribute(object value) => Value = value;
}

[AttributeUsage(AttributeTargets.Class)]
public class FeatureFlagAttribute : Attribute
{
    public string FlagName { get; }
    public bool DefaultValue { get; set; }

    public FeatureFlagAttribute(string flagName)
    {
        FlagName = flagName;
    }
}

// Example usage
[Audited(Description = "User entity", LogParameters = true)]
[Versioned(1, 0, Author = "Team")]
public class User
{
    [Audited] public int Id { get; set; }

    [DefaultValue("Anonymous")]
    public string? Name { get; set; }

    [Audited(LogParameters = true)]
    public string? Email { get; set; }
}

// Attribute processor
public static class AttributeProcessor
{
    public static void ProcessAuditedMembers(Type type)
    {
        var auditedMembers = type.GetMembers()
            .Where(m => m.GetCustomAttribute<AuditedAttribute>() != null);

        foreach (var member in auditedMembers)
        {
            var attr = member.GetCustomAttribute<AuditedAttribute>();
            Console.WriteLine($"{member.Name}: {attr?.Description ?? "No description"}");
        }
    }

    public static void ApplyDefaults(object obj)
    {
        var props = obj.GetType().GetProperties();
        foreach (var prop in props)
        {
            var defaultAttr = prop.GetCustomAttribute<DefaultValueAttribute>();
            if (defaultAttr != null && prop.GetValue(obj) == null)
            {
                prop.SetValue(obj, defaultAttr.Value);
            }
        }
    }
}

// =============================================
// 3. EXPRESSION TREES FOR DYNAMIC CODE
// =============================================

public static class ExpressionTreeHelper
{
    // Create a compiled delegate faster than reflection
    public static Func<T, object?> CreateGetter<T>(string propertyName)
    {
        var param = System.Linq.Expressions.Expression.Parameter(typeof(T), "x");
        var property = System.Linq.Expressions.Expression.Property(param, propertyName);
        var convert = System.Linq.Expressions.Expression.Convert(property, typeof(object));
        var lambda = System.Linq.Expressions.Expression.Lambda<Func<T, object?>>(convert, param);
        return lambda.Compile();
    }

    public static Action<T, object?> CreateSetter<T>(string propertyName)
    {
        var param = System.Linq.Expressions.Expression.Parameter(typeof(T), "obj");
        var value = System.Linq.Expressions.Expression.Parameter(typeof(object), "val");
        var property = System.Linq.Expressions.Expression.Property(param, propertyName);
        var converted = System.Linq.Expressions.Expression.Convert(value, property.Type);
        var assign = System.Linq.Expressions.Expression.Assign(property, converted);
        var lambda = System.Linq.Expressions.Expression.Lambda<Action<T, object?>>(assign, param, value);
        return lambda.Compile();
    }

    // Generic comparison by property name
    public static Comparison<T> CreateComparer<T>(string propertyName)
    {
        var paramX = System.Linq.Expressions.Expression.Parameter(typeof(T), "x");
        var paramY = System.Linq.Expressions.Expression.Parameter(typeof(T), "y");
        var property = System.Linq.Expressions.Expression.Property(paramX, propertyName);
        var compare = System.Linq.Expressions.Expression.Call(
            property,
            nameof(string.CompareTo),
            null,
            System.Linq.Expressions.Expression.Property(paramY, propertyName));
        var lambda = System.Linq.Expressions.Expression.Lambda<Comparison<T>>(compare, paramX, paramY);
        return lambda.Compile();
    }
}

// =============================================
// 4. FAST MEMBER ACCESS (COMPILED DELEGATES)
// =============================================

public static class FastAccessor
{
    private static readonly ConcurrentDictionary<(Type, string), Delegate> _getterCache = new();
    private static readonly ConcurrentDictionary<(Type, string), Delegate> _setterCache = new();

    public static Func<T, object?> GetGetter<T>(string propertyName)
    {
        var key = (typeof(T), propertyName);
        return (Func<T, object?>)(_getterCache.GetOrAdd(key, _ =>
            ExpressionTreeHelper.CreateGetter<T>(propertyName)));
    }

    public static Action<T, object?> GetSetter<T>(string propertyName)
    {
        var key = (typeof(T), propertyName);
        return (Action<T, object?>)(_setterCache.GetOrAdd(key, _ =>
            ExpressionTreeHelper.CreateSetter<T>(propertyName)));
    }

    // Usage example - much faster than reflection
    public static object? GetValueFast<T>(T obj, string propertyName) =>
        GetGetter<T>(propertyName)(obj);

    public static void SetValueFast<T>(T obj, string propertyName, object? value) =>
        GetSetter<T>(propertyName)(obj, value);
}

// =============================================
// 5. DYNAMIC OBJECT AND EXPANDOOBJECT
// =============================================

public static class DynamicHelper
{
    public static dynamic CreateDynamicObject()
    {
        dynamic expando = new ExpandoObject();
        expando.Name = "John";
        expando.Age = 30;
        expando.Address = new ExpandoObject();
        expando.Address.City = "New York";
        return expando;
    }

    public static void ConvertToDictionary(dynamic expando, IDictionary<string, object?> target)
    {
        var dict = (IDictionary<string, object?>)expando;
        foreach (var kvp in dict)
            target[kvp.Key] = kvp.Value;
    }
}

// Dynamic dictionary with default values
public class DynamicDictionary : DynamicObject
{
    private readonly Dictionary<string, object?> _dictionary = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, object?> _defaultValueProvider;

    public DynamicDictionary(Func<string, object?>? defaultValueProvider = null)
    {
        _defaultValueProvider = defaultValueProvider ?? (key => null);
    }

    public override bool TryGetMember(GetMemberBinder binder, out object? result)
    {
        if (_dictionary.TryGetValue(binder.Name, out var value))
        {
            result = value;
            return true;
        }

        result = _defaultValueProvider(binder.Name);
        return true;
    }

    public override bool TrySetMember(SetMemberBinder binder, object? value)
    {
        _dictionary[binder.Name] = value;
        return true;
    }

    public override bool TryInvoke(InvokeBinder binder, object?[]? args, out object? result)
    {
        // Custom method invocation logic
        result = null;
        return true;
    }
}

// =============================================
// 6. ASSEMBLY SCANNING AND PLUGIN ARCHITECTURE
// =============================================

public interface IPlugin
{
    string Name { get; }
    string Version { get; }
    Task ExecuteAsync();
}

[AttributeUsage(AttributeTargets.Class)]
public class PluginAttribute : Attribute
{
    public string Name { get; }
    public string Description { get; set; } = string.Empty;

    public PluginAttribute(string name) => Name = name;
}

public static class PluginLoader
{
    public static IEnumerable<IPlugin> LoadPlugins(string directory)
    {
        var assemblies = Directory.GetFiles(directory, "*.dll")
            .Select(Assembly.LoadFrom);

        var pluginTypes = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var type in pluginTypes)
        {
            var plugin = (IPlugin?)Activator.CreateInstance(type);
            if (plugin != null)
                yield return plugin;
        }
    }

    public static Dictionary<string, Type> FindPluginTypes(params Assembly[] assemblies)
    {
        return assemblies
            .SelectMany(a => a.GetTypes())
            .Select(t => new
            {
                Type = t,
                Attr = t.GetCustomAttribute<PluginAttribute>()
            })
            .Where(x => x.Attr != null)
            .ToDictionary(x => x.Attr!.Name, x => x.Type);
    }
}

// =============================================
// 7. TYPE CONVERTER AND OBJECT MAPPER
// =============================================

public static class ObjectMapper
{
    public static TDestination Map<TSource, TDestination>(TSource source)
        where TDestination : new()
    {
        var dest = new TDestination();
        Map(source, dest);
        return dest;
    }

    public static void Map<TSource, TDestination>(TSource source, TDestination destination)
    {
        var sourceProps = typeof(TSource).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var destProps = typeof(TDestination).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (var destProp in destProps)
        {
            if (!destProp.CanWrite) continue;

            var sourceProp = sourceProps.FirstOrDefault(p =>
                p.Name == destProp.Name &&
                p.PropertyType == destProp.PropertyType &&
                p.CanRead);

            if (sourceProp != null)
            {
                destProp.SetValue(destination, sourceProp.GetValue(source));
            }
        }
    }

    // Generic map with property name mapping
    public static TDestination MapWithMapping<TSource, TDestination>(
        TSource source,
        Dictionary<string, string> propertyMapping)
        where TDestination : new()
    {
        var dest = new TDestination();
        var sourceProps = typeof(TSource).GetProperties();
        var destProps = typeof(TDestination).GetProperties();

        foreach (var mapping in propertyMapping)
        {
            var sourceProp = sourceProps.FirstOrDefault(p => p.Name == mapping.Key);
            var destProp = destProps.FirstOrDefault(p => p.Name == mapping.Value);

            if (sourceProp != null && destProp != null && destProp.CanWrite)
            {
                destProp.SetValue(dest, sourceProp.GetValue(source));
            }
        }

        return dest;
    }
}

// =============================================
// 8. MEMBER COMPARISON AND DEEP CLONE
// =============================================

public static class ObjectComparer
{
    public static bool ArePropertiesEqual<T>(T first, T second) where T : class
    {
        if (ReferenceEquals(first, second)) return true;
        if (first == null || second == null) return false;

        var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (var prop in props)
        {
            if (!prop.CanRead) continue;

            var firstValue = prop.GetValue(first);
            var secondValue = prop.GetValue(second);

            if (firstValue != secondValue)
            {
                if (firstValue == null || secondValue == null)
                    return false;

                if (!firstValue.Equals(secondValue))
                    return false;
            }
        }

        return true;
    }

    public static string GetChanges<T>(T original, T current) where T : class
    {
        var changes = new List<string>();
        var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        foreach (var prop in props)
        {
            if (!prop.CanRead) continue;

            var originalValue = prop.GetValue(original);
            var currentValue = prop.GetValue(current);

            if (!Equals(originalValue, currentValue))
            {
                changes.Add($"{prop.Name}: '{originalValue}' -> '{currentValue}'");
            }
        }

        return string.Join(", ", changes);
    }
}

// =============================================
// 9. REFLECTION PERFORMANCE COMPARISON
// =============================================

public class ReflectionPerformance
{
    private readonly TestClass _instance = new();

    public class TestClass
    {
        public int Value1 { get; set; } = 100;
        public string Value2 { get; set; } = "Test";
    }

    // Direct access - fastest
    public int DirectAccess() => _instance.Value1;

    // Compiled delegate - slightly slower than direct, much faster than reflection
    private static readonly Func<TestClass, int> _compiledGetter =
        ExpressionTreeHelper.CreateGetter<TestClass>(nameof(TestClass.Value1));

    public int CompiledAccess() => _compiledGetter(_instance);

    // Reflection - slowest
    private static readonly PropertyInfo _propertyInfo = typeof(TestClass).GetProperty(nameof(TestClass.Value1))!;

    public int ReflectionAccess() => (int)_propertyInfo.GetValue(_instance)!;

    // Performance characteristics (approximate, per million calls):
    // Direct: ~2ms
    // Compiled: ~10ms
    // Reflection: ~500ms
}

// =============================================
// 10. GENERIC INSTANTIATION
// =============================================

public static class GenericFactory
{
    private static readonly Dictionary<(Type, Type), Type> _genericCache = new();

    public static object? CreateGenericType(Type genericDefinition, params Type[] typeArguments)
    {
        var concreteType = genericDefinition.MakeGenericType(typeArguments);
        return Activator.CreateInstance(concreteType);
    }

    public static object? CreateGenericType(
        Type genericDefinition,
        Type interfaceConstraint,
        params Type[] typeArguments)
    {
        var key = (genericDefinition, interfaceConstraint);

        if (!_genericCache.TryGetValue(key, out var concreteType))
        {
            concreteType = genericDefinition.MakeGenericType(typeArguments);
            _genericCache[key] = concreteType;
        }

        return Activator.CreateInstance(concreteType);
    }
}

// =============================================
// 11. CONVENTITION-BASED REGISTRATION
// =============================================

public static class ConventionScanner
{
    public static IEnumerable<Type> FindClassesImplementing<TInterface>(Assembly assembly)
    {
        return assembly.GetTypes()
            .Where(t => typeof(TInterface).IsAssignableFrom(t)
                       && !t.IsInterface
                       && !t.IsAbstract);
    }

    public static IEnumerable<Type> FindClassesWithAttribute<TAttribute>(Assembly assembly)
        where TAttribute : Attribute
    {
        return assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<TAttribute>() != null);
    }

    public static IEnumerable<Type> FindClassesByNamingConvention(Assembly assembly, string suffix)
    {
        return assembly.GetTypes()
            .Where(t => t.Name.EndsWith(suffix, StringComparison.Ordinal)
                       && !t.IsInterface
                       && !t.IsAbstract);
    }
}

// Example repository convention
public interface IRepository { }

public class UserRepository : IRepository { }
public class ProductRepository : IRepository { }

// Automatic registration
public static class ServiceRegistrar
{
    public static void RegisterByConvention(IServiceCollection services, Assembly assembly)
    {
        var repositoryTypes = ConventionScanner
            .FindClassesByNamingConvention(assembly, "Repository")
            .Where(t => t.GetInterfaces().Any(i => i.Name == $"I{t.Name}"));

        foreach (var type in repositoryTypes)
        {
            var interfaceType = type.GetInterfaces()
                .First(i => i.Name == $"I{type.Name}");
            services.AddTransient(interfaceType, type);
        }
    }
}

// =============================================
// 12. METHOD INFO CACHE FOR PERFORMANCE
// =============================================

public static class MethodInvoker
{
    private static readonly ConcurrentDictionary<(Type, string), Func<object, object?[], object?>> _invokerCache = new();

    public static object? InvokeCached(object instance, string methodName, params object?[] args)
    {
        var key = (instance.GetType(), methodName);

        var invoker = _invokerCache.GetOrAdd(key, k =>
        {
            var methodInfo = k.Item1.GetMethod(k.Item2,
                BindingFlags.Public | BindingFlags.Instance,
                null,
                args.Select(a => a?.GetType() ?? typeof(object)).ToArray(),
                null);

            if (methodInfo == null)
                throw new MissingMethodException($"Method {methodName} not found");

            // Create compiled delegate
            return CreateInvoker(methodInfo);
        });

        return invoker(instance, args);
    }

    private static Func<object, object?[], object?> CreateInvoker(MethodInfo methodInfo)
    {
        var instanceParam = System.Linq.Expressions.Expression.Parameter(typeof(object), "instance");
        var argsParam = System.Linq.Expressions.Expression.Parameter(typeof(object[]), "args");

        var parameters = methodInfo.GetParameters();
        var convertedArgs = new System.Linq.Expressions.Expression[parameters.Length];

        for (int i = 0; i < parameters.Length; i++)
        {
            var index = System.Linq.Expressions.Expression.Constant(i);
            var argAccess = System.Linq.Expressions.Expression.ArrayAccess(argsParam, index);
            convertedArgs[i] = System.Linq.Expressions.Expression.Convert(argAccess, parameters[i].ParameterType);
        }

        var instanceCast = methodInfo.IsStatic
            ? null
            : System.Linq.Expressions.Expression.Convert(instanceParam, methodInfo.DeclaringType!);

        var call = methodInfo.IsStatic
            ? System.Linq.Expressions.Expression.Call(methodInfo, convertedArgs)
            : System.Linq.Expressions.Expression.Call(instanceCast!, methodInfo, convertedArgs);

        var resultConvert = System.Linq.Expressions.Expression.Convert(call, typeof(object));

        var lambda = System.Linq.Expressions.Expression.Lambda<Func<object, object?[], object?>>(
            resultConvert, instanceParam, argsParam);

        return lambda.Compile();
    }
}
