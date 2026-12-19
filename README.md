# Handy Paper Forces (C# / WPF)

Invoices, estimates, and client management for Handy Force LLC — rewritten from the earlier Electron/React version into a native Windows app using C# and WPF, with a local SQLite database.

This is a **core-subset rewrite in progress**: Clients, Invoices, and Estimates work end-to-end. Everything else from the Electron version (work orders, projects, inventory, payroll, Gantt scheduling, the Manufacturing Time Estimator, financial tracking, etc.) will be added in the same round-by-round way as before.

## Requirements
- .NET 8 SDK (or just the runtime, if running a self-contained published build)
- Windows 10/11 (WPF is Windows-only)

## Running in development
```
dotnet run
```

## Publishing a standalone .exe
```
dotnet publish -r win-x64 --self-contained true -p:PublishSingleFile=true -c Release -o publish
```
This produces a single `HandyPaperForces.exe` in `publish/` that runs on any Windows machine with no prerequisites (the .NET runtime is bundled in).

## Data storage
Data lives in a SQLite database file at `%APPDATA%\HandyPaperForces\handypaperforces.db`, created automatically on first run.

## Project layout
- `Models/` — plain data classes (Client, Document, DocItem)
- `Data/` — the EF Core `AppDbContext` (SQLite)
- `ViewModels/` — MVVM view-models (hand-rolled, no external MVVM framework)
- `Views/` — XAML windows and user controls
