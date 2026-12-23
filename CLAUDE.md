# Njord

Pre-trade trading desk desktop application in C# (.NET 10, Avalonia, Windows + Linux): market data, research, pricing, strategy scripting, backtest, optimisation, live trading.

## Reference documents (French)

- `docs/01-cadrage-business.md` — requirements, with IDs (`DATA-04`, `NF-01`…) and milestones (J1 = research & backtest MVP).
- `docs/02-architecture.md` — processes, layers, modules, ADRs. `docs/diagrams/` — Graphviz DOT diagrams.
- `docs/03-bonnes-pratiques.md` — coding rules. **Read it before writing code.**
- `docs/04-protocole-bus.md` — binary format of the bus messages (serializer, generator rules, type identifiers).
- `docs/05-format-market-data.md` — Parquet schema of the market data files (columns, metadata, evolution rules, library).
- `docs/06-backtest.md` — how to run a backtest: JSON of the request, results, settings.
- `docs/07-strategies.md` — how to write a strategy: events, orders, parameters, rules, library. Examples in `examples/strategies/`.

## Rules that matter most

- Code, comments, commit messages and logs in **English**; design documents stay in French.
- **One file, one type, one responsibility.** No nested types. Partial classes may span `Type.Part.cs` files. Applies to tests too.
- **Business regions** for readability: group members with `#region` named after a business capability (`Order validation`, `Position tracking`). No technical regions (`Fields`, `Private methods`…), no nesting, none in small types (records, structs, enums, ports, classes under ~100 lines or with a single capability). More than ~5 regions means the class should be split.
- **Layers**: business modules never reference technical, presentation or host projects (see architecture §6.3). Only hosts know concrete implementations.
- **Hot path** (`Njord.Live` pipeline): no allocation, no `async`, no lock, no exception, no synchronous I/O, no `ILogger` call.
- Prices and quantities: fixed-point `long`. Time: injected `IClock`, nanosecond UTC `Timestamp`; never `DateTime.Now` in business code.
- Errors: exceptions for bugs, explicit result types for expected business failures.
- Async for I/O and UI only; propagate `CancellationToken`; never `.Result` / `.Wait()`.
- Interfaces at boundaries (ports, I/O, clock, extensions) or for test substitution; constructor injection only; no service locator.
- **Composition**: each project registers its services, and binds its own configuration section, in its
  `<Project>ServiceCollectionExtensions` class; hosts only call them from their `*Composition` class; plugins register
  through `IPluginRegistration`. Only those classes touch the container (`IServiceProvider` is never injected). Several
  services of one port implement `IKeyedService<TKey>` and are reached through an injected
  `IServiceFactory<TKey, TService>`, never an `IEnumerable<T>`. Constructors have no side effect (disk, network,
  thread). The container is validated on build.
- **Human readability first**: between equivalent forms, write the most explicit one, even if longer; no clever syntax
  (nested patterns, `{ }` for non-null) where a plain form says the same. A readability cost on the hot path needs a
  benchmark and a comment.
- **Expression-bodied members**: `=>` always starts a new indented line, never on the declaration line (methods, properties, accessors, constructors, operators, local functions; lambdas and switch arms excluded).
- Immutable by default (`record`, `readonly record struct`); classes `sealed` by default; `internal` by default.
- Every feature needs **technical tests** (unit) **and business tests** (cross-cutting, Given/When/Then, in `tests/Njord.Business.Tests`). xUnit, hand-written fakes, deterministic.
- New NuGet package: only if listed in architecture §14; versions in `Directory.Packages.props`.

## Commands

```shell
dotnet build Njord.slnx
dotnet test --solution Njord.slnx
dotnet format Njord.slnx --verify-no-changes
```

- `dotnet format` analyses the Debug configuration with the generated code: build in Debug first (as CI does for
  `src/Build/Njord.Serialization.Generators`), otherwise usings needed only by generated types are reported as unnecessary.
- SDK pinned in `global.json` (11.0.101, targeting `net10.0`); tests run on Microsoft Testing Platform (xUnit v3).
- Package versions live in `Directory.Packages.props`; restore uses lock files (`packages.lock.json`, committed).
- `tests/Njord.Architecture.Tests` enforces layers (project references, folder = layer) and source rules (one type
  per file, no nested type, business regions, no system clock in business code, no blocking wait, no container outside
  the composition classes) and the packages allowed per layer.
  A new project folder must be mapped in `LayerClassifier`.

## Workflow

- Trunk-based: short branch per task (`feature/`, `fix/`…), pull request into `main`, Conventional Commits.
- Before proposing a PR: build, all tests and `dotnet format --verify-no-changes` must pass locally.
- `main` is protected: a PR merges only when the required `CI passed` check is green (build, tests and format on Windows and Linux). Never push directly to `main`.
- Merged branches are deleted: GitHub deletes the remote branch on merge; locally, run `git switch main`, `git pull` (`fetch.prune` is on) and `git branch -d <branch>`. Start each task from an up-to-date `main`.
- Generated code is reviewed by a human before merge, especially hot path, pricing, risk and order execution.
