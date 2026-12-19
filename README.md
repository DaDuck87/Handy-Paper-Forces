# Handy Paper Forces (C# / WPF)

Invoices, estimates, and client management for Handy Force LLC — rewritten from the earlier Electron/React version into a native Windows app using C# and WPF, with a local SQLite database.

This is a **core-subset rewrite in progress**. Done so far:
- Clients, Invoices, and Estimates — list, create, edit, delete
- Print / PDF export (letterhead, line items, totals) via QuestPDF, opened in the system's default PDF viewer
- Payments received / partial payments / balance due on invoices
- Recurring invoices (weekly/monthly/quarterly/yearly), with a "Generate due recurring invoices" action
- Signature capture (mouse/pen) stored on a document and included on the printed PDF
- File attachments on Estimates (PDF/DWG uploads, stored under the app's data folder)
- Company settings: logo, address, payment instructions, and an optional "Pay now" link + QR code shown on invoices

Everything else from the Electron version (work orders, projects, inventory, payroll, Gantt scheduling, the Manufacturing Time Estimator, financial tracking, etc.) will be added in the same round-by-round way as before.

The project is split into two parts on purpose:
- **`HandyPaperForces.Data`** — a plain, Windows-independent .NET 8 class library holding the data models, the EF Core `AppDbContext`, and the database migrations. No WPF or Windows-only code lives here.
- **`HandyPaperForces`** — the WPF desktop app (Windows-only), which references the Data library.

This split exists so the data/business layer can eventually be reused by a mobile front end (most likely .NET MAUI, for Windows/Android/iOS from one codebase) without rebuilding the database layer from scratch — the WPF UI itself is Windows-only and would need its own mobile UI built separately.

## Requirements
- .NET 8 SDK (or just the runtime, if running a self-contained published build)
- Windows 10/11 to run the WPF app (WPF is Windows-only)

## Running in development
```
cd HandyPaperForces
dotnet run
```

## Publishing a standalone .exe
```
cd HandyPaperForces
dotnet publish -r win-x64 --self-contained true -p:PublishSingleFile=true -c Release -o publish
```
This produces a single `HandyPaperForces.exe` in `publish/` (plus a handful of native WPF/SQLite DLLs and a `LatoFont/` folder that QuestPDF needs alongside it) that runs on any Windows machine with no prerequisites (the .NET runtime is bundled in).

## Data storage
Data lives in a SQLite database file at `%APPDATA%\HandyPaperForces\handypaperforces.db`, created and upgraded automatically on startup via EF Core migrations. Generated PDFs are saved under `%APPDATA%\HandyPaperForces\pdf\`, and estimate attachments under `%APPDATA%\HandyPaperForces\files\`.

## Adding a new EF Core migration
Schema changes happen in `HandyPaperForces.Data`. From that folder:
```
dotnet ef migrations add <Name> -o Data/Migrations
```
(`dotnet-ef` is installed as a local tool there — see `.config/dotnet-tools.json`.) The WPF app applies pending migrations automatically on startup.

## Project layout
- `HandyPaperForces.Data/Models/` — plain data classes (Client, Document, DocItem, Payment, Attachment, Company)
- `HandyPaperForces.Data/Data/` — the EF Core `AppDbContext` (SQLite) and migrations
- `HandyPaperForces/Services/` — PDF generation (QuestPDF), file-attachment storage, recurring-invoice generation
- `HandyPaperForces/ViewModels/` — MVVM view-models (hand-rolled, no external MVVM framework)
- `HandyPaperForces/Views/` — XAML windows and user controls
