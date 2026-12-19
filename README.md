# Njord

Pre-trade trading desk desktop application for systematic traders, quants and risk managers: market data ingestion,
research and analysis, pricing, strategy scripting, backtesting, optimisation and live trading.

Built with C# on .NET 10, Avalonia for the user interface, running on Windows and Linux.

## Documentation

Design documents are in [`docs/`](docs/) (in French):

- [Business scope](docs/01-cadrage-business.md) — requirements and milestones.
- [Software architecture](docs/02-architecture.md) — processes, layers, modules and decisions.
- [Coding guidelines](docs/03-bonnes-pratiques.md) — rules that apply to all code.

## Build and test

Requires the .NET SDK pinned in [`global.json`](global.json) and the .NET 10 runtime.

```shell
dotnet build Njord.slnx
dotnet test --solution Njord.slnx
dotnet format Njord.slnx --verify-no-changes
```
