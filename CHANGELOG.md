# Changelog

All notable changes to Mettle Shop Manager. Newest first. This program is still in **beta**.

---

## v0.44.0-beta — 2026-12-29

- **Change orders.** Price extra or dropped work on a project from your cost and markup, or type the price. Each project numbers its own: CO-1, CO-2 and so on. They are on the project's new Contract & billing tab and on a Change Orders page under Sales & Clients.
- **The customer's approval is recorded on the change order:** who, when, how, and their PO number. They can also sign on the screen. The printout has the old and new contract totals and lines to sign; your costs aren't printed.
- **An approved change order is added to the contract** and to the project's cost forecast. It is locked from then on. The approval can be undone until it has been invoiced.
- **Bill a job in stages.** Split the contract into stages such as deposit, fabrication and installation. For each bill, type how far along a stage is or an amount, and the invoice is made for you. Approved change orders get their own line.
- **See what's left.** The Contract & billing tab shows the contract, what is billed and what is left, in total and per stage. Invoices already on a project count toward what's billed.
- **Retainage is optional.** Set a percentage to hold back from each bill, then add it to a later bill.
- **Stage invoices print a contract summary** with each stage's value, what was billed before, this bill and what's left.
- **The finance team picks the pay week.** "Pay week starts on" on the Payroll Runs page sets the day the week starts for counting overtime over 40 hours. It stays Sunday until someone changes it. Admins and roles with the Payroll Runs page can change it.
- **Saved payroll runs don't change** when the pay week does. A draft uses the new week when you generate it again.
- **Roles with the Estimates page get the Change Orders page.** Change it under Team > Roles.
- **No more "Leave without saving?"** on a project right after making an invoice or estimate from it, which had already saved it.
- **The first start upgrades the database,** after making a backup. Older versions can't open it afterwards.

## v0.43.0-beta — 2026-12-29

- **Everything is named Mettle Shop Manager now:** the program file, its folders, the database, exports and the code. The program and the folders used an older name until now.
- **Your data comes along.** On the first start the data folder and database are renamed where they are, after a backup is made. If Windows won't allow it at that moment, the program keeps using them as they are and tries again at the next start.
- **Shortcuts are updated** on the desktop, in the Start menu and on the taskbar. Right after the update the program opens twice, the second time under its new name.
- **Older backups can still be restored.**
- **No company name is filled in for you.** New invoices, reminders and the dashboard use the name in Settings, or none if it is empty.
- **Updates no longer go through every file.** Only the few that changed are touched. Before, all 268 were set up one by one before the update could be installed, even though only 4 were new.
- **Shorter restart.** The new files are put in place and checked while the program is still open, so after it closes it only has to open again. If anything goes wrong, the previous files are put back.
- **Overtime is counted per week in payroll.** It's now anything over 40 hours in a workweek, Sunday through Saturday. Before, it was anything over 40 hours in the whole pay period, so two-week runs showed too much overtime. If a week started in the last pay period, its earlier hours count toward the 40.
- **Saved payroll runs don't change.** A draft gets the new count when you generate it again.

## v0.42.1-beta — 2026-12-28

- **Updates download only what changed,** usually about 5 MB instead of 79 MB. Every downloaded file is still checked before it is used. If that isn't possible, the whole update is downloaded as before.
- **Shorter restart during updates.** The files are swapped in one go instead of one at a time. In the update to 0.42.0 that step took over 2 minutes with the program closed.
- **The update log also times the restart,** and Export diagnostics now includes how long the last start took.
- **Export diagnostics opens in Downloads,** no longer in the backup folder.

## v0.42.0-beta — 2026-12-28

- **Changes to recorded time wait for the financial team.** When a manager or Admin adds, edits or deletes someone's time, the recorded hours stay as they were, in payroll and job costs too, until the change is approved. This covers the Time Clock, work orders and projects. Clocking in and out, and changing only a note, need no approval.
- **New Time Approvals page** (Financial). It shows each change's before and after, who made it and why, with Approve and Reject. It warns when the times look wrong or that payroll is already finalized. Everything decided stays listed with who and when.
- **Who approves:** Admins, and roles with the Time Approvals page. Roles that have Payroll Runs get it automatically; change it under Team > Roles.
- **Nobody approves their own change,** unless no other active user could approve it.
- **The Time Clock shows changes that are waiting,** and the reason when one is rejected. A manager can cancel a waiting change.
- **Someone who forgot to clock out can clock in again** once a manager has sent the fix, without waiting for the approval.
- **Payroll says when time changes are still waiting** in the pay period, when hours are generated and when the run is finalized.
- **"Last 7 days" on the Time Clock shows hours,** not dollar amounts.
- **The first start upgrades the database,** after making a backup. Older versions can't open it afterwards.

## v0.41.6-beta — 2026-12-28

- **Updates are much faster.** The program is now separate files instead of one 180 MB file, and an update writes only the ones that changed (about 10 MB for most updates). Before, every update rewrote everything, twice.
- **The update window no longer looks frozen.** Unpacking shows how many MB are done, slow steps show how long they've been running, and the bar keeps moving. The work no longer holds up the window itself.
- **The update log has the time of every step,** so a slow one can be found (Help > Export diagnostics).
- **The Manager box is separate from the Admin role.** It shows only what was set and can be ticked or unticked for anyone, Admins included. Admins still see and edit everyone's time without it.

## v0.41.5-beta — 2026-12-28

- **The Manager box can be ticked right in the Users list** (Team > Users). One click saves it. Ticking it in the Edit window still works.
- **An Admin's Manager box shows as ticked** instead of empty and greyed out, and the Edit window says why: Admins already see and edit everyone's time.

## v0.41.4-beta — 2026-12-28

- **Updates install while the program stays open.** A window shows what's new, what the update is doing and a status bar. At 100% the program restarts.
- **The restart is short.** Downloading, checking, unpacking, copying and the first test start of the new version all happen before the program closes.
- **You can cancel an update** any time before 100%. If something goes wrong before then, the window says why and nothing is changed.
- **The new version is test-started before it's installed,** so one that can't run on this PC is never put in.
- **After the restart a small window shows the update is finishing** if opening takes longer, for example while the database is backed up and upgraded.

## v0.41.3-beta — 2026-12-28

- **New Manager box on each user** (Team > Users, when adding or editing someone). It is on top of the person's role.
- **Only managers and Admin can see, add, edit or delete other people's time.** Everyone else sees their own hours and clocks only themselves in and out, which needs the user to be linked to an employee. The list of who's clocked in follows the Manager box too, instead of a tick on the role. This covers the Time Clock, time on work orders and projects, the employee page and the Labor Hours by Job report.
- **Payroll totals** show only for roles with the Payroll Runs page: on the financial Overview, Profit & Loss, Tax Planning and the Accountant Report. Other roles see net cash before payroll.
- **Invoices open only for roles with the Invoices or Recurring invoices page.** Documents (all folders) no longer shows them to other roles.
- **The Payroll Register report** shows only for roles with the Payroll Runs page, and the Subcontractors (1099) report only with the 1099 Report page.
- **Labor rates and labor cost** on the Time Clock, on work orders and in the Labor Hours by Job report show only for roles with the financial Overview or Job Profit page.
- **New invoices need the Invoices page, and new estimates the Estimates page.**
- **The "Documents folder" button** on projects and clients shows only for roles with both Documents (all folders) and Invoices, because those folders hold invoices.
- **The first start upgrades the database** to store the Manager box, after making a backup. Older versions can't open it afterwards.
- **Settings says what a role really gets there:** theme and auto-lock. Company settings are for Admins.

## v0.41.2-beta — 2026-12-28

- **Updating shows what it's doing.** Settings names each step, and a small window stays up while the program is closed, until it opens again.
- **The program is closed for less time during an update.** The safety copy of the current version is made before it closes.
- **After an update the program opens in front** of other windows instead of behind them.
- **An update no longer waits forever** if the program doesn't close. Unsaved changes are asked about before the update starts, and if the new version doesn't open the first time, it is tried once more before the update is undone.
- **Each update keeps a log**, which is included in Help > Export diagnostics.

## v0.41.1-beta — 2026-12-28

- **A project's contract value and estimate sheet** show only for roles that have estimates, invoices or the financial pages. What was billed, owed and spent shows only with the financial Overview or Job Profit page.
- **Invoices and estimates can be created** from a project, work order or estimate only by roles that can open them.
- **"You have changes that haven't been saved" no longer appears** after only switching tabs or selecting a row.

## v0.41.0-beta — 2026-12-28

Security release. **On shared data, update every PC:** the first PC to open this version upgrades the database, and older versions then ask to be updated. Everyone signs in once after updating.

### Signing in
- **"Keep me logged in" is safer.** It now uses a random code that works only on that PC and Windows account, and it ends after 30 days. The box is no longer ticked by default.
- **Signing out, auto-lock, a new password, a new role or deactivating a user cancels it.** After auto-lock, closing and reopening the program asks for the password too.

### Backups
- **When PCs share data, one PC makes the daily backup** instead of every PC keeping its own copy. The first PC an Admin signs in on takes the job; change it with "Use this PC for daily backups" (Settings > Data & backups). Admins are told if those backups stop for three days.
- **Copies already on the other PCs are removed once they are 30 days old**, as long as the backup PC is making backups.
- **Backups can be protected with a password** ("Set backup password..."). Protected backups are encrypted and end in .msmbackup. The password can't be reset, so write it down.
- **Restoring keeps the current backup PC and backup password**, and never brings back old saved sign-ins.

### Roles
- **Search only finds records the person's role can open.** Links from other pages, lists and windows follow the role too.
- **A project's Financials tab and labor costs** show only for roles with the financial Overview or Job Profit page.
- **Client balances, receivables, statements and invoices** show only for roles with those pages. Subcontractor tax IDs show only with the 1099 Report page.
- **The Standard role no longer starts with Employees, Payroll Runs or the 1099 Report.** If you have changed the Standard role yourself, it stays as you set it.

## v0.40.0-beta — 2026-12-27

### View as another role
- **Admins can see the program the way another role sees it** (for example Bookkeeper, Production or Sales) with the new "View as" picker in the top bar. The sidebar, pages, dashboard and buttons follow that role, and an orange strip shows which role you're viewing as, with a "Back to my view" button. Signing out also ends it.

### Printing and PDFs no longer freeze the program
- **PDFs, folders, emails and links now open in the background.** If the PDF viewer (or the printer it talks to) is stuck, the program stays usable.
- **Gantt PDFs and estimate/invoice PDFs are made in the background** with a wait cursor, instead of locking the window.

### Installer
- **Setup puts the program's icon file next to the program and uses it for the Start menu and desktop shortcuts**, so Windows can't keep showing an old icon after an update.

## v0.39.0-beta — 2026-12-24

### New name: Mettle Shop Manager
- **The program is now Mettle Shop Manager.** It has a new logo and program icon (the "M" shop drawing with dimension lines). The top bar, sign-in screen (with the full logo, in light and dark versions), window titles, messages, taskbar, Start menu and desktop shortcuts all use the new name and look.
- **Setup is now MettleShopManager-Setup-vX.Y.Z.exe.** Running it over an existing install updates it in place and replaces the old shortcuts with new ones. Data, data folders and backups are unchanged, so everything carries over.

### Backups kept away from the live files
- **Backups now go to Documents\Mettle Shop Manager Backups on each PC**, a separate place from the data folder, instead of a folder inside it. Backups from earlier versions are moved there on the first start (moved, not deleted), and they stay restorable.
- **A backup folder inside the data folder can't be picked** (Settings > Data & backups > Change backup folder).

### Dashboard banner
- **Admins can edit the dashboard banner** with the new "Edit banner..." button: the small label, both headline lines and the subtitle, or hide it. A blank field uses the built-in wording, and the change applies to everyone.

## v0.38.0-beta — 2026-12-24

### New logo
- **New logo:** a page of writing with an orange pen, on the blue square. It's in the top bar and on the sign-in screen, and it's the program's icon on the taskbar, Start menu, desktop shortcut and window title bars. Setup and the uninstaller use it too.

### Manufacturing page
- **"Recently added" list under the Manufacturing tiles:** the last 10 components, assemblies and system types added, with the date, type, name and who added it. Time estimates are left out. Double-click a component or assembly to open it.

### Organized project folders
- **Every project has its own folder, with a folder for each kind of document:** files\Clients\<client>\<project number and name>\ holds Drawings, Field Reports, Site Visit Reports, Hardware Lists, RFQs, RFIs, Estimates, Invoices, Work Orders, Purchase Orders, Photos and Other. "Open folder" on a project creates these folders and opens it.
- **Adding a file to a project asks what it is**, starting on Drawings, and files it in that folder under its own name. The attachment list shows each file's type. Adding several files at once works.
- **PDFs the program makes go in the right folder:** estimates, invoices, RFQs, RFIs, work orders and purchase orders for a project go in that project's folder. Ones without a project go in the client's (or vendor's) folder, sorted by kind, and client statements go in a Statements folder.
- **Files attached to an estimate or invoice** go in that project's (or client's) Estimates or Invoices folder.
- Files and PDFs from earlier versions stay where they are and still open.

## v0.37.0-beta — 2026-12-24

### Installer
- **New Setup.exe** (MettleShopManager-Setup-vX.Y.Z.exe on each release). It installs for the current Windows user with no admin rights, adds Start menu and desktop shortcuts, and lists the program under Windows Settings > Apps so it can be uninstalled. Running a newer Setup.exe updates the program, and Setup asks you to close the program first if it's open. Installing, updating and uninstalling never touch the data.
- **Updates are manual only.** The program no longer checks for updates when it starts. Use Settings > Check for updates, or run a new Setup.exe.

### Shared company data (several PCs)
- **New PCs can join a company's shared data.** A new "Use our company's shared data..." link on the first screen picks the network folder that holds the company's data, then the program restarts and you sign in with the account your admin made. It warns if the folder is a cloud-sync folder (OneDrive, Dropbox...), because sync can damage a database several PCs use at once.
- **A shared folder that can't be reached stops the program instead of quietly opening this PC's own (different) data.** You choose to try again, use this PC's data for now, or close.
- **Someone else in the same record:** when you click Save in an edit window and someone else has that same record open, a message says who and where (and since when), and asks you to check with them first. The buttons are "Confirm save" and "Cancel". Whoever saves last replaces the other person's changes.

## v0.36.0-beta — 2026-12-24

### Team page
- **"Your direct supervisor"** card: the signed-in person's supervisor, with position, phone and email. Set each person's supervisor with the new "Direct supervisor" picker in the employee window.
- **"Clocked in now"** list: who's clocked in, since when, hours so far and the job. Only Admin sees it by default. Turn it on for other roles under Team > Roles ("Who's clocked in").
- **"Company contacts"** list: every active employee's position, phone and email. It shows no pay or personal details.

### Calendar matches the Gantt
- **A project shows on a calendar day only when the Gantt draws work for it that day.** Gaps between split parts or between trips are left blank, and kept dates on non-work days (such as weekend travel) now show. The day's tooltip lists only the tasks worked that day.
- The calendar and the all-projects Gantt now work out each task's days the same way, so they can't drift apart.

### Mouse side buttons
- **The mouse back and forward buttons now move between pages**, like a web browser. Alt+Right goes forward, and Alt+Left still goes back.

## v0.35.0-beta — 2026-12-24

### Layout
- **Time Clock moved to the top bar**, just left of Sign out, for roles that can open it.
- **Settings moved to the bottom of the left sidebar**, where Time Clock was.

### Section pages show what's open
- **Sales & Clients lists open estimates** (every estimate not yet converted) under its tiles. Double-click one to open it.
- **Purchasing & Inventory lists low inventory** under its tiles: parts short for jobs or at/below their reorder point, counting what's reserved and on order, with a suggested order quantity.
- **Financial shows the overview right on the section page**, under its tiles, instead of on a page of its own.

### Dashboard cards
- **Admins can choose which cards show on the dashboard** with the new "Choose cards..." button next to Refresh. The choice applies to everyone, and roles still hide cards for pages they can't open.

## v0.34.0-beta — 2026-12-23

### Hardware from inventory
- **Assemblies have a new Hardware section.** Pick bought parts from Purchasing & Inventory > Parts, with how many go into one assembly. Duplicating an assembly copies its hardware and inner assemblies too.
- **Projects list the hardware they need.** Adding an assembly or system to a project brings its hardware along, multiplied down the chain like parts, and shows it under "Hardware needed". Removing the assembly or system takes its hardware off again.
- **Hardware is reserved from stock.** Saving a project reserves its hardware, one reservation per part, and replaces the reservations from the last save. Reservations you release or make by hand aren't touched. Deleting a project releases its hardware reservations.
- **Anything short goes on the reorder suggestions.** A part reserved beyond what's in stock is now suggested for ordering, even when it has no reorder point set.
- Updating doesn't change existing assemblies, projects or inventory.

### Layout
- **The "+" buttons moved to their sections.** + Estimate, + Invoice and + Client are now at the top of Sales & Clients. + Project and + Work Order are at the top of Projects & Work, and + Employee (admins only) is at the top of Team. Each button only shows if your role can open that page.
- **The dashboard's top bar is gone.** Settings is still in the left sidebar.
- **Time Clock is at the bottom of the left sidebar**, always in reach, for roles that can open it. It's still on the Team page too.

## v0.33.0-beta — 2026-12-23

### Parts → Assemblies → System types, all on the schedule
- **Parts (components) can be added to a project on their own,** with a quantity, under the new "Parts (components)" row in the project window. "Remove selected part" takes a part and its tasks off again.
- **Each of a part's steps becomes its own task on the schedule and the Gantt,** named step + part. Tasks follow the order the steps are listed, and each waits for the step before it. Hours = minutes per piece × share of pieces × quantity, rounded to the quarter hour.
- **Task hours follow the part's step times.** Change a step's minutes in the component and its unfinished tasks update the next time the project opens. Finished tasks keep the hours they took.
- **New "Move up" / "Move down" buttons for steps** in the component window. Step order is the order the part's tasks run in.
- **Assemblies can hold other assemblies.** The new "Assemblies inside this one" section in the assembly window takes an assembly and how many go into one of this one. An assembly can't be put inside itself, directly or further down.
- **System types list what they're built from.** The new "What's in it..." button on the System Types page lists the top assemblies for one system, with quantities.
- **Pick a system on a project and everything fills in.** The new "System" row in the project window takes a system type and a quantity. Everything it's built from goes on the project: assemblies, the assemblies inside them, their parts, and a task for every part step. Quantities multiply all the way down the chain.
- **Tasks follow the build order.** An assembly's own work waits for its parts and inner assemblies, and the next level up waits for that, all the way to the system. Separate parts and assemblies can run side by side when there are extra workers.
- **Grouped on the Gantt.** Everything added with a system or an assembly sits under one phase named after it. "Remove selected assembly / system" takes all of it off in one go.
- **The assembly's task list is now only its own work** (assembling, welding up, wrapping). Part steps come from the parts automatically. The old "Generate tasks from components" button is gone, because it would have counted part work twice. Before, an assembly made one combined task per step name across all its parts.
- The assembly window's lists, the project's assembly list and the component list show every row, with no scroll bars of their own.
- Updating doesn't change existing projects, parts, assemblies or system types.

## v0.32.1-beta — 2026-12-23

### Dashboard follows the role
- **Each dashboard card shows only if the person's role can open the page it comes from:**
  - The invoice totals, receivables, overdue and due-soon lists need Invoices.
  - Expenses this month needs Expenses.
  - The tax set-aside needs the Financial Overview.
  - Low stock needs Parts or Inventory.
  - Open work orders, purchase orders and part reservations need their own pages.
  - Upcoming project tasks need Projects or the Schedule.
- **Recent documents only lists the types the role can open:** estimates, invoices, or all of them with the Documents page.
- **New "My pay" card:** someone whose user account is linked to an employee sees their own recent payroll records (pay period, hours, gross, withheld, net) whatever their role. Nobody else's pay is shown.

## v0.32.0-beta — 2026-12-23

### Roles and page access
- **New Team > Roles page (Admin only).** The admin can create a role, name it, and tick the pages it can open. Pages are grouped by sidebar section, with a tick-all box for each section. A role can be renamed, and its users stay on it. Deleting a role moves its users to Standard.
- **Each user gets one of these roles** in Team > Users. The role list there shows every role the admin has set up.
- **Admin is built in.** It opens every page and is still the only role that manages users, roles and backups. It can't be renamed or deleted.
- **Standard is built in too.** It starts with every page except user accounts, which is what standard users could see before. Its pages can be changed, but it can't be renamed or deleted.
- **What a role can't open is hidden:** sidebar sections with none of its pages, section tiles, dashboard quick buttons and Search. If a page is reached another way, the program says the role doesn't include it instead of opening it.
- The dashboard is always open.

## v0.31.1-beta — 2026-12-23

### Schedule
- **Tasks with a kept date can be on weekends and days off.** Travel can go on a Saturday or Sunday and stays there instead of moving to the next shop day. That day counts as the task's first day, and the project's people are counted as away for it. Picking a date by hand ticks "Keep date", so a weekend you choose stays.
- Tasks without a kept date still start on shop days only.

## v0.31.0-beta — 2026-12-22

### The shop plans itself
- **Every project is planned automatically, all together.** Each time a project is saved (and when the program starts), every active project is re-planned around the shop's people.
- **One person per project unless you add more.** The first person is the shop's shared worker. Projects take turns for that person in start-date order, and a project further down fills any time the ones above leave free.
- **Extra workers:** set "Workers on this project" in the project window. Each extra worker works only that project and takes the next task that's ready, so tasks run side by side. Each task keeps its full hours, and links between tasks are still followed.
- **Finished early? The schedule moves up.** When a task is marked Done or 100%, the program asks when it actually finished. The tasks after it, in that project and the projects queued behind it, move up to start from then. The finished task shows the hours it really took.
- **Locked dates stay put.** Truck loading and everything after it (travel, install) keep their dates, and so does a set day leading into the truck load. Other work is fitted around them, and a task is split over days when it has to go around one. The project's people are counted as busy during locked tasks, so other projects plan around them too.
- **New "Keep date" box** on each task, in the task list and the task window. Picking a start date or time by hand, or dragging a bar, ticks it, so a date you choose isn't moved.
- Nothing that hasn't started is planned before today, or before its project's start date.
- Work already under way stays where it is.

## v0.30.4-beta — 2026-12-22

### All projects schedule: stacked like the old chart
- **Every project shares the same rows.** There is one row per phase and one per task name, and each project's bars sit on that row in the project's own color. Each phase row is followed by its tasks. Names that differ only by spaces or capitals share a row.
- **Rows follow the order the work happens inside the projects**, not just the calendar, so a phase that comes first in its projects shows first.
- **Old-style bars:** one block per working day with end marks, dots over the time not worked, and phase bars in each project's color.
- **Each project's links are drawn** as grey elbow lines between its own bars.
- **Click any bar to open that project.**
- This is now the default layout. "One block per project" is still in the Layout list, and it is where you drag bars to move tasks.
- Print and Save PDF draw the stacked chart the same way.

## v0.30.3-beta — 2026-12-22

### No scroll bars on schedules and Gantts
- **All projects schedule is one chart.** Every project's rows sit in a single chart that fits the screen's width and shows every row, with no scroll bars inside it. The page scrolls instead.
- **The project task list shows every task.** It no longer stops at a fixed height with its own scroll bar. The project page scrolls instead.

### Buttons always on screen
- **Button rows wrap onto a second line when the window is narrow**, instead of running off the edge. This covers every toolbar and button row in the program (about 85 of them), including the schedule buttons and the Gantt toolbar.

## v0.30.2-beta — 2026-12-22

### Gantt PDF
- **Fixed: "Couldn't make the PDF: conflicting size constraints."** A project with about 20 to 60 rows made a chart page taller than the paper, so Print Gantt and Gantt PDF failed. Rows are sized to fit, and the chart is now scaled to fit the whole page, never just its width.

### Fewer accidents
- **The mouse wheel over a closed drop-down box scrolls the page** instead of changing the box's choice. Scrolling down a project used to flip the Gantt's chart scale (or other drop-downs) by accident.
- **Esc no longer closes the project window.** Use Close. In other windows, Esc with a drop-down list open just closes the list.

## v0.30.1-beta — 2026-12-22

### Gantt printing and PDF
- **Fixed: printing or saving the Gantt as a PDF could freeze Adobe.** At finer scales (especially Hour), every page carried the whole schedule's bars and dotted lines hidden past its edges, which made the file huge (a sample went from about 21 MB to under 1 MB). Each page now holds only the dates it shows.
- The dotted line between a task's work blocks is spaced a little wider on printouts, so it stays light to open.

## v0.30.0-beta — 2026-12-22

### Gantt back to the old style
- **Each task is drawn as the hours actually worked on each day.** A task that runs over several days shows one short block per working day, from the time it starts to shop close, and from shop open to the time it ends. Each block has small end marks. Nights, weekends and days off between them show as a dotted line. This works for both day tasks and hour tasks, at every chart scale.
- **Each task's name shows to the right of its bar**, as well as in the name column.
- **Dependency lines are back.** A grey line with an arrow runs from the end of each task to the start of the task that waits on it.
- Taller rows (26 pixels), so bars, names and lines have room.
- Orange end marks show tasks on the critical path, and red end marks show late tasks.
- The printed and PDF Gantt uses the same style.

### Print every Gantt scale
- **New "Print scale" box on the Gantt toolbar:** Same as chart, Fit all, Hour, Day, Week, Month or Quarter. Print and Save PDF use the scale you pick.
- Hour scale prints hour marks over each day's shop hours.
- A scale too wide for one page carries on over more pages, a stretch of dates per page. The page title shows "dates part X of Y".
- Weekends and days off are shaded on Hour, Day and Week printouts.

### Windows centered
- **Every window now opens centered on its screen.** A window still shrinks to fit if it's bigger than the screen.
- The project's task list and Gantt sit centered on the project page instead of hugging the left side.

## v0.29.1-beta — 2026-12-22

### Project schedule and Gantt
- **The project's Gantt now fits with no scroll bars.** On "Fit all" it spreads the whole schedule across the chart's width and grows tall enough to show every row. It redraws to fit when the window is resized.
- **The task list and Gantt are no wider than 1150 pixels** (left-aligned), so they don't stretch across a wide screen. The task list shows more rows before it scrolls (taller), with compact 22-pixel rows.
- Gantt rows are slimmer (18 pixels) with smaller text, and the name column is a little narrower.

### Split tasks
- **The time between a split task's parts shows as a dotted line (....)** on the Gantt, at every chart scale. The parts are drawn at their exact times, so evenings, weekends and days off between parts show up as dots.

## v0.29.0-beta — 2026-12-22

### Split a task over days
- **A task can be done in separate parts on different days.** In the task window, under "Split over days":
  - "Split evenly over N days" divides the task's hours into half-hour steps.
  - "+ Add part" and "Remove part" change the parts by hand. Each part has its own day, start time and hours.
  - "Join back into one block" undoes the split.
- Parts must sit inside that day's shop hours, on a working day, without overlapping. The task's length is the total of its parts.
- Moving a split task (dragging it, a link pushing it, moving its phase, lining up tasks) moves all its parts by the same number of working days.
- The Gantt draws one bar per part, joined by a dashed line.

### Click a bar for details
- **Clicking a bar on a project's Gantt opens that task's details** (dragging still moves or resizes it).
- **+ Phase, + Task and + Milestone buttons** sit right above the project's Gantt.

### Thinner schedule and Gantt
- The project's task list and Gantt use slimmer rows (and a shorter chart) so the project page scrolls more cleanly.

### Tests
- New test for split tasks (even split, span, moving the parts together, joining back). 167 tests pass.

## v0.28.1-beta — 2026-12-22

### Line up tasks by hours
- **"Line up tasks..." can use each task's estimated hours as its length** (a box ticked by default in its window). Tasks then run back to back inside shop hours:
  - A task longer than the shop day rolls over into the next working day.
  - When a task ends partway through a day, the next task starts right then, in the same day. For example, a 2.75-hour task followed by a 13.5-hour task on 6-hour days: the second task gets 3.25 hours on day 1, 6 hours on day 2 and 4.25 hours on day 3.
- Days off, weekends and short days are skipped, the same as everywhere else in scheduling.

### Tests
- New test for lining up by estimated hours (a task filling the rest of a day, then rolling over). 165 tests pass.

## v0.28.0-beta — 2026-12-22

### Days off and short days
- **Settings > Shop hours has a "Days off and short days" list** for holidays, shutdowns and half days.
  - Tick Closed for a day off. Untick it and give the hours for a short day (for example 08:00 - 12:00), or for a Saturday worked.
- Scheduling skips closed days and only uses a short day's hours.
  - An hour task gets just those hours that day and carries the rest to the next working day.
  - A whole-day task on a short day ends at that day's closing time.
- The Gantt chart's shop-hours shading follows each day's own hours.
- A start time is checked against that day's hours.

### Line up tasks
- **New "Line up tasks..." button on a project's schedule.** Pick a start date and time, and every unfinished task (under 100%) is placed back to back from there, following its links, shop hours, days off and short days. Gaps are closed and finished tasks stay where they are. Nothing is saved until you click Save.
- **A finished task (100% or Done) no longer holds back the tasks linked after it**, so the remaining work can start before a finished task's planned dates.

### Steps for each component
- **A component's time per piece can be broken into steps**: for example Cut, Weld, Drill detail, Deburr, Install inserts. Each step has its own minutes per piece.
  - A step only some pieces get can be set to a % of pieces (50 = half). It then adds that share of its time.
  - The component's total minutes per piece is the sum of its steps and is filled in automatically. Without steps, the total is typed in as before.
  - Set them up under Manufacturing > Components > Edit, in "Steps for each piece" (+ Add step / Remove step). The component list shows each component's steps.
- **Building an assembly's tasks now makes one task per step**, in shop order: cut, bend, drill, drill detail, deburr, install inserts, weld, grind, assemble, finish, paint. Each task's hours come from that step's time across all the assembly's components. A component without steps still counts under its main operation.
- **A preloaded part's cutting time was split out of its overall time** into its own step, applied at start-up only if that part still had its original time.
- Existing project task hours and saved time estimates aren't recalculated.

### Tests
- New tests for days off and short days (day tasks, hour tasks carrying over a half day, closing time on a short day), lining up tasks, and component steps. 164 tests pass.

## v0.27.0-beta — 2026-12-21

### Scrolling
- **Lists inside scrolling pages no longer trap the mouse wheel.** The wheel scrolls the list under the mouse until it reaches the top or bottom, then the page around it carries on. A list with nothing to scroll passes the wheel straight to the page. Drop-down lists keep their own scrolling. This applies to every window.

### Shop hours and working days
- **Scheduling now always follows the shop hours and working days in Settings.** The "Schedule tasks within shop hours" switch is gone, so it can't be left off by mistake.
- Tasks only start on working days and inside shop hours. A task moved onto a day off moves to the next working day, and an hour task set to start after closing moves to the next opening.
- A task's length counts working days (or shop hours), and an hour task that runs past closing carries over to the next working day.
- Tasks pushed by their links land on working time.
- Settings now checks that closing time is after opening time.

### Phases
- **A phase's start date and time can be edited**, in the task list or the task window.
  - Changing the date moves every task in the phase by the same number of working days, keeping their spacing.
  - Changing the time sets when the phase's first task starts.
- A phase with no tasks can be given its own start date, time and length.
- The task list shows each phase starting when its first task starts, as soon as a project opens.

### Save buttons
- **When a Save works and the window stays open, the button turns a darker shade and reads "Saved ✓"**, with the save time in its tooltip. It goes back to normal as soon as something is changed again. If a message pops up during the save (something needed fixing), the button doesn't change.

### Projects & Work
- **The Projects & Work page lists every current project and every work order still in house** under its buttons.
  - Projects show status, start, target, planned finish, % done and the next task.
  - Work orders show status, priority, date and scheduled date.
  - Double-click a row to open it. The lists refresh when you close it.

### Calendar
- **Current projects now show on the Calendar** as green chips on each working day from their first task to their last (or from the project's start to its target when it has no tasks yet).
  - A flag chip marks each project's target date.
  - The tooltip shows the project's dates, status and the tasks running that day.
  - Click a chip to open the project.

### Tests
- New test covering working-time starts, working-day lengths, after-hours starts, and phases moving their tasks (by date and by time). 159 tests pass.

## v0.26.0-beta — 2026-12-21

Task editing overhaul.

### Edit tasks right in the project's task list
- Click a cell to change a task's **name, start date, start time, length, % complete, status, owner or estimated hours** without opening another window. Press Enter or click away to finish.
- Start date and status are always-visible pickers: one click opens them.
- After each change, linked tasks that would now start too early move, phases refit and the Gantt chart redraws at once. Nothing is saved until you click Save.
- Double-click the kind, phase or depends-on cells (or use Edit task) to open the full task window for links, kind, phase, color and notes.
- Phase rows take their dates and length from their tasks, so those cells are locked on phases.

### Start times
- **A start time can be set on any task** (except phases and milestones), in the list or the task window. A task measured in days starts at opening time. Give it a different start time and its length switches to hours (1 day = one shop day), so it can start partway through the day.
- A start time outside shop hours is refused with a message instead of quietly moving the task to the next opening.
- An hour task linked after a whole-day task may start any time on the day that task finishes.

### Edit task window
- **Depends on: one click ticks a box**, and the link type is a normal drop-down (both used to need several clicks to start editing).
- The task window now opens over the project window, not over the main window.

### Other
- Change log entries no longer mention projects, tasks or other details entered in the program.
- New tests for the task list cells (length, start time, start day, phases locked) and for an hour task starting partway through the day its predecessor finishes. 158 tests pass.

## v0.25.2-beta — 2026-12-21

Fixes to the Edit task window.

- **Depends on: rows no longer tick themselves.** Scrolling the list was ticking every row it showed. Saving then failed with an "already waits on this task" message. Now only a row you tick, or whose link type or lag you change, is used.
- **Depends on only lists tasks this one can wait on.** Tasks that already come after it in the chain are left out, so you can't pick one that would make a loop.
- **% complete accepts decimals** like 13.75 (it rounds to 14), and a "%" sign. Before, anything that wasn't a whole number was quietly saved as 0. A value outside 0-100 now shows a message instead.

## v0.25.1-beta — 2026-12-21

Task start dates can be changed.

### Why it happened
The program treated a link as setting the exact start date, so the start date box was greyed out on every task linked to another. Dragging a linked bar changed the link's lag instead of the date. Saving a project would also have pulled every linked task up against the one before it, which would have erased the gaps planned in the old program.

### What changed
- **A link now sets the earliest a task may start, not the exact day.** Any later date you pick is kept, so planned gaps stay.
- **The start date (and start time for hour tasks) can be edited on every task except phases**, including linked tasks, in the task window.
- **Same-day hand-off is allowed.** A whole-day task linked finish-to-start may start on the day the task before it finishes, as in the old program. When the program places a task itself, it still uses the next working day.
- **A date that's too early snaps to the earliest allowed day.** Moving a task later pushes any linked task that would now start too early, and everything after it follows. Tasks that still fit are left alone.
- **Dragging a linked bar** on either Gantt chart now just moves it, and the same rules apply.
- **Dragging on the all-projects schedule only saves the project you dragged in.** The other projects are left untouched.
- Existing schedules that already follow the links keep their dates; only phase brackets are refitted over their tasks.

### Tests
- New test covering planned gaps, same-day hand-off, a task moved later pushing the next one, and a too-early date snapping forward. 157 tests pass.

## v0.25.0-beta — 2026-12-21

Scheduling and readability fixes.

### Scheduling
- **All-projects schedule can now be edited.** Drag a bar to move a task, or drag its right end to change its length. The change saves right away, and tasks linked to it move with it, using the same rules as the project window.
- **Projects with no tasks now show up** on the all-projects schedule as "no tasks yet (double-click to add them)". Before, they were hidden, so they looked impossible to schedule.
- **Double-click a project name or any of its tasks** on the all-projects schedule to open that project and add, remove or reorder tasks. The chart refreshes when you close it.
- **Phase brackets now cover their tasks.** A phase starts with its first task and ends with its last one, on screen and in the saved data. Its % complete follows its tasks.
- If someone else changed a project after the chart was opened, a drag on that project isn't saved. A message explains why, and the chart reloads.
- Month names along the top of the chart no longer overlap. Narrow months get a short name ("Nov 26" or "Nov"), and week dates are thinned out at the zoomed-out scales.

### Windows fit the screen
- Every window now opens inside the usable part of the screen (above the taskbar). A window that would hang off the bottom is moved up or shrunk. This fixes the project window opening with Save, Close and Create invoice off-screen on a 1080-pixel-tall monitor.

### Readable text (mostly dark mode)
- Dashboard banner: now a fixed deep navy with light text in both themes. In dark mode its background used to be light, so the white text disappeared.
- Date boxes (project start and target dates, and every other date picker) now use the theme's text color. They were dark grey on a dark background.
- Close, Cancel, Clear and similar buttons now use the normal theme button instead of white text on grey.
- Red warning text (overdue count, overdue title, schedule warnings, sign-in errors, "Short" and "Late" columns) uses a lighter red in dark mode.
- Disabled buttons (such as "Remove task" with nothing selected) now show as a flat grey button with muted text instead of faded white-on-red.
- Gantt phases and milestones are drawn in the brand blue, no longer in the text color (which was near-white in dark mode).
- Calendar: "In progress" and "Completed" chips use darker colors so their white text is readable.

### Under the hood
- Shared `ScheduleMath` (cascade and phase fitting) is used by the project window and the all-projects chart. `ScheduleCascadeService.Recalculate` now also fits phases.
- New tests: phase fitting on recalculate, and the chart's drag rules (linked tasks follow, the phase refits). The backup-while-saving test now waits for the other save to really start, so it no longer fails on a busy machine. 156 tests pass.

## v0.24.0-beta — 2026-12-21
Automated tests (Phase 6 of the debug checklist), plus the bugs they found.

**Automated tests**
- New test project in the repo (MettleShopManager.Tests): 154 tests covering 91 rows of the debug checklist. One command runs them all before each release (`dotnet test MettleShopManager.Tests`). Every test uses its own throwaway data folder.
- **What's covered:**
  - Database: upgrading every older database version with its records intact, an upgrade interrupted half-way, a power cut in the middle of a save, integrity checks, large data, the trash and the activity log.
  - Sign-in, users, lockout, the recovery key, and Admin-only actions.
  - Clients, vendors, estimates, invoices, conversions, payments, client credit, recurring invoices and statements.
  - Tax, rounding, AR aging boundaries, year-end and leap-day dates, 1099 thresholds, payroll, mileage, job costing and reports.
  - Every printout, rendered and read back: long multi-page invoices, accented and special characters, huge and negative amounts, no installed fonts.
  - Stock history, backorders, reservations, POs, BOMs and roll-up cost, assemblies, project scheduling (FS/SS/FF/SF, lag, hour tasks, loops), attachments.
  - Backups during saves, restores, bad backups, data-folder moves, CSV import/export, global search, and the update check and helper.

**Fixed (found by the tests)**
- **Sales tax and other money rounding:** exactly half a cent now rounds up, as sales tax does. $100 at 8.625% is $8.63 tax (it was $8.62). The same rule applies to deposits, withholding, markup and every other two-decimal amount.
- **Backups while someone is saving:** a backup taken while another PC (or this one) was saving could fail with "database is locked". It now waits its turn, up to 30 seconds.
- **Tax collected:** each payment's share of an invoice's tax is now rounded to the cent, so reports no longer carry stray fractions of a cent.
- **Attachments outside the data folder:** a damaged or edited database could point an attachment at any file on the PC. Deleting such an attachment now never touches a file outside the program's files folder, and opening one is refused.
- **Search by printed numbers:** global search and the invoice/estimate list search now find numbers the way they're printed (EST:2612007, WO:..., PO:..., RFQ:..., PRJ:..., with or without the colon or a space). Global search also finds purchase orders, RFQs and RFIs now.

**Behind the scenes**
- Recovery-key reset, estimate conversion, AR aging and search moved out of the windows into shared code, so the tests run them exactly as the program does. Nothing changes in how they look or work.

---

## v0.23.0-beta — 2026-12-20
Safe updates (Phase 5 of the debug checklist).

**Only genuine updates are installed**
- The download is checked against the SHA-256 fingerprint and size that GitHub publishes for that exact release file. A damaged, cut-off or tampered download is refused, and nothing is installed.
- The download address must be one of this program's own GitHub releases (https, github.com, DaDuck87/Mettle-Shop-Manager). Anything else is refused.
- The program inside the download must carry the same version number as the release.
- Pre-releases and drafts are never offered, and a version that can't be read is never treated as newer.
- If you click Yes on the launch update prompt and the install is refused, you're now told why (before, it was only written to the log).
- Nothing changes when you publish: GitHub adds the fingerprint to every release file automatically.

**A failed update is undone automatically**
- Before installing, the current version is copied to %LOCALAPPDATA%\MettleShopManager\updater\previous-version.
- The new version has to report that it opened its database. If it closes without reporting, doesn't report within about 5 minutes, or the files can't be copied in, the previous version is put back and reopened, and you're told the update was undone.
- If the failed version had already upgraded the database, the restored version offers the backup taken just before that upgrade.
- If the safety copy can't be made, the update isn't installed at all and you're told why.
- Downloaded update files left in the temp folder are cleaned up on the next launch.

**Other safety fixes**
- Opening an attachment that is a program or script (.exe, .bat, .ps1, .lnk and so on) asks first. With a shared data folder, someone else may have attached it.
- The overdue-reminder email now encodes the "To" address properly.

**Note**
- The update from v0.22.2 to v0.23.0 still runs through v0.22.2's updater. The new checks protect every update after this one.

---

## v0.22.2-beta — 2026-12-20
Faster program launch, and a fix for sharing the data folder between PCs.

**Faster launch**
- The program is now compiled ahead of time, so Windows no longer compiles it every time it opens. This is the biggest gain. The download is a little larger because of it.
- The PDF library (and its scan of every installed Windows font) is no longer loaded at launch. It loads the first time you print or make a PDF, so that first printout takes a moment longer.
- Each launch writes **startup-times.txt** in the data folder: how long each step took, from double-click to the dashboard. Time spent typing a password isn't counted. If launching still feels slow, this shows exactly which step it is.

**Fixed**
- **Database mode for shared folders.** The database was in SQLite's "WAL" mode, which can't be used safely on a network share. New databases are created that way, and v0.22.0's switch to the safe mode ran too late to take effect.
  - The switch now happens before the database is opened, and again right after a new database is created.
  - The extra -wal and -shm files beside the database go away once every PC has closed the program and one has opened it again.

---

## v0.22.1-beta — 2026-12-20
Hotfix for v0.22.0.

**Fixed**
- **No button responded to the mouse in v0.22.0.** The new double-click guard treated the first click on any button as an accidental double-click and ignored it.
  - A button that has never been clicked is now never blocked.
  - Double-clicks and clicks made while a button is still working are still ignored, as intended.
  - If anything inside the guard ever goes wrong, the click goes through instead of being swallowed.

---

## v0.22.0-beta — 2026-12-20
Data safety (Phase 4 of the debug checklist), built around your answers: several PCs may share one data folder, short stock is backordered, overpayments become client credit, and paid invoices are locked.

**Several PCs on one data folder**
- More than one PC (or copy of the program) can have the same data folder open at the same time.
- At start-up you're told who else has it open, e.g. "also open on OFFICE-PC (Owner)".
- **Edit-conflict warning:**
  - If someone else saved a record while you had it open, saving asks first. Yes = save yours anyway; No = don't save, reopen to see their changes.
  - Covers invoices, estimates, work orders, projects, POs, RFQs, RFIs, clients, vendors, employees, parts, house parts, time estimates, expenses and payroll runs.
- Two saves at the exact same moment can't silently overwrite each other; the second is stopped with a message.
- Saves wait up to 30 seconds if another PC is writing at that moment, instead of failing.
- **Version check:** if another PC already upgraded the data with a newer version, an older copy refuses to open it and says to update that PC first.
- **Cloud folder caution:** if the data folder is inside OneDrive, Dropbox or Google Drive and two PCs have it open, you're warned. Those can damage a shared database. A network share or NAS is the safe place.

**Stock: use or ship what's on hand, backorder the rest**
- **Manual issues:** issuing more than is on hand offers to issue what's there now and put the rest on backorder.
- **Make work orders:** completing a make work order does the same for each component (before, a short component was skipped entirely).
- **Filling backorders:** receiving the part (PO receipt, manual receipt or a completed make order) fills open backorders oldest first, and tells you what it filled.
- **Backorders tab:** new tab in Inventory to fill from stock now or cancel. Shows a count.
- Open backorders count against Available, so they show in Short and in Reorder suggestions. The Stock grid has a new BACKORDERED column.

**Invoices**
- **Paid invoices are locked.** Once the payments cover the total, the invoice is marked Paid and everything except the payments is read-only (a banner says so).
  - To change it, remove the payment(s) first; that unlocks it.
  - A paid invoice can't be deleted, and an expense can't be added to it.
- **Overpayments become client credit.** Saving payments that exceed the total asks to keep the extra as credit for that client.
  - The client's other invoices show the credit with an "Apply credit" button, recorded as a "Client credit" payment.

**Payroll**
- A finalized payroll run is locked: no edits, no regenerate, no delete. Finalize asks first.
- An Admin can reopen it with "Reopen (Admin)", which is written to the Activity log.

**All-or-nothing saves**
- Receiving a PO: stock, backorder fills and the PO's received quantities are saved together or not at all.
- Completing a make work order: components, finished parts and the "received" flag are saved together.
- Converting an estimate to a work order or project.
- Generating recurring invoices: also can't make duplicates if two PCs open at the same moment.
- Importing a backup from the earlier version: a failure leaves no half-import.

**Numbers**
- A deleted record's number is never handed out again (numbers in the trash count as used).
- Restoring an old trashed record whose number was taken gives it the next free number and tells you.
- The database refuses two records with the same number. Older data that already has a duplicate still opens; the start-up check names it.

**Start-up checks and backups**
- A backup is made automatically before any database upgrade (file name ends in "before-v0.22.0").
- Each start runs SQLite's integrity and link checks and reports anything wrong.
- If the daily automatic backup fails, you now get a warning with the last good backup date (before it failed silently).

**Guards**
- Buttons ignore a double-click and clicks made while they're still working, so nothing is saved, received or paid twice.
- Closing the program while editor windows have unsaved changes lists them and asks first.
- **Time clock:**
  - Saving an entry that looks wrong asks first: out before in, longer than 16 hours, in the future, or overlapping another shift for the same person (overnight shifts are fine).
  - Clocking in someone already clocked in is blocked.
- Clients, vendors and employees: an email or phone number that looks mistyped asks before saving (doesn't block).
- Estimate status changes are spelled out in the Activity log (e.g. "status Draft -> Sent").

**Files**
- CSV exports open correctly in Excel with accents and symbols (UTF-8 marker added).
- PDFs and exports are written to a temporary file first, so a failure never leaves a broken file.

**Fixed**
- An RFQ saved twice in one sitting (e.g. PDF, then Save) could be created twice.

---

## v0.21.0-beta — 2026-12-20
Platform upgrade and security fixes (Phases 2 and 3 of the debug checklist).

**Platform**
- Moved from .NET 8 to **.NET 10** (LTS, supported to November 2028).
- Updated the database library to EF Core 10, the printout library to QuestPDF 2026.9 and the QR code library to QRCoder 1.10.
- Your database updates itself the first time this version opens. No data changes except the new sign-in columns below.

**Security**
- **Passwords need at least 8 characters** (was 4). This applies to new accounts, password changes and recovery-key resets.
- **Short passwords are replaced at next sign-in.** If an existing password is under 8 characters, you sign in as usual and then the program asks for a new one before letting you in.
- **Sign-in lockout:**
  - After 5 wrong passwords in a row the account locks for 5 minutes.
  - Each further miss doubles the lock, up to 1 hour.
  - Usernames that don't exist get the same treatment, so the login screen doesn't reveal which usernames are real.
  - An Admin can clear a lock by opening the user in Settings > Users and saving.
  - A successful recovery-key reset also clears the lock.
  - Lockouts are written to the Activity log.
- **Recovery-key lockout:** the "Forgot password" screen uses the same rule (5 wrong keys, then a growing lock).
- **Admin checks inside every Admin action**, not just hidden buttons. Each action re-checks your role against the database before it runs. This covers:
  - Users: add, edit, delete.
  - Data & backups: backup, restore, import, export, change folders, delete database, trash.
  - Company settings, price list, recovery key and Activity log.
- **Stronger password storage:** the hashing work factor went from 100,000 to 600,000 rounds (current OWASP guidance). Existing passwords upgrade silently the next time each person signs in.
- **Log clean-up:**
  - error-log.txt rolls over to error-log.old.txt at 1 MB, so it can't grow forever.
  - Log entries and "Export diagnostics" now hide:
    - Windows user names in paths.
    - Email addresses.
    - Passwords, tokens and keys.
    - Long card or account-style numbers.

**Fixed**
- The new QuestPDF version ignores installed fonts by default, which would have stopped every printout. The program now turns installed fonts back on (printouts still use Segoe UI). A missing font falls back to another font instead of failing.

**Notes**
- Sign-in bookkeeping (wrong-password counts, lock times) no longer adds "Updated user" lines to the Activity log.
- "Keep me logged in" still skips the login screen. Users with short passwords are asked to change them the next time they sign in by hand.

---

## v0.20.0-beta — 2026-12-20
Adds the last five features from the original program that were still missing.

**Added**
- **Tasks measured in hours:**
  - A task's length can be whole days (`3` or `3d`), hours (`4h`, `1.5h`) or minutes (`90m`).
  - Hour tasks have a start time and run during shop hours. They carry over to the next working day at closing time.
  - Dependencies (FS/SS/FF/SF with lag) work between hour tasks and day tasks.
  - The task list shows start and end times and the length (e.g. `4h`).
  - Old .json backups bring hour tasks in with their start times.
- **Hour scale on the Gantt:** two-hour ticks, today's time line and shop hours shaded.
- **Dragging on the Gantt** (in the project editor):
  - **Move a task:** drag its bar. Days snap to whole days; hour tasks snap to half hours.
  - **Change a length:** drag the right end of a bar.
  - **Tasks that wait on others:** these keep their link, and the move changes the lag instead.
  - **Reorder rows:** drag a task name up or down. The order is saved.
  - Dependent tasks reschedule as soon as you drop, not only on Save.
- **All-projects Gantt:** a new "Same tasks on one row" layout shows the same task from different projects on one row, in project colors. Each project can be switched on or off.
- **Unsaved-changes warning:** closing an edit window with unsaved changes (Close, Esc or the X) now asks "Leave without saving?", as the original did.
- **Number prefixes as in the original:**
  - Numbers now show as EST:, WO:, PRJ:, PO:, RFQ: and RFI: (for example `EST:2612001`, `WO:2612003`). Invoices keep a plain number.
  - This applies in lists, window titles, search, the calendar, messages, PDFs and emails.

## v0.19.0-beta — 2026-12-20
Line-by-line comparison against the last Electron build, with the missing features added and every printout redone to match the original.

**Printouts now match the original program**
- **Invoice and estimate:** the original layout and order:
  - Bill To, then the items.
  - On the left: Notes, Terms, How to pay (QR code and Pay-now link) and Payments received.
  - On the right, the totals box: blue rules above Total and Balance due.
  - Deposit line on estimates.
  - Receipts printed one per page.
  - One-line company footer.
  - Black text throughout, like the original.
- **Work order:** the original layout, with a 2-column photo grid and Technician / Customer sign-off lines.
- **Purchase order, RFQ and RFI:** original layouts. RFQ and RFI can now be printed and emailed.
- **Client statement, reports and accountant report:** original sizes, headings and table style.
- **New printouts:** the Time Estimate printout, and a Gantt sheet that's properly drawn instead of a screenshot.

**Added from the original program**
- **Document numbers:** use the original YYMM### format (e.g. 2612001), restarting each month.
- **Dashboard:**
  - Quick buttons: + Estimate, Project, Work Order, Invoice, Client, Employee, Time Clock, Settings.
  - A "Due in the next 7 days" list with reminders.
  - An overdue count and total.
- **Keyboard shortcuts:** Ctrl+N (new), Ctrl+P / Ctrl+Shift+P (print), Ctrl+Shift+E, Ctrl+, (settings).
- **Help:** About, Export diagnostics and Open logs folder.
- **Window:** reopens at the same size and position.
- **Documents page:** files organized in folders by client, project and work order.
- **Recurring invoices:**
  - A page listing every recurring invoice.
  - Every 1, 2, 3, 6 or 12 months.
  - Missed dates are each created as drafts, with a message at startup.
- **Estimates:**
  - Saving an estimate as Approved creates its work order.
  - Convert to Work Order puts labor lines on the checklist and materials in the materials list.
  - Convert to Project carries the contract and estimate sheet.
  - Both open the existing record instead of making a duplicate.
  - New "Time & Parts Estimate..." button.
- **Projects:**
  - Money columns on the list: contract, billed, received, spent, profit.
  - Moving the project start date moves its tasks.
  - Employee time can be added from the Crew time tab.
  - Task templates: save, copy from a template or another project.
- **Gantt:**
  - Day / Week / Month / Quarter scale, Fit all, Today and Pop out.
  - Bar colors by status, and phase colors.
  - Summary of tasks, % complete, critical count and planned finish.
  - Late and blocked notices.
- **Cash-flow ledger:** print and PDF.
- **Bills of materials:** release a new revision, revision history and compare, copy a BOM to another part, import a BOM from CSV.
- **Stock:** export to CSV.
- **Payroll page:** this month's gross, withheld and net; a 6-month gross vs. net chart; gross by employee.
- **Print / PDF buttons:** Job Profit, AR Aging and 1099.
- **Backups:** the backup folder can be changed.
- **Settings page:** removed the redundant "Import database / backup" tile. Import stays at the top of Settings → Data & backups.
- **Old .json imports** now also bring in Time & Parts estimates, recurring frequency, BOM revisions, phase colors and task templates.

**Still to come** (all added in v0.20.0)
Hour-level task scheduling, dragging bars on the Gantt, the combined all-projects Gantt layout, the "unsaved changes" warning, and EST:/WO:/PO: number prefixes.

## v0.18.1-beta — 2026-12-20
**Added**
- **Automatic update check:** a few seconds after the program opens, it checks GitHub for a newer version. If there is one, it asks whether to install it now. It says nothing when you're up to date or offline.
- **Easier to find "Import a database or backup":**
  - It's now the first box on Settings → Data & backups, with an **Import database / backup file...** button.
  - It's also a tile on the Settings page in the sidebar.
  - It accepts this program's `.zip` backups, `.db` / `.sqlite` database files, and `.json` backups from the earlier version.
- The "Export everything to a file..." button sits next to it.

## v0.18.0-beta — 2026-12-20
Fixes the known issues from v0.17.2 and adds what was still missing from the old program.

**Added**
- **Multiple task dependencies, with link types and lag** (as in the old program). A task can wait on any number of other tasks. Each link is one of:
  - Starts after it finishes (FS)
  - Starts when it starts (SS)
  - Finishes when it finishes (FF)
  - Finishes when it starts (SF)

  Each link also has a lag in working days. Dependent tasks reschedule from the link that pushes them latest, and the critical path follows that link.
- **Old time estimates import from .json backups:**
  - Saved estimates come in as Time Estimates with the matching system type and inputs. Hours are recalculated.
  - Per-system default numbers are kept.
  - Components switched off are still switched off.
  - Custom estimator components are added.
- **Old payroll imports as pay runs:** entries paid on the same date now come in as one pay run with a line for each employee. Hours × rate is kept when it matches the amount paid.

**Fixed**
- **Duplicate numbers:** if another window already used a new invoice, estimate, PO, work order, project, RFQ or RFI number, the record takes the next free number and tells you.
- **Back:** reloads the page you return to, so it shows current data.
- **Updater in Program Files:** installs into folders that need administrator rights, such as Program Files, by asking Windows for permission once. The program then reopens normally.

## v0.17.2-beta — 2026-12-20
A debugging pass over the whole program fixed about 35 bugs.

**Data safety**
- Backups made while the program is open now include your latest changes, and no longer fail on Windows with "file in use". They use SQLite's online backup.
- Two backups made in the same second no longer collide.
- A restore that fails partway puts your current database and attached files back the way they were.
- Export uses the same safe copy as backups.
- Changing the data folder to one that already has data now asks whether to use it, replace it or cancel. Choosing a folder inside the current one is blocked.
- An old-format database is renamed at startup instead of being deleted.
- Unexpected errors are shown and written to `error-log.txt` in the data folder. The program stays open, so you don't lose work.
- Auto-lock keeps open edit windows and restores them when you sign back in.
- Esc while editing a table cell cancels only that cell instead of closing the window.
- You can't remove, demote or deactivate the last Admin, or deactivate your own account.
- Preloaded system types are added back after "Delete database" or an old-version .json restore.
- Usernames are no longer case-sensitive.

**Crashes fixed**
- Projects whose tasks depend on each other in a loop can now be saved, deleted and restored from trash. New loops can't be created.
- Bar charts no longer break on a negative value.
- Printing a PDF or importing a CSV that's still open in another program no longer fails.
- The update helper is more reliable. It waits for this exact copy of the program to close and handles folder names with accents.

**Math and editing**
- You can type a decimal point in quantity, markup %, mileage and payroll boxes.
- Dollar fields in the invoice, PO, expense, mileage, part, payroll and time windows accept edits properly.
- Editing a payment updates Paid and Balance. Payments are updated in place instead of being deleted and re-added on every save.
- A newly repeating invoice gets the correct next date, so it's no longer duplicated at the next start. Balances never go below zero.
- Task dates on the project screen refresh after saving.
- Project "Billed" and "Still owed" now include sales tax.
- Hand-entered time-clock hours are counted in payroll.
- Completing a make-parts work order:
  - issues components with their scrap allowance
  - takes components from whichever locations hold them
  - adds the finished parts to stock at their bill-of-materials cost
- Deleting an invoice frees its expenses to be billed again.
- The 1099 report uses $2,000 for 2026 and later ($600 before), matching the Reports page.
- Smaller fixes:
  - The invoice list refreshes after generating recurring invoices.
  - Signing out hides the previous user's screen.
  - Cancelled and closed POs aren't counted as open.
  - Converting an RFQ to a PO keeps the project link.
  - A task can't depend on a phase.
  - The signature pad saves correctly and is readable in dark mode.

**Known issues** (all fixed in v0.18.0)
- Two new-invoice (or PO / work order) windows open at once can both take the same number.
- Back returns to a page as it was; refresh it to see changes.
- The updater can't install into Program Files. Keep the program in your own folder.

## v0.17.1-beta — 2026-12-20
- Fixed "file is being used by another process" when restoring a backup. A `.zip` or `.db` restore is now set aside and finished at the next start, before the database opens.
- The updater reads the version from the zip's file name if a release tag is mistyped.

## v0.17.0-beta — 2026-12-20
- **Restore old backups:** Restore backup file now accepts this version's `.zip`, a bare database file (`.db`/`.sqlite`), and `.json` backups from the earlier version.
  - Clients, invoices, estimates, expenses, employees, payroll, time clock, mileage, work orders (with photos and signatures), projects, tasks, vendors, parts, BOMs, stock, POs, RFQs, RFIs, price list, repeating invoices and company info all come across.
  - User accounts are kept, and your current data is backed up first.
- The file picker opens in the old version's backups folder when it's found.
- The header shows only the version number (`v0.17.0-beta`). "C# core" was removed.

## v0.16.0 — 2026-12-20
- **New sidebar:** it shows only the main sections: Dashboard, Sales & Clients, Projects & Work, Purchasing & Inventory, Manufacturing, Financial, Team and Settings.
- Clicking a section opens a page of tiles for everything inside it. For example, Payroll Runs is only reached through Financial.
- The section stays highlighted while you're on one of its pages. Back returns to the section page.

## v0.15.0 — 2026-12-19
**Purchasing**
- **POs:**
  - New fields: project link, delivery-needed-by date, 7 statuses, shipping and other charges, item categories.
  - Partial receiving into stock.
  - Vendor payments, recorded as expenses.
  - PDF with signature lines, and email to vendor.
- **PO list:** project, late flag, paid, balance, search and status filter.
- **Vendors:** code, terms, lead days, approved and quality rating. The list shows ordered, owed and on-time %. Each vendor has its own page.

**Inventory**
- **Parts:** new fields:
  - revision
  - Buy or Outsource
  - standard cost
  - safety stock
  - lead days
  - active
  - lot tracked

  Plus CSV import, export and template, and Where used.
- **Documents:** files with a type and revision on parts and house parts.
- **House parts:** work instructions, BOM scrap %, reference and note, and roll-up cost.
- **BOM explosion:** multi-level, with needs vs. available and ordering for shortages. Make more creates a work order.
- **Transactions:** Receipt, Issue, Return, Adjustment and Transfer, with locations.
- **New Inventory page:**
  - Stock by location: allocated, available and on order.
  - Average cost and value.
  - Reorder suggestions that become POs or WOs.
  - Transaction history with CSV export.

**General**
- Back button (Alt+Left). Ctrl+F opens search. In edit windows, Ctrl+S saves and Esc closes.
- PDFs are filed in folders by client and project (by vendor for POs). Client and project windows have Documents folder buttons.

## v0.14.0 — 2026-12-19
- **Projects:**
  - New fields: project number, job site address, target finish, contract value, client details, Bidding status.
  - Search and status filter on the list.
- **Estimate sheet:** category lines, contingency (5%) and markup (20%), totals, and Create customer estimate.
- **Estimate vs. actual by category:** includes committed open-PO amounts, plus forecast final cost and profit.
- **Project financials:**
  - Money in and out, net cash and labor.
  - Billed and owed, open commitments and sales tax.
  - Cash-flow chart.
  - Ledger grouped by month, with filters and CSV export.
  - Expected cash and vendor payments.
- Project → invoice. Crew time tab.
- **Tasks:**
  - Phases and milestones.
  - % complete, status, owner, notes and estimated hours.
  - Baseline and critical path.
- **Gantt redrawn:**
  - Phases, milestones and progress.
  - Critical and late outlines.
  - Today line, baseline and weekend shading.
  - PDF and Print.
- New Schedule (all projects) page.

## v0.13.0 — 2026-12-19
- **Client editor:** display name, contact, notes and duplicate warning.
- **Client page:** totals, invoices and estimates, work orders, projects, print and email statement, + Estimate and + Invoice.
- **Clients list:** search, balance due, and a Receivables-by-client tab.
- CSV import and templates for clients and employees.
- Saving a document for a new customer adds them to Clients.

## v0.12.0 — 2026-12-19
- **Work orders:**
  - Editor rebuilt: customer and job, scheduling, checklist, crew time with labor cost, materials, photos, sign-off, PDF and Create invoice.
  - List with search and status filter.
- **Time Clock:** clock in against a work order or project, manual hours, hours by job, and an edit log.
- **Employees:** position, hire date, hourly or salary, cost rate, address and emergency contact. Each employee has their own page.
- **Payroll:** salaried staff, withholding and net pay.
- **Mileage:** from and to, and monthly summary.
- Job Profit rebuilt: by invoice, by project, and work orders not yet billed.

## v0.11.0 — 2026-12-19
- **Tax options** (NYS, Suffolk, NYS + Suffolk), with subtotal, tax and total on screen and in PDFs.
- **Estimates:** deposit %, statuses, and Convert to Invoice, Work Order or Project.
- **Documents:** company, contact, job and project links, line categories, Repeat monthly, Save PDF & email, and an OVERDUE flag.
- **Expenses:** reference, project, and Assign to invoice with markup.
- New Financial Overview and Reports (10 reports with CSV and PDF). Dashboard rebuilt.

## v0.10.0 — 2026-12-19
- **System Types** under Manufacturing: preloaded Signature, Perfect Fit, Free Standing, Transporter and panel systems, each with saved estimator inputs.
- **System calculator** on time estimates, using the same formula as the old app, plus Add to project schedule.

## v0.9.0 — 2026-12-19
- **Assemblies** under Manufacturing: components plus tasks. Adding one to a project brings in its components and scheduled tasks.
- Scheduling respects working days.

## v0.8.1 — 2026-12-19
- In-app updates work end to end. Release zips are flat (exe at the top level).

## v0.8.0 — 2026-12-19
- **Tabbed Settings:**
  - General: theme, auto-lock, tax set-aside, mileage and labor rates, payment QR code, shop hours.
  - Users.
  - Data & backups.
  - Price list.
  - Activity log.
- Owner recovery key and "Forgot password?".
- 30-day trash with restore.
- New RFQs, RFIs, Calendar and Material reservations pages.

## v0.7.6 — 2026-12-19
- In-app update via GitHub Releases (Settings → App updates).

## v0.7.0 – v0.7.5 — 2026-12-19
- Login with multiple users, roles and "Keep me logged in".
- Data folder setting, daily automatic backups, and export and import.
- Dashboard, Job Profit, Accountant Report and Global Search.
- Restyled to match the original app's look.
- Fixes:
  - The app closing right after login.
  - Clipped login and edit windows.
  - Report totals crashing.

## v0.6.0 — 2026-12-19
- Expenses with receipts, billable expenses pulled into invoices, AR Aging with reminder emails, and the 1099 report.
- Employees, Time Clock, Mileage and Payroll Runs.

## v0.5.0 — 2026-12-19
- Manufacturing Time Estimator: component library and estimate builder.

## v0.4.0 and earlier — 2026-12-19
- Rewrite as a native Windows (C# / WPF) program with a SQLite database, replacing the Electron version.
- Clients, invoices, estimates, PDFs, payments, recurring invoices, signatures and attachments.
- Work orders, projects with task scheduling and Gantt.
- Vendors, parts, house parts with BOMs, stock transactions and purchase orders.
