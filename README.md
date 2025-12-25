# Practice Every Day - C# Expert Learning Path

A structured 15-day learning path designed to take you from **Middle-Senior** to **Expert** level in C# and .NET development.

## Project Structure

```
Practice-EveryDay/
├── src/
│   ├── Day01_AsyncBestPractices/
│   ├── Day02_MemoryManagement/
│   ├── Day03_DesignPatterns/
│   ├── Day04_LINQPerformance/
│   ├── Day05_DependencyInjection/
│   ├── Day06_ParallelProgramming/
│   ├── Day07_CollectionsAndDataStructures/
│   ├── Day08_ReflectionAndMetadata/
│   ├── Day09_SOLIDPrinciples/
│   ├── Day10_ArchitecturalPatterns/
│   ├── Day11_ConcurrencyAdvanced/
│   ├── Day12_PerformanceOptimization/
│   ├── Day13_SecurityBestPractices/
│   ├── Day14_DistributedSystemsPatterns/
│   └── Day15_CSharpExpertFeatures/
├── tests/
│   └── PracticeEveryDay.Tests/
└── docs/
```

## Learning Path

### Week 1: Intermediate to Advanced

| Day | Topic | Focus |
|-----|-------|-------|
| **Day 1** | [Async/Await Best Practices](src/Day01_AsyncBestPractices/AsyncBestPractices.cs) | ConfigureAwait, cancellation tokens, Task vs ValueTask, async streams |
| **Day 2** | [Memory Management](src/Day02_MemoryManagement/MemoryManagement.cs) | Stack vs Heap, Span<T>, Memory<T>, ArrayPool, IDisposable, GC |
| **Day 3** | [Design Patterns](src/Day03_DesignPatterns/DesignPatterns.cs) | Singleton, Factory, Strategy, Observer, Command, Chain of Responsibility |
| **Day 4** | [LINQ Performance](src/Day04_LINQPerformance/LINQPerformance.cs) | Deferred execution, PLINQ, optimization techniques, Span parsing |
| **Day 5** | [Dependency Injection](src/Day05_DependencyInjection/DependencyInjection.cs) | Lifetimes, decorators, options pattern, circular dependencies |

### Week 2: Advanced Patterns

| Day | Topic | Focus |
|-----|-------|-------|
| **Day 6** | [Parallel Programming](src/Day06_ParallelProgramming/ParallelProgramming.cs) | TPL, Parallel.ForEach, thread-safe collections, async coordination |
| **Day 7** | [Collections & Data Structures](src/Day07_CollectionsAndDataStructures/CollectionsAndDataStructures.cs) | FrozenDictionary, PriorityQueue, immutable collections, LRU cache, Bloom filter |
| **Day 8** | [Reflection & Metadata](src/Day08_ReflectionAndMetadata/ReflectionAndMetadata.cs) | Expression trees, custom attributes, compiled delegates, plugin architecture |
| **Day 9** | [SOLID Principles](src/Day09_SOLIDPrinciples/SOLIDPrinciples.cs) | All 5 principles with practical examples and refactoring |
| **Day 10** | [Architectural Patterns](src/Day10_ArchitecturalPatterns/ArchitecturalPatterns.cs) | Clean Architecture, CQRS, Event Sourcing, DDD basics |

### Week 3: Expert Level

| Day | Topic | Focus |
|-----|-------|-------|
| **Day 11** | [Advanced Concurrency](src/Day11_ConcurrencyAdvanced/ConcurrencyAdvanced.cs) | Lock-free patterns, volatile, Interlocked, Channel<T>, reactive extensions |
| **Day 12** | [Performance Optimization](src/Day12_PerformanceOptimization/PerformanceOptimization.cs) | Benchmarking, SIMD, pooling, caching, JIT compilation |
| **Day 13** | [Security Best Practices](src/Day13_SecurityBestPractices/SecurityBestPractices.cs) | Password hashing, encryption, JWT, rate limiting, secure headers |
| **Day 14** | [Distributed Systems](src/Day14_DistributedSystemsPatterns/DistributedSystemsPatterns.cs) | Retry, circuit breaker, bulkhead, idempotency, distributed locking |
| **Day 15** | [C# Expert Features](src/Day15_CSharpExpertFeatures/CSharpExpertFeatures.cs) | Pattern matching, records, generic math, unsafe code, C# 12 features |

## How to Use

### Daily Practice Routine

1. **Read** the code sample for the day
2. **Understand** the concepts and patterns
3. **Modify** the code to experiment
4. **Build** something using the learned concept
5. **Review** previous days' code

### Build and Run

```bash
# Build the solution
dotnet build

# Run tests
dotnet test

# Run specific project
dotnet run --project src/Day01_AsyncBestPractices/Day01_AsyncBestPractices.csproj
```

## Key Learning Outcomes

By the end of this course, you will:

- Master async/await patterns and avoid common pitfalls
- Write high-performance, memory-efficient code
- Apply SOLID principles and design patterns correctly
- Implement complex architectural patterns (CQRS, Event Sourcing, Clean Architecture)
- Build thread-safe, concurrent applications
- Optimize code using SIMD, pooling, and caching strategies
- Implement security best practices (encryption, JWT, rate limiting)
- Design distributed systems with proper retry, circuit breaker, and idempotency patterns
- Leverage modern C# features (pattern matching, records, generic math)

## For Team Leads

As a team lead, this project can help you:

1. **Code Review Training** - Use samples as reference for best practices
2. **Pair Programming** - Go through each day with team members
3. **Architecture Discussions** - Use Day 10 as starting point for team discussions
4. **Performance Reviews** - Use Day 12 to identify optimization opportunities
5. **Security Audits** - Apply Day 13 patterns to existing codebases

## Progress Tracking

- [ ] Day 1: Async Best Practices
- [ ] Day 2: Memory Management
- [ ] Day 3: Design Patterns
- [ ] Day 4: LINQ Performance
- [ ] Day 5: Dependency Injection
- [ ] Day 6: Parallel Programming
- [ ] Day 7: Collections & Data Structures
- [ ] Day 8: Reflection & Metadata
- [ ] Day 9: SOLID Principles
- [ ] Day 10: Architectural Patterns
- [ ] Day 11: Advanced Concurrency
- [ ] Day 12: Performance Optimization
- [ ] Day 13: Security Best Practices
- [ ] Day 14: Distributed Systems
- [ ] Day 15: C# Expert Features

## Additional Resources

- [.NET Documentation](https://docs.microsoft.com/en-us/dotnet/)
- [C# Language Reference](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/)
- [ASP.NET Core Best Practices](https://docs.microsoft.com/en-us/aspnet/core/performance/performance-best-practices)
- [Architecture Patterns](https://martinfowler.com/articles/)

## License

MIT License - Feel free to use this for personal learning or team training.

---

> "The only way to learn a new programming language is by writing programs in it." - Dennis Ritchie
