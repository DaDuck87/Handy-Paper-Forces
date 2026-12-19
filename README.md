# Handy Paper Forces (C# / WPF)

Invoices, estimates, and client management for Handy Force LLC — rewritten from the earlier Electron/React version into a native Windows app using C# and WPF, with a local SQLite database.

This is a **core-subset rewrite in progress**, built for Windows. Done so far:
- Clients, Invoices, and Estimates — list, create, edit, delete
- Print / PDF export (letterhead, line items, totals) via QuestPDF, opened in the system's default PDF viewer
- Payments received / partial payments / balance due on invoices
- Recurring invoices (weekly/monthly/quarterly/yearly), with a "Generate due recurring invoices" action
- Signature capture (mouse/pen) stored on a document and included on the printed PDF
- File attachments on Estimates (PDF/DWG uploads, stored under the app's data folder)
- Company settings: logo, address, payment instructions, and an optional "Pay now" link + QR code shown on invoices
- Work Orders — list, create, edit, delete, optionally linked to a Client and/or Project
- Projects — list, create, edit, delete, with file attachments, a task schedule, and the Work Orders tied to that project shown right in the project editor
- Project scheduling — tasks with day-based duration and an optional "depends on" predecessor; dependent tasks automatically reschedule to start the day after their predecessor finishes, visualized as a Gantt-style bar chart
- Vendors — list, create, edit, delete
- Parts (purchased/raw stock) and House Parts (built in-house) — each with a reorder point/quantity, a bill of materials for House Parts (made of Parts and/or other House Parts), and a stock transaction log
- Purchase Orders — create/edit, with a "Create POs from reorder shortages" action that auto-drafts one PO per vendor for every part below its reorder point, and a "Mark received" action that posts the stock back in automatically
- Manufacturing Time Estimator — a component library (reusable fabrication operations with a Group, a Style, and minutes-per-unit) and an estimate builder: pick components with a quantity, reorder the line items by drag-and-drop, and see a read-only results breakdown grouped by Group/Style plus grand total hours and cost
- Expenses — receipt photo capture, billable-to-client flag, and a billing sync that lets an Invoice pull in a client's unbilled expenses as line items (billed receipts print as an appendix on the invoice PDF)
- AR Aging — open invoices bucketed by days overdue, with a "Draft reminder email" action per invoice
- 1099 subcontractor reporting — flag a Vendor as a 1099 subcontractor and see a by-year report of anyone paid $600+
- Employees, Time Clock (clock in/out with a correction log), Mileage tracking, and Payroll Runs (generate hours + mileage reimbursement from the Time Clock and Mileage logs, with a Finalize step)

Everything else from the Electron version (full employee/user login, data backups, etc.) will be added in the same round-by-round way as before.

The project is split into two parts on purpose:
- **`HandyPaperForces.Data`** — a plain .NET 8 class library holding the data models, the EF Core `AppDbContext`, and the database migrations. No WPF-specific code lives here.
- **`HandyPaperForces`** — the WPF desktop app, which references the Data library.

This split exists because `dotnet-ef`'s migration tooling can't run directly against a WPF project in every build environment; keeping the data layer in its own plain library sidesteps that.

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
- `HandyPaperForces.Data/Models/` — plain data classes (Client, Document, DocItem, Payment, Attachment, Company, WorkOrder, Project, ProjectTask, ProjectAttachment, Vendor, Part, HousePart, BomItem, InventoryTransaction, PurchaseOrder, PurchaseOrderItem)
- `HandyPaperForces.Data/Data/` — the EF Core `AppDbContext` (SQLite) and migrations
- `HandyPaperForces/Services/` — PDF generation (QuestPDF), file-attachment storage, recurring-invoice generation, project schedule cascading, inventory transactions, purchase-order drafting
- `HandyPaperForces/ViewModels/` — MVVM view-models (hand-rolled, no external MVVM framework)
- `HandyPaperForces/Views/` — XAML windows and user controls
