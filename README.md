# Mettle Shop Manager (C# / WPF)

Invoices, estimates, and client management for a fabrication shop: a native Windows app using C# and WPF, with a local SQLite database.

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
- Contract & billing on each project — change orders with the customer's approval, billing in stages, optional retainage, and what is left to bill
- Project scheduling — tasks with day-based duration and an optional "depends on" predecessor; dependent tasks automatically reschedule to start the day after their predecessor finishes, visualized as a Gantt-style bar chart
- Vendors — list, create, edit, delete
- Parts (purchased/raw stock) and House Parts (built in-house) — each with a reorder point/quantity, a bill of materials for House Parts (made of Parts and/or other House Parts), and a stock transaction log
- Purchase Orders — create/edit, with a "Create POs from reorder shortages" action that auto-drafts one PO per vendor for every part below its reorder point, and a "Mark received" action that posts the stock back in automatically
- Manufacturing Time Estimator — a component library (reusable fabrication operations with a Group, a Style, and minutes-per-unit) and an estimate builder: pick components with a quantity, reorder the line items by drag-and-drop, and see a read-only results breakdown grouped by Group/Style plus grand total hours and cost
- Expenses — receipt photo capture, billable-to-client flag, and a billing sync that lets an Invoice pull in a client's unbilled expenses as line items (billed receipts print as an appendix on the invoice PDF)
- AR Aging — open invoices bucketed by days overdue, with a "Draft reminder email" action per invoice
- 1099 subcontractor reporting — flag a Vendor as a 1099 subcontractor and see a by-year report of anyone paid $600+
- Employees, Time Clock (clock in/out; managers' changes to recorded time wait for approval by the financial team), Mileage tracking, and Payroll Runs (generate hours + mileage reimbursement from the Time Clock and Mileage logs, with a Finalize step)
- Shop hours (shown on invoices/estimates alongside the other company info)
- Login / multi-user accounts — Admin and Standard roles, with a first-run screen to create the initial Admin account; Admin-only areas (Users, Data & Backup) are hidden from Standard users
- Data storage settings — relocate the data folder (copies existing data over automatically) and manual Export/Import of the whole data folder as a zip
- Automatic daily backups (database + files, pruned after 30 days) plus a manual "Backup now" button; on shared data one chosen PC makes them, and an optional password encrypts them
- Dashboard — now the default screen on login: outstanding receivables, overdue invoice count, parts at/below reorder point, open work orders, open purchase orders, and tasks starting in the next 7 days
- Job Profit report — invoiced total vs. expenses by client, with profit and margin %
- Accountant Report — a date-range cash-basis P&L (payments received minus expenses by category, including payroll), exportable to PDF
- Global Search — searches Clients, Vendors, Invoices/Estimates, Work Orders, Projects, Parts, House Parts, Employees, and Expenses at once, with a one-click "Open" into the matching record's editor

Automatic app updates are intentionally not built (parked for now). Everything else from the original checklist is now covered.

The project is split into two parts on purpose:
- **`MettleShopManager.Data`** — a plain .NET 10 class library holding the data models, the EF Core `AppDbContext`, and the database migrations. No WPF-specific code lives here.
- **`MettleShopManager`** — the WPF desktop app, which references the Data library.

This split exists because `dotnet-ef`'s migration tooling can't run directly against a WPF project in every build environment; keeping the data layer in its own plain library sidesteps that.

## Installing (for users)

1. Download **MettleShopManager-Setup-vX.Y.Z.exe** from the latest release on the Releases page.
2. Run it. Windows may show a SmartScreen warning (the program isn't code-signed yet): click **More info**, then **Run anyway**.
3. It installs for the current Windows user (no admin rights needed), with Start menu and desktop shortcuts. Remove it from Windows Settings > Apps.
4. To update, run the newer Setup.exe (or use Settings > Check for updates in the program). Data is never touched by installing, updating or uninstalling.

**Several PCs in one company (shared data):** on the main PC, an admin moves the data to a network drive (Settings > Data & backups). On each other PC, install the program and click **"Use our company's shared data..."** on the first screen, then pick that network folder. Don't use OneDrive/Dropbox/Google Drive folders for shared data.

Building the installer: `makensis -DVERSION=X.Y.Z -DSRC=<publish folder> -DICON=MettleShopManager/app.ico -DOUT=MettleShopManager-Setup-vX.Y.Z.exe installer/MettleShopManager.nsi` (NSIS 3).

## Requirements
- .NET 10 SDK (or just the runtime, if running a self-contained published build)
- Windows 10/11 to run the WPF app (WPF is Windows-only)

## Running in development
```
cd MettleShopManager
dotnet run
```

## Publishing a release
```
cd MettleShopManager
dotnet publish -r win-x64 --self-contained true -p:DebugType=none -c Release -o publish
```
This produces `MettleShopManager.exe` and its files in `publish/`, which run on any Windows machine with no prerequisites (the .NET runtime is included). Then, from the repository's main folder:
```
python3 installer/make_release.py MettleShopManager/publish <the previous release's zip> MettleShopManager-vX.Y.Z-win-x64.zip
```
This makes the zip and `release-files.txt`. Commit `release-files.txt` with the version before making the release: "Check for updates" reads it at the release's tag to download and check only the files that changed. If it doesn't match the zip, the update still works but downloads everything.

Don't publish as a single file: one big file makes every update slow. The zip keeps the files' dates: the updater uses size and date to see what changed (and checks the contents when a date differs).

## Running the automated tests

Run these before every release (on Windows, macOS or Linux; no display needed):

```
dotnet test MettleShopManager.Tests
```

Every test works in its own throwaway data folder and never touches real data. Each test is tagged with the
debug-checklist row it covers (`[Trait("MSM", "MSM-0xx")]`). To see results by checklist row:

```
dotnet test MettleShopManager.Tests --logger "trx;LogFileName=results.trx"
python3 MettleShopManager.Tests/checklist-map.py
```

## Data storage
Data lives in a SQLite database file at `%APPDATA%\MettleShopManager\mettleshopmanager.db`, created and upgraded automatically on startup via EF Core migrations. Generated PDFs are saved under `%APPDATA%\MettleShopManager\pdf\`, and estimate attachments under `%APPDATA%\MettleShopManager\files\`.

## Adding a new EF Core migration
Schema changes happen in `MettleShopManager.Data`. From that folder:
```
dotnet ef migrations add <Name> -o Data/Migrations
```
(`dotnet-ef` is installed as a local tool there — see `.config/dotnet-tools.json`.) The WPF app applies pending migrations automatically on startup.

## Project layout
- `MettleShopManager.Data/Models/` — plain data classes (Client, Document, DocItem, Payment, Attachment, Company, WorkOrder, Project, ProjectTask, ProjectAttachment, Vendor, Part, HousePart, BomItem, InventoryTransaction, PurchaseOrder, PurchaseOrderItem)
- `MettleShopManager.Data/Data/` — the EF Core `AppDbContext` (SQLite) and migrations
- `MettleShopManager/Services/` — PDF generation (QuestPDF), file-attachment storage, recurring-invoice generation, project schedule cascading, inventory transactions, purchase-order drafting
- `MettleShopManager/ViewModels/` — MVVM view-models (hand-rolled, no external MVVM framework)
- `MettleShopManager/Views/` — XAML windows and user controls
