using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Parts, stock, backorders, reservations, purchase orders, BOMs, assemblies, projects,
/// scheduling, work orders, RFQs and RFIs.</summary>
public class OperationsTests : TestDb
{
    public OperationsTests()
    {
        ShopCalendar.Enabled = true;
        ShopCalendar.WorkingDays = new[] { false, true, true, true, true, true, false };
        ShopCalendar.Open = new TimeSpan(8, 0, 0); ShopCalendar.Close = new TimeSpan(16, 0, 0); ShopCalendar.HoursPerDay = 8;
    }

    private static int AddPart(string number, decimal onHand = 0, decimal cost = 0, decimal reorderPoint = 0, int? vendorId = null)
    {
        using var db = Db();
        var p = new Part { PartNumber = number, Name = number, UnitCost = cost, ReorderPoint = reorderPoint, VendorId = vendorId };
        db.Parts.Add(p); db.SaveChanges();
        if (onHand != 0) InventoryTransactionService.Post(p.Id, null, "Receipt", onHand, "start", "", "MAIN", cost);
        return p.Id;
    }

    private static StockItem Stock(int? partId, int? houseId = null) { using var db = Db(); return new StockCalculator(db).Get(partId, houseId)!; }

    [Fact, Trait("MSM", "MSM-075")]
    public void Parts_are_created_edited_deactivated_and_deleted()
    {
        var id = AddPart("BOLT-1", cost: 0.35m);
        using (var db = Db()) { var p = db.Parts.Find(id)!; p.Name = "Hex bolt"; p.Active = false; db.SaveChanges(); }
        using (var db = Db())
        {
            Assert.False(new StockCalculator(db).Get(id, null)!.Active);
            db.Parts.Remove(db.Parts.Find(id)!); db.SaveChanges();
            Assert.Empty(db.Parts); Assert.Single(db.Trash, t => t.Kind == "Part");
        }
    }

    [Fact, Trait("MSM", "MSM-076"), Trait("MSM", "MSM-087")]
    public void On_hand_always_equals_the_transaction_history()
    {
        var id = AddPart("PLATE", 0, 12);
        InventoryTransactionService.Post(id, null, "Receipt", 10, "PO", "", "MAIN", 12);
        InventoryTransactionService.Post(id, null, "Receipt", 5, "PO", "", "RACK-B", 15);
        InventoryTransactionService.Post(id, null, "Issue", -3, "WO", "", "MAIN");
        InventoryTransactionService.Post(id, null, "Adjustment", -1, "count", "found one bent", "RACK-B");
        InventoryTransactionService.Transfer(id, null, 2, "MAIN", "TRUCK", "move", "");
        InventoryTransactionService.Post(id, null, "Return", 1, "WO", "", "MAIN");
        var s = Stock(id);
        using var db = Db();
        var history = db.InventoryTransactions.Where(t => t.PartId == id).ToList();
        Assert.Equal(history.Sum(t => t.QuantityChange), s.OnHand);
        Assert.Equal(12m, s.OnHand);
        Assert.Equal(s.OnHand, s.Locations.Values.Sum());
        Assert.Equal(6m, s.Locations["MAIN"]); Assert.Equal(4m, s.Locations["RACK-B"]); Assert.Equal(2m, s.Locations["TRUCK"]);
        Assert.Equal((10 * 12m + 5 * 15m) / 15m, s.AvgCost);       // average of what was received
        Assert.Equal(s.OnHand * s.AvgCost, s.Value);
        Assert.Equal(db.Parts.Find(id)!.QuantityOnHand, s.OnHand);
    }

    [Fact, Trait("MSM", "MSM-077")]
    public void Using_more_than_on_hand_issues_what_is_there_and_backorders_the_rest()
    {
        var id = AddPart("TUBE", 3);
        var (issued, back) = InventoryTransactionService.IssueOrBackorder(id, null, 5, null, "WO WO:2612001", "");
        Assert.Equal((3m, 2m), (issued, back));
        Assert.Equal(0, Stock(id).OnHand); Assert.Equal(-2, Stock(id).Available);
        Assert.NotNull(InventoryTransactionService.Post(id, null, "Receipt", 10, "PO", "", "MAIN"));
        Assert.Equal(8, Stock(id).OnHand); Assert.Equal(8, Stock(id).Available);
    }

    [Fact, Trait("MSM", "MSM-078")]
    public void Reservations_hold_stock_until_released()
    {
        var id = AddPart("GLASS", 10);
        int resId;
        using (var db = Db()) { var r = new PartReservation { PartId = id, Qty = 4 }; db.PartReservations.Add(r); db.SaveChanges(); resId = r.Id; }
        Assert.Equal(4, Stock(id).Allocated); Assert.Equal(6, Stock(id).Available); Assert.Equal(10, Stock(id).OnHand);
        using (var db = Db()) { db.PartReservations.Find(resId)!.Status = "Released"; db.SaveChanges(); }
        Assert.Equal(0, Stock(id).Allocated); Assert.Equal(10, Stock(id).Available);
    }

    [Fact, Trait("MSM", "MSM-079")]
    public void Purchase_orders_from_reorder_suggestions_and_their_lifecycle()
    {
        int vid; using (var db = Db()) { var v = new Vendor { Name = "Metro Steel" }; db.Vendors.Add(v); db.SaveChanges(); vid = v.Id; }
        var id = AddPart("ANGLE", 2, 8, reorderPoint: 10, vendorId: vid);
        var sug = PurchaseOrderService.Suggestions();
        var line = Assert.Single(sug);
        Assert.Equal(8m, line.Qty);                                  // back up to the reorder point
        PurchaseOrderService.CreateFromShortages(sug);
        Assert.Empty(PurchaseOrderService.Suggestions());           // on order now
        Assert.Equal(8, Stock(id).OnOrder);
        using (var db = Db())
        {
            var po = db.PurchaseOrders.Include(p => p.Items).Single();
            Assert.Equal("Draft", po.Status); Assert.True(po.IsOpen); Assert.Equal(vid, po.VendorId);
            po.Items.Single().QtyReceived = 3; po.Status = "Partially Received"; db.SaveChanges();
            Assert.Equal(5, po.Items.Single().QtyRemaining);
        }
        Assert.Equal(5, Stock(id).OnOrder);
        using (var db = Db()) { db.PurchaseOrders.Single().Status = "Cancelled"; db.SaveChanges(); }
        Assert.Equal(0, Stock(id).OnOrder);
    }

    [Fact, Trait("MSM", "MSM-080")]
    public void A_failed_receive_changes_nothing_and_cannot_double_count()
    {
        var id = AddPart("SHEET", 0);
        try
        {
            AppDbContext.Batch(() =>
            {
                InventoryTransactionService.Post(id, null, "Receipt", 5, "PO PO:2612001", "", "MAIN");
                throw new IOException("network share dropped (simulated)");
            });
        }
        catch (IOException) { }
        Assert.Equal(0, Stock(id).OnHand);
        using var db = Db();
        Assert.Empty(db.InventoryTransactions);
    }

    [Fact, Trait("MSM", "MSM-081")]
    public void BOM_quantities_scrap_and_rolled_up_cost()
    {
        var bolt = AddPart("BOLT", 100, 0.50m); var plate = AddPart("PLATE", 20, 12m);
        int bracket, frame;
        using (var db = Db())
        {
            var b = new HousePart { PartNumber = "BRK-1", Name = "Bracket" };
            b.BomItems.Add(new BomItem { ComponentPartId = plate, Quantity = 1, ScrapPct = 10 });
            b.BomItems.Add(new BomItem { ComponentPartId = bolt, Quantity = 4 });
            db.HouseParts.Add(b); db.SaveChanges(); bracket = b.Id;
            var f = new HousePart { PartNumber = "FRM-1", Name = "Frame" };
            f.BomItems.Add(new BomItem { ComponentHousePartId = bracket, Quantity = 2 });
            f.BomItems.Add(new BomItem { ComponentPartId = bolt, Quantity = 8, ScrapPct = 5 });
            db.HouseParts.Add(f); db.SaveChanges(); frame = f.Id;
        }
        using (var db = Db())
        {
            var calc = new StockCalculator(db);
            Assert.Equal(1.1m * 12 + 4 * 0.5m, calc.RollCost(bracket));                     // 15.20
            Assert.Equal(2 * (1.1m * 12 + 4 * 0.5m) + 8.4m * 0.5m, calc.RollCost(frame));    // 34.60
            var needs = calc.Needs(frame, 3).ToDictionary(n => n.Label.Split(' ')[0], n => n.Need);
            Assert.Equal(3 * 2 * 1.1m, needs["PLATE"]);                                       // 6.6 plates
            Assert.Equal(3 * 2 * 4 + 3 * 8.4m, needs["BOLT"]);                                // 49.2 bolts
            Assert.Contains("FRM-1 - Frame", calc.WhereUsed(null, bracket));
        }
    }

    [Fact, Trait("MSM", "MSM-082"), Trait("MSM", "MSM-083"), Trait("MSM", "MSM-084")]
    public void Assemblies_and_components_and_projects_keep_their_own_copy()
    {
        int asmId, projId;
        using (var db = Db())
        {
            var fc = new FabricationComponent { Name = "Panel frame", MinutesPerUnit = 45 }; db.FabricationComponents.Add(fc);
            var a = new Assembly { Name = "Case" };
            a.Components.Add(new AssemblyComponent { Component = fc, Quantity = 2 });
            db.Assemblies.Add(a);
            var p = new Project { Number = 2612001, Name = "Museum" }; db.Projects.Add(p); db.SaveChanges();
            asmId = a.Id; projId = p.Id;
            var pa = new ProjectAssembly { ProjectId = p.Id, AssemblyId = a.Id, Name = a.Name, Quantity = 3 };
            db.ProjectAssemblies.Add(pa); db.SaveChanges();
            db.ProjectComponents.Add(new ProjectComponent { ProjectId = p.Id, ProjectAssemblyId = pa.Id, Name = "Panel frame", MinutesPerUnit = 45, Quantity = 6 });
            db.SaveChanges();
            Assert.Equal(90m, a.MinutesPerAssembly);
        }
        using (var db = Db())
        {
            var a = db.Assemblies.Include(x => x.Components).ThenInclude(c => c.Component).Single(x => x.Id == asmId);
            a.Components.Single().Component!.MinutesPerUnit = 60;   // the library changes later...
            db.SaveChanges();
            Assert.Equal(45m, db.ProjectComponents.Single().MinutesPerUnit);   // ...the project keeps what it was quoted with
            db.Assemblies.Remove(a); db.SaveChanges();                // even if the library assembly is deleted
            Assert.Single(db.ProjectAssemblies.Where(x => x.ProjectId == projId));
            Assert.Single(db.ProjectComponents);
        }
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact, Trait("MSM", "MSM-085")]
    public void Preset_system_types_load_once()
    {
        AppDbContext.SeedSystemsIfNeeded();
        int n; using (var db = Db()) n = db.SystemTypes.Count();
        Assert.True(n > 0);
        AppDbContext.SeedSystemsIfNeeded();
        using (var db = Db()) Assert.Equal(n, db.SystemTypes.Count());
    }

    [Fact, Trait("MSM", "MSM-063"), Trait("MSM", "MSM-067")]
    public void Projects_and_tasks_lifecycle()
    {
        int pid;
        using (var db = Db())
        {
            var p = new Project { Number = 2612001, Name = "Museum cases", Status = "Planning" };
            p.Tasks.Add(new ProjectTask { Name = "Design", Owner = "Owner", DurationDays = 3 });
            p.Tasks.Add(new ProjectTask { Name = "Build", DurationDays = 5 });
            db.Projects.Add(p); db.SaveChanges(); pid = p.Id;
        }
        using (var db = Db())
        {
            var t = db.ProjectTasks.Single(x => x.Name == "Design");
            t.Status = "Done"; t.PercentComplete = 100; db.SaveChanges();
            t.Status = "In progress"; t.PercentComplete = 50; db.SaveChanges();   // reopened
            db.ProjectTasks.Remove(db.ProjectTasks.Single(x => x.Name == "Build")); db.SaveChanges();
            Assert.Single(db.ProjectTasks.Where(x => x.ProjectId == pid));
            var p = db.Projects.Find(pid)!; p.Status = "Completed"; db.SaveChanges();
            db.Projects.Remove(p); db.SaveChanges();
            Assert.Empty(db.ProjectTasks);
        }
        int tid; using (var db = Db()) tid = db.Trash.Single(t => t.Kind == "Project").Id;
        Assert.Null(AppDbContext.RestoreFromTrash(tid));
        using (var db = Db()) Assert.Equal("In progress", db.ProjectTasks.Single().Status);
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Phase_stretches_over_its_tasks_when_the_schedule_is_recalculated()
    {
        int pid;
        var mon = new DateTime(2026, 12, 14);
        using (var db = Db())
        {
            var p = new Project { Number = 2612010, Name = "Phases" }; db.Projects.Add(p); db.SaveChanges(); pid = p.Id;
            // The phase's own saved dates are stale (a week early, one day long) -- older saves left these behind.
            var ph = new ProjectTask { ProjectId = pid, Name = "Shop drawings", IsPhase = true, StartDate = mon.AddDays(-7), DurationDays = 1 };
            db.ProjectTasks.Add(ph); db.SaveChanges();
            var a = new ProjectTask { ProjectId = pid, Name = "A", StartDate = mon, DurationDays = 3, ParentTaskId = ph.Id, PercentComplete = 60 };
            db.ProjectTasks.Add(a); db.SaveChanges();
            db.ProjectTasks.Add(new ProjectTask { ProjectId = pid, Name = "B", StartDate = mon, DurationDays = 1, DependencySpec = $"{a.Id}:FS:0", ParentTaskId = ph.Id });
            db.SaveChanges();
        }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db())
        {
            var phase = db.ProjectTasks.Single(x => x.ProjectId == pid && x.IsPhase);
            Assert.Equal(mon, phase.StartDate.Date);                         // starts with A (Mon)
            Assert.Equal(new DateTime(2026, 12, 17), phase.EndDate.Date);    // ends with B (Thu)
            Assert.Equal(45, phase.PercentComplete);                         // A 60% of 3 days, B 0% of 1 day
        }
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Chart_drag_rules_move_linked_tasks_and_refit_the_phase()
    {
        var mon = new DateTime(2026, 12, 14);
        var ph = new MettleShopManager.ViewModels.ProjectTaskViewModel { Id = 1, Name = "Phase", IsPhase = true, StartDate = mon.AddDays(-20), DurationDays = 1 };
        var a = new MettleShopManager.ViewModels.ProjectTaskViewModel { Id = 2, Name = "A", StartDate = mon, DurationDays = 2, Phase = ph };
        var b = new MettleShopManager.ViewModels.ProjectTaskViewModel { Id = 3, Name = "B", StartDate = mon, DurationDays = 2, Phase = ph };
        b.SetDeps(new[] { new MettleShopManager.ViewModels.DepLink(a, "FS", 0) });
        var list = new List<MettleShopManager.ViewModels.ProjectTaskViewModel> { ph, a, b };
        a.StartDate = mon.AddDays(7);   // A dragged a week later
        MettleShopManager.ViewModels.ScheduleMath.Cascade(list);
        MettleShopManager.ViewModels.ScheduleMath.FitPhases(list);
        Assert.Equal(new DateTime(2026, 12, 23), b.StartDate.Date);   // B follows A (Mon-Tue) -> Wed
        Assert.Equal(mon.AddDays(7), ph.StartDate.Date);
        Assert.Equal(b.EndDate, ph.EndDate);
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Gantt_bars_are_split_into_each_days_worked_hours()
    {
        // Mon 12/21/2026 10:00 for 13 hours, shop 8:00-16:00: Mon 10-16 (6 h), Tue 8-15 (7 h)
        var r = new MettleShopManager.Views.GanttRow
        {
            Start = new DateTime(2026, 12, 21), End = new DateTime(2026, 12, 22),
            StartAt = new DateTime(2026, 12, 21, 10, 0, 0), EndAt = new DateTime(2026, 12, 22, 15, 0, 0),
        };
        var p = r.WorkPieces();
        Assert.Equal(2, p.Count);
        Assert.Equal((new DateTime(2026, 12, 21, 10, 0, 0), new DateTime(2026, 12, 21, 16, 0, 0)), p[0]);
        Assert.Equal((new DateTime(2026, 12, 22, 8, 0, 0), new DateTime(2026, 12, 22, 15, 0, 0)), p[1]);
        // A day task Fri-Mon skips the weekend.
        var d = new MettleShopManager.Views.GanttRow { Start = new DateTime(2026, 12, 18), End = new DateTime(2026, 12, 21) };
        Assert.Equal(2, d.WorkPieces().Count);
        Assert.Empty(new MettleShopManager.Views.GanttRow { Kind = "milestone", Start = DateTime.Today, End = DateTime.Today }.WorkPieces());
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Gantt_prints_at_every_scale()
    {
        var rows = new List<MettleShopManager.Views.GanttRow>
        {
            new() { Label = "A", Start = new DateTime(2026, 12, 21), End = new DateTime(2026, 12, 23) },
            new() { Label = "B", Start = new DateTime(2026, 12, 28), End = new DateTime(2027, 2, 3), Percent = 40 },
        };
        rows[1].Preds.Add((0, "FS"));
        foreach (var scale in new[] { "fit", "hour", "day", "week", "month", "quarter" })
        {
            var pages = GanttPdfSheet.Pages("Test", rows, scale);
            Assert.NotEmpty(pages);
            Assert.Contains($"Project Schedule: {(scale == "fit" ? GanttPdfSheet.ZoomFor(45) : scale)}", pages[0].Svg);
        }
        // Hour and day scales carry on over more pages; fit all stays on one.
        Assert.Single(GanttPdfSheet.Pages("Test", rows, "fit"));
        Assert.True(GanttPdfSheet.Pages("Test", rows, "hour").Count > GanttPdfSheet.Pages("Test", rows, "day").Count);
        Assert.True(GanttPdfSheet.Pages("Test", rows, "day").Count > 1);
        var path = Path.Combine(Path.GetTempPath(), $"gantt-{Guid.NewGuid():N}.pdf");
        GanttPdfSheet.Generate(path, "Test", rows, "hour");
        Assert.True(new FileInfo(path).Length > 1000);
        // Each page draws only its own dates: a long schedule at the hour scale stays small (it used to be
        // megabytes, and froze the PDF viewer).
        Assert.True(new FileInfo(path).Length < 1_500_000, $"hour PDF is {new FileInfo(path).Length} bytes");
        Assert.All(GanttPdfSheet.Pages("Test", rows, "hour"), pg => Assert.True(pg.Svg.Length < 60_000));
        File.Delete(path);
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Gantt_pdf_fits_the_page_for_any_number_of_rows()
    {
        // A project with 20-60 rows used to fail with "conflicting size constraints" (the chart was taller than the page).
        foreach (var n in new[] { 1, 12, 25, 30, 36, 42, 49, 60, 90 })
        {
            var rows = new List<MettleShopManager.Views.GanttRow>();
            for (int i = 0; i < n; i++)
                rows.Add(new() { Label = "Row " + i, Kind = i % 8 == 0 ? "phase" : "task", Start = new DateTime(2027, 1, 4).AddDays(i % 40), End = new DateTime(2027, 1, 6).AddDays(i % 40) });
            foreach (var scale in new[] { "fit", "day", "week" })
            {
                var path = Path.Combine(Path.GetTempPath(), $"gantt-{Guid.NewGuid():N}.pdf");
                GanttPdfSheet.Generate(path, "Test", rows, scale);
                Assert.True(new FileInfo(path).Length > 1000);
                File.Delete(path);
            }
        }
    }

    private static ProjectTask T(int id, string name, decimal hours, int? after = null, bool locked = false, DateTime? at = null, int days = 1)
        => new() { Id = id, Name = name, EstimatedHours = hours, DurationHours = locked && at?.TimeOfDay == TimeSpan.Zero ? 0 : hours, DurationDays = days,
                   StartDate = at ?? new DateTime(2027, 1, 4), LockedDate = locked, DependsOnTaskId = after, DependencySpec = after is int a ? $"{a}:FS:0" : "" };

    private static void WithSixHourDays(Action body)
    {
        var (o0, c0, h0) = (ShopCalendar.Open, ShopCalendar.Close, ShopCalendar.HoursPerDay);
        ShopCalendar.Open = new TimeSpan(8, 0, 0); ShopCalendar.Close = new TimeSpan(14, 0, 0); ShopCalendar.HoursPerDay = 6;
        try { body(); } finally { (ShopCalendar.Open, ShopCalendar.Close, ShopCalendar.HoursPerDay) = (o0, c0, h0); }
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Shop_planner_queues_projects_for_the_shared_worker_and_works_around_locked_days() => WithSixHourDays(() =>
    {
        // A (starts first): 10 h of work, then a locked half-day on Thu 1/7 (corners, 3.5 h from 8:00).
        var a = new Project { Id = 1, Number = 1, StartDate = new DateTime(2027, 1, 4), Workers = 1, Tasks =
        {
            T(1, "A1", 10),
            new ProjectTask { Id = 2, Name = "A corners", EstimatedHours = 3.5m, DurationDays = 1, StartDate = new DateTime(2027, 1, 7), LockedDate = true, DependencySpec = "1:FS:0" },
        } };
        // B waits for the same person: 9 h job, then a 2 h job.
        var b = new Project { Id = 2, Number = 2, StartDate = new DateTime(2027, 1, 4), Workers = 1, Tasks = { T(3, "B1", 9), T(4, "B2", 2, after: 3) } };
        ShopScheduler.Plan(new List<Project> { a, b }, new DateTime(2027, 1, 1));
        Assert.Equal(new DateTime(2027, 1, 4, 8, 0, 0), a.Tasks[0].StartMoment);          // Mon 8:00 - Tue 12:00
        Assert.Equal(new DateTime(2027, 1, 5, 12, 0, 0), a.Tasks[0].EndMoment);
        var b1 = b.Tasks[0];
        Assert.Equal(new DateTime(2027, 1, 5, 12, 0, 0), b1.StartMoment);                 // picks up when A1 ends
        // Tue 2 h + Wed 6 h, then Thu after the corners (11:30) for the last 1 h: split around the locked half-day.
        Assert.False(string.IsNullOrEmpty(b1.Parts));
        Assert.Equal(new DateTime(2027, 1, 7, 12, 30, 0), b1.EndMoment);
        Assert.Equal(new DateTime(2027, 1, 7, 12, 30, 0), b.Tasks[1].StartMoment);
        Assert.Equal(new DateTime(2027, 1, 7, 8, 0, 0), a.Tasks[1].StartMoment);          // locked task didn't move
    });

    [Fact, Trait("MSM", "MSM-064")]
    public void Shop_planner_moves_work_up_when_a_task_finishes_early() => WithSixHourDays(() =>
    {
        var p = new Project { Id = 1, Number = 1, StartDate = new DateTime(2027, 1, 4), Tasks = { T(1, "Cut", 12), T(2, "Detail", 6, after: 1) } };
        p.Tasks[0].StartDate = new DateTime(2027, 1, 4, 8, 0, 0);
        p.Tasks[0].PercentComplete = 100; p.Tasks[0].Status = "Done";
        p.Tasks[0].ActualFinish = new DateTime(2027, 1, 4, 13, 0, 0);                      // planned for 2 days, done Mon 1:00 PM
        ShopScheduler.Plan(new List<Project> { p }, new DateTime(2027, 1, 4, 13, 0, 0));
        Assert.Equal(new DateTime(2027, 1, 4, 13, 0, 0), p.Tasks[1].StartMoment);
        Assert.Equal(5m, p.Tasks[0].DurationHours);                                       // the finished task shows what it really took
    });

    [Fact, Trait("MSM", "MSM-064")]
    public void Shop_planner_runs_tasks_side_by_side_with_extra_workers() => WithSixHourDays(() =>
    {
        Project Make(int workers) => new() { Id = 1, Number = 1, StartDate = new DateTime(2027, 1, 4), Workers = workers,
            Tasks = { T(1, "Frames", 6), T(2, "Screens", 6), T(3, "Assemble", 3, after: 1) } };
        var one = Make(1);
        ShopScheduler.Plan(new List<Project> { one }, new DateTime(2027, 1, 1));
        Assert.Equal(new DateTime(2027, 1, 5, 8, 0, 0), one.Tasks[1].StartMoment);         // one person: Screens waits for Frames
        var two = Make(2);
        ShopScheduler.Plan(new List<Project> { two }, new DateTime(2027, 1, 1));
        Assert.Equal(two.Tasks[0].StartMoment, two.Tasks[1].StartMoment);                 // both start Monday 8:00
        Assert.Equal(new DateTime(2027, 1, 5, 8, 0, 0), two.Tasks[2].StartMoment);       // linked task still waits for its predecessor
        // An extra worker only helps their own project: the other project still queues for the shared person.
        var other = new Project { Id = 2, Number = 2, StartDate = new DateTime(2027, 1, 4), Tasks = { T(4, "Other", 6) } };
        var again = Make(2);
        ShopScheduler.Plan(new List<Project> { again, other }, new DateTime(2027, 1, 1));
        Assert.True(other.Tasks[0].StartMoment >= new DateTime(2027, 1, 5, 8, 0, 0));
    });

    [Fact, Trait("MSM", "MSM-064")]
    public void A_kept_date_can_sit_on_a_weekend() => WithSixHourDays(() =>
    {
        var travel = new ProjectTask { Id = 2, Name = "Travel", DurationDays = 1, StartDate = new DateTime(2027, 2, 14), LockedDate = true, DependencySpec = "1:FS:0" };
        Assert.Equal(new DateTime(2027, 2, 14), travel.EndDate);                               // the Sunday counts as its day
        var p = new Project { Id = 1, Number = 1, StartDate = new DateTime(2027, 2, 1), Tasks =
        {
            new ProjectTask { Id = 1, Name = "Load", DurationHours = 2, EstimatedHours = 2, StartDate = new DateTime(2027, 2, 12, 11, 0, 0), LockedDate = true },
            travel,
            new ProjectTask { Id = 3, Name = "Install", DurationDays = 5, StartDate = new DateTime(2027, 2, 15), LockedDate = true, DependencySpec = "2:FS:0" },
        } };
        ShopScheduler.Plan(new List<Project> { p }, new DateTime(2027, 2, 1));
        Assert.Equal(new DateTime(2027, 2, 14), travel.StartDate.Date);                       // not pushed to Monday
        Assert.Equal(new DateTime(2027, 2, 19), p.Tasks[2].EndDate);
        // Without "Keep date" a weekend start still moves to the next shop day.
        var vm = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "X", StartDate = new DateTime(2027, 2, 14), DurationDays = 1 };
        MettleShopManager.ViewModels.ScheduleMath.Cascade(new List<MettleShopManager.ViewModels.ProjectTaskViewModel> { vm });
        Assert.Equal(new DateTime(2027, 2, 15), vm.StartDate.Date);
    });

    [Fact]
    public void A_parts_steps_become_tasks_in_step_order()
    {
        var part = new FabricationComponent { Id = 7, Name = "Bracket", MinutesPerUnit = 99, Operations =
        {
            new ComponentOperation { Step = "Weld", MinutesPerPiece = 4, SharePercent = 50, SortOrder = 2 },
            new ComponentOperation { Step = "Cut", MinutesPerPiece = 1.5m, SharePercent = 100, SortOrder = 0 },
            new ComponentOperation { Step = "Drill", MinutesPerPiece = 2, SharePercent = 75, SortOrder = 1 },
        } };
        var tasks = MettleShopManager.ViewModels.AssemblyPlanner.PartTasks(part, 40);
        Assert.Equal(new[] { "Cut Bracket", "Drill Bracket", "Weld Bracket" }, tasks.Select(t => t.Name));   // listed order, not alphabetical
        Assert.Equal(1m, tasks[0].Hours);          // 1.5 min x 40 = 60 min
        Assert.Equal(1m, tasks[1].Hours);          // 2 min x 75% x 40 = 60 min
        Assert.Equal(1.25m, tasks[2].Hours);       // 4 min x 50% x 40 = 80 min -> quarter hour
        // Step times change later: the task follows them.
        part.Operations.Single(o => o.Step == "Weld").MinutesPerPiece = 6;
        Assert.Equal(2m, MettleShopManager.ViewModels.AssemblyPlanner.CurrentStepHours(part, "Weld", 40));
        Assert.Null(MettleShopManager.ViewModels.AssemblyPlanner.CurrentStepHours(part, "Paint", 40));
        // A part with no steps is one task for its whole time.
        var plain = new FabricationComponent { Name = "Plate", Style = "Cut", MinutesPerUnit = 6 };
        Assert.Equal(("Cut Plate", "Cut", 1m), MettleShopManager.ViewModels.AssemblyPlanner.PartTasks(plain, 10).Single());
    }

    [Fact]
    public void A_system_works_down_the_chain_part_to_panel_to_unit()
    {
        var ell = new FabricationComponent { Id = 1, Name = "Ell", Operations = { new ComponentOperation { Step = "Cut", MinutesPerPiece = 1.5m, SharePercent = 100 } } };
        var panel = new Assembly { Id = 10, Name = "Panel", Components = { new AssemblyComponent { ComponentId = 1, Component = ell, Quantity = 4 } },
                                   Tasks = { new AssemblyTask { Name = "Assemble", HoursPerAssembly = 0.5m } } };
        var unit = new Assembly { Id = 20, Name = "Unit", SubAssemblies = { new AssemblyChild { ChildAssemblyId = 10, Quantity = 2 } },
                                  Tasks = { new AssemblyTask { Name = "Wrap", HoursPerAssembly = 1 } } };
        Assembly? Find(int id) => id == 10 ? panel : id == 20 ? unit : null;

        var node = MettleShopManager.ViewModels.AssemblyPlanner.Expand(unit, 3, Find);       // 3 units
        var panels = node.Inside.Single();
        Assert.Equal(6m, panels.Count);                                                     // 2 panels x 3 units
        Assert.Equal(24m, panels.Parts.Single().Pieces);                                    // 4 ells x 6 panels
        Assert.Equal(3m, panels.Work.Single().Hours);                                       // 0.5 h x 6 panels
        Assert.Equal(3m, node.Work.Single().Hours);                                         // 1 h x 3 units
        Assert.Equal("Panel x6", panels.Label);

        // Hardware multiplies down the chain too: 10 nutserts per panel x 6 panels.
        panel.Hardware.Add(new AssemblyHardware { PartId = 5, Part = new Part { Id = 5, Name = "Nutsert" }, Quantity = 10 });
        Assert.Equal(60m, MettleShopManager.ViewModels.AssemblyPlanner.Expand(unit, 3, Find).Inside.Single().Hardware.Single().Qty);
        panel.Hardware.Clear();

        // No loops: a Panel can't take a Unit that already holds it.
        Assert.True(MettleShopManager.ViewModels.AssemblyPlanner.WouldLoop(10, 20, id => id == 20 ? new[] { 10 } : Array.Empty<int>()));
        Assert.False(MettleShopManager.ViewModels.AssemblyPlanner.WouldLoop(20, 10, id => Array.Empty<int>()));
        // A loop that's already in the data doesn't hang the planner.
        panel.SubAssemblies.Add(new AssemblyChild { ChildAssemblyId = 20, Quantity = 1 });
        Assert.NotNull(MettleShopManager.ViewModels.AssemblyPlanner.Expand(unit, 1, Find));
    }

    [Fact]
    public void Calendar_days_are_the_days_the_gantt_draws_work()
    {
        // 12 hours from Thu 2/4 8:00 = Thu 8h + Fri 4h; nothing on the weekend.
        var t = new ProjectTask { Name = "Cut", StartDate = new DateTime(2027, 2, 4, 8, 0, 0), DurationHours = 12 };
        var days = MettleShopManager.Views.GanttRow.TaskPieces(t).Select(p => p.S.Date).Distinct().ToList();
        Assert.Equal(new[] { new DateTime(2027, 2, 4), new DateTime(2027, 2, 5) }, days);
        // Split into a Monday part and a Wednesday part: Tuesday has no work.
        var split = new ProjectTask { Name = "Weld", StartDate = new DateTime(2027, 2, 8, 8, 0, 0), DurationHours = 6,
            Parts = ProjectTask.FormatParts(new[] { (new DateTime(2027, 2, 8, 8, 0, 0), 3m), (new DateTime(2027, 2, 10, 8, 0, 0), 3m) }) };
        days = MettleShopManager.Views.GanttRow.TaskPieces(split).Select(p => p.S.Date).Distinct().ToList();
        Assert.Equal(new[] { new DateTime(2027, 2, 8), new DateTime(2027, 2, 10) }, days);
    }

    [Fact]
    public void Roles_start_with_admin_and_standard()
    {
        using var db = Db();
        var roles = db.AppRoles.ToList();
        Assert.Contains(roles, r => r.Name == "Admin");
        var std = roles.Single(r => r.Name == "Standard");
        var pages = std.Pages.Split(',');
        Assert.Contains("invoices", pages);
        Assert.Contains("projects", pages);
        Assert.DoesNotContain("users", pages);                                                 // user accounts stay Admin-only
        db.AppRoles.Add(new AppRole { Name = "Shop floor", Pages = "projects,workorders,timeclock" });
        db.SaveChanges();
        Assert.Equal(3, db.AppRoles.Count());
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Shop_planner_never_starts_before_the_project_or_now() => WithSixHourDays(() =>
    {
        var p = new Project { Id = 1, Number = 1, StartDate = new DateTime(2027, 2, 1), Tasks = { T(1, "Cut", 2) } };
        ShopScheduler.Plan(new List<Project> { p }, new DateTime(2027, 1, 4, 9, 7, 0));
        Assert.Equal(new DateTime(2027, 2, 1, 8, 0, 0), p.Tasks[0].StartMoment);
        var q = new Project { Id = 2, Number = 2, StartDate = new DateTime(2026, 12, 1), Tasks = { T(2, "Cut", 2) } };
        ShopScheduler.Plan(new List<Project> { q }, new DateTime(2027, 1, 4, 9, 7, 0));
        Assert.Equal(new DateTime(2027, 1, 4, 9, 15, 0), q.Tasks[0].StartMoment);          // rounded up to the next quarter hour
    });

    [Fact, Trait("MSM", "MSM-064")]
    public void Days_off_and_short_days_shape_the_schedule()
    {
        // Mon-Fri 8:00-14:00; 12/24-12/27 off, 12/31 8:00-12:00, 1/1 off.
        var (o0, c0, h0) = (ShopCalendar.Open, ShopCalendar.Close, ShopCalendar.HoursPerDay);
        ShopCalendar.Open = new TimeSpan(8, 0, 0); ShopCalendar.Close = new TimeSpan(14, 0, 0); ShopCalendar.HoursPerDay = 6;
        ShopCalendar.LoadExceptions(new[]
        {
            new ShopDayException { Date = new DateTime(2026, 12, 24) }, new ShopDayException { Date = new DateTime(2026, 12, 25) },
            new ShopDayException { Date = new DateTime(2026, 12, 26) }, new ShopDayException { Date = new DateTime(2026, 12, 27) },
            new ShopDayException { Date = new DateTime(2026, 12, 31), Closed = false, Open = "08:00", Close = "12:00" },
            new ShopDayException { Date = new DateTime(2027, 1, 1) },
        });
        try
        {
            var wed = new DateTime(2026, 12, 23);
            Assert.False(ShopCalendar.IsWorkDay(wed.AddDays(1)));                      // Christmas Eve off
            Assert.Equal(new DateTime(2026, 12, 28), ShopCalendar.NextWorkDay(wed.AddDays(1)));
            Assert.Equal(4m, ShopCalendar.HoursOn(new DateTime(2026, 12, 31)));
            // Day tasks: 23rd, then 28, 29, 30, 31, then Jan 4 (1/1 off, 1/2-3 weekend)
            Assert.Equal(new DateTime(2027, 1, 4), ShopCalendar.EndDate(wed, 6));
            // Hour tasks: 10 hours from 12/30 8:00 = 6 on the 30th + 4 on the short 31st, finishing at noon
            Assert.Equal(new DateTime(2026, 12, 31, 12, 0, 0), ShopCalendar.AddWorkHours(new DateTime(2026, 12, 30, 8, 0, 0), 10));
            Assert.Equal(new DateTime(2027, 1, 4, 9, 0, 0), ShopCalendar.AddWorkHours(new DateTime(2026, 12, 30, 8, 0, 0), 11));
            Assert.Equal(new DateTime(2026, 12, 30, 8, 0, 0), ShopCalendar.SubtractWorkHours(new DateTime(2026, 12, 31, 12, 0, 0), 10));
            // A day task on the short day ends at its closing time
            var (s, e) = ProjectTask.Moments(new DateTime(2026, 12, 31), 1, 0);
            Assert.Equal(new DateTime(2026, 12, 31, 12, 0, 0), e);
        }
        finally { ShopCalendar.Exceptions = new(); (ShopCalendar.Open, ShopCalendar.Close, ShopCalendar.HoursPerDay) = (o0, c0, h0); }
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Line_up_closes_gaps_from_a_start_and_leaves_finished_tasks()
    {
        var mon = new DateTime(2026, 12, 14);
        var a = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "A", StartDate = mon, DurationDays = 1, PercentComplete = 100 };
        var b = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "B", StartDate = mon.AddDays(10), DurationDays = 1 };
        var c = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "C", StartDate = mon.AddDays(20), DurationDays = 2 };
        var d = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "D", StartDate = mon, DurationHours = 3 };
        b.SetDeps(new[] { new MettleShopManager.ViewModels.DepLink(a, "FS", 0) });
        c.SetDeps(new[] { new MettleShopManager.ViewModels.DepLink(b, "FS", 0) });
        d.SetDeps(new[] { new MettleShopManager.ViewModels.DepLink(c, "FS", 0) });
        var list = new List<MettleShopManager.ViewModels.ProjectTaskViewModel> { a, b, c, d };
        MettleShopManager.ViewModels.ScheduleMath.LineUp(list, new DateTime(2026, 12, 16, 8, 0, 0));   // Wed 8:00
        Assert.Equal(mon, a.StartDate);                                    // finished: stays
        Assert.Equal(new DateTime(2026, 12, 16), b.StartDate);             // Wed
        Assert.Equal(new DateTime(2026, 12, 17), c.StartDate);             // Thu-Fri
        Assert.Equal(new DateTime(2026, 12, 21, 8, 0, 0), d.StartMoment);  // Mon 8:00 (weekend skipped)
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Line_up_by_estimated_hours_fills_each_day()
    {
        // 6-hour days: 2.75 h then 13.5 h -> the second task gets 3.25 h on day 1, 6 h on day 2, 4.25 h on day 3.
        var (o0, c0, h0) = (ShopCalendar.Open, ShopCalendar.Close, ShopCalendar.HoursPerDay);
        ShopCalendar.Open = new TimeSpan(8, 0, 0); ShopCalendar.Close = new TimeSpan(14, 0, 0); ShopCalendar.HoursPerDay = 6;
        try
        {
            var mon = new DateTime(2026, 12, 14);
            var a = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "Cut", StartDate = mon, DurationDays = 1, EstimatedHours = 2.75m };
            var b = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "Drill", StartDate = mon, DurationDays = 1, EstimatedHours = 13.5m };
            b.SetDeps(new[] { new MettleShopManager.ViewModels.DepLink(a, "FS", 0) });
            var list = new List<MettleShopManager.ViewModels.ProjectTaskViewModel> { a, b };
            MettleShopManager.ViewModels.ScheduleMath.LineUp(list, mon.AddHours(8), useEstimatedHours: true);
            Assert.Equal(mon.AddHours(8), a.StartMoment);
            Assert.Equal(mon.AddHours(10.75), a.EndMoment);
            Assert.Equal(mon.AddHours(10.75), b.StartMoment);
            Assert.Equal(mon.AddDays(2).AddHours(12.25), b.EndMoment);   // Wed 12:15
            Assert.Equal(3, b.DurationDays);
        }
        finally { (ShopCalendar.Open, ShopCalendar.Close, ShopCalendar.HoursPerDay) = (o0, c0, h0); }
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Split_task_parts_set_its_span_and_move_together()
    {
        var mon = new DateTime(2026, 12, 14);   // shop 8:00-16:00 in tests
        var even = ProjectTask.ParseParts(ProjectTask.SplitEvenly(mon.AddHours(8), 9, 3));
        Assert.Equal(3, even.Count);
        Assert.Equal(new[] { 3m, 3m, 3m }, even.Select(p => p.Hours).ToArray());
        Assert.Equal(mon.AddDays(2).AddHours(8), even[2].Start);

        var t = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "T", StartDate = mon, DurationDays = 1 };
        // Mon 13:00 for 2 h, then Wed 8:00 for 4 h
        t.SetParts(ProjectTask.FormatParts(new[] { (mon.AddHours(13), 2m), (mon.AddDays(2).AddHours(8), 4m) }));
        Assert.True(t.IsSplit);
        Assert.Equal(6m, t.DurationHours);
        Assert.Equal(mon.AddHours(13), t.StartMoment);
        Assert.Equal(mon.AddDays(2).AddHours(12), t.EndMoment);
        Assert.False(t.CanEditLength);

        // Moving it 3 working days later (Mon -> Thu) moves both parts: Thu 13:00 and Mon (weekend skipped) 8:00
        t.StartDate = mon.AddDays(3).AddHours(13);
        var moved = ProjectTask.ParseParts(t.Parts);
        Assert.Equal(mon.AddDays(3).AddHours(13), moved[0].Start);
        Assert.Equal(mon.AddDays(7).AddHours(8), moved[1].Start);

        // Joining back clears the parts
        t.SetParts("");
        Assert.False(t.IsSplit);
    }

    [Fact]
    public void Component_steps_hollow_ell_cuts_in_one_and_a_half_minutes()
    {
        using (Db()) { }
        AppDbContext.SeedSystemsIfNeeded();
        using (var db = Db())
        {
            var ell = db.FabricationComponents.Single(c => c.Name == "H-1 Hollow ell");   // preloaded library
            Assert.Equal(21.5m, ell.MinutesPerUnit);
            Assert.Equal(new[] { ("Cut", 1.5m), (SystemEstimator.OtherWorkStep, 20m) }, ell.Breakdown());
        }

        // Steps with a share of the pieces, and assembly tasks built one per step
        var comp = new FabricationComponent
        {
            Name = "Part", Style = "Cut", MinutesPerUnit = 99,
            Operations =
            {
                new ComponentOperation { Step = "Cut", MinutesPerPiece = 1.5m, SortOrder = 0 },
                new ComponentOperation { Step = "Weld", MinutesPerPiece = 4, SharePercent = 50, SortOrder = 1 },
                new ComponentOperation { Step = "Deburr", MinutesPerPiece = 1, SortOrder = 2 },
            },
        };
        Assert.Equal(4.5m, ComponentOperation.Total(comp.Operations));   // 1.5 + 4 x 50% + 1
        var plain = new FabricationComponent { Name = "Plain", Style = "Cut", MinutesPerUnit = 6 };
        var asm = new Assembly
        {
            Name = "A",
            Components = { new AssemblyComponent { Component = comp, Quantity = 40 }, new AssemblyComponent { Component = plain, Quantity = 10 } },
        };
        var plan = MettleShopManager.ViewModels.AssemblyPlanner.TaskPlan(asm);
        Assert.Equal(new[] { "Cut", "Deburr", "Weld" }, plan.Select(p => p.Name).ToArray());   // shop order
        Assert.Equal(2m, plan[0].HoursPerAssembly);      // (40 x 1.5 + 10 x 6) / 60
        Assert.Equal(0.67m, plan[1].HoursPerAssembly);   // 40 x 1 / 60
        Assert.Equal(1.33m, plan[2].HoursPerAssembly);   // 40 x 2 / 60
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Tasks_land_on_working_time_and_phases_move_their_tasks()
    {
        var fri = new DateTime(2026, 12, 18);
        var ph = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "Phase", IsPhase = true, StartDate = fri, DurationDays = 1 };
        var a = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "A", StartDate = fri.AddDays(1), DurationDays = 2, Phase = ph };   // Saturday
        var b = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "B", StartDate = fri, DurationDays = 1, Phase = ph };
        var h = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "H", StartDate = fri.AddHours(17), DurationHours = 3 };          // after closing
        b.SetDeps(new[] { new MettleShopManager.ViewModels.DepLink(a, "FS", 0) });
        var list = new List<MettleShopManager.ViewModels.ProjectTaskViewModel> { ph, a, b, h };
        MettleShopManager.ViewModels.ScheduleMath.Cascade(list);
        MettleShopManager.ViewModels.ScheduleMath.FitPhases(list);
        Assert.Equal(fri.AddDays(3), a.StartDate);                   // Saturday -> Monday
        Assert.Equal(fri.AddDays(4), a.EndDate);                     // 2 working days: Mon-Tue
        Assert.Equal(fri.AddDays(5), b.StartDate);                   // was too early: placed the next working day after A (Wed)
        Assert.Equal(fri.AddDays(3).AddHours(8), h.StartMoment);     // after hours -> Monday 08:00
        Assert.True(ph.PhaseHasTasks);
        Assert.Equal(fri.AddDays(3), ph.StartDate);

        // Phase moved 2 working days later (Mon -> Wed): its tasks move with it
        MettleShopManager.ViewModels.ScheduleMath.MovePhase(list, ph, fri.AddDays(5).AddHours(8));
        MettleShopManager.ViewModels.ScheduleMath.Cascade(list);
        MettleShopManager.ViewModels.ScheduleMath.FitPhases(list);
        Assert.Equal(fri.AddDays(5), a.StartDate);
        Assert.Equal(fri.AddDays(7), b.StartDate);                   // keeps its spacing: Wed -> Fri
        Assert.Equal(fri.AddDays(5), ph.StartDate);

        // A start time on the phase goes to its first task
        MettleShopManager.ViewModels.ScheduleMath.MovePhase(list, ph, fri.AddDays(5).AddHours(10));
        MettleShopManager.ViewModels.ScheduleMath.Cascade(list);
        MettleShopManager.ViewModels.ScheduleMath.FitPhases(list);
        Assert.Equal(fri.AddDays(5).AddHours(10), a.StartMoment);
        Assert.Equal(fri.AddDays(5).AddHours(10), ph.PhaseFirstStart);

        // An empty phase can be given its own date and length
        var empty = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "Empty", IsPhase = true, StartDate = fri, DurationDays = 1 };
        MettleShopManager.ViewModels.ScheduleMath.FitPhases(new List<MettleShopManager.ViewModels.ProjectTaskViewModel> { empty });
        Assert.True(empty.CanEditLength);
        empty.LengthText = "3";
        Assert.Equal(3, empty.DurationDays);
        Assert.Equal(2, MettleShopManager.ViewModels.ScheduleMath.WorkDaysBetween(fri, fri.AddDays(4)));   // Fri -> Tue
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Task_list_cells_set_length_start_time_and_day()
    {
        var mon = new DateTime(2026, 12, 14);
        var t = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "T", StartDate = mon, DurationDays = 1 };
        Assert.Equal("1d", t.LengthText);
        Assert.Equal("8:00", t.StartTimeText);
        t.LengthText = "3";                                   // days
        Assert.Equal(3, t.DurationDays); Assert.Equal(0, t.DurationHours);
        t.StartTimeText = "11:00";                            // a time other than opening: becomes an hour task
        Assert.Equal(24, t.DurationHours);
        Assert.Equal(mon.AddHours(11), t.StartMoment);
        t.StartDay = mon.AddDays(1);                          // new day keeps the time
        Assert.Equal(mon.AddDays(1).AddHours(11), t.StartMoment);
        t.LengthText = "2";                                   // back to whole days: starts at opening
        Assert.Equal(0, t.DurationHours); Assert.Equal(2, t.DurationDays); Assert.Equal(mon.AddDays(1), t.StartDate);
        Assert.Throws<FormatException>(() => t.LengthText = "abc");
        Assert.Throws<FormatException>(() => t.StartTimeText = "6:00");   // before shop opens
        var ph = new MettleShopManager.ViewModels.ProjectTaskViewModel { Name = "P", IsPhase = true, StartDate = mon, DurationDays = 5, PhaseHasTasks = true };
        ph.LengthText = "1";                                  // a phase with tasks takes its length from them
        Assert.Equal(5, ph.DurationDays);
        Assert.False(ph.CanEditLength);
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Linked_task_start_date_can_be_changed_and_gaps_are_kept()
    {
        int pid, bId;
        var mon = new DateTime(2026, 12, 14);
        using (var db = Db())
        {
            var p = new Project { Number = 2612011, Name = "Gaps" }; db.Projects.Add(p); db.SaveChanges(); pid = p.Id;
            var a = new ProjectTask { ProjectId = pid, Name = "A", StartDate = mon, DurationDays = 1 };
            db.ProjectTasks.Add(a); db.SaveChanges();
            var b = new ProjectTask { ProjectId = pid, Name = "B", StartDate = mon.AddDays(3), DurationDays = 1, DependencySpec = $"{a.Id}:FS:0" };  // Thu: a planned gap
            db.ProjectTasks.Add(b); db.SaveChanges(); bId = b.Id;
            db.ProjectTasks.Add(new ProjectTask { ProjectId = pid, Name = "C", StartDate = mon.AddDays(4), DurationDays = 1, DependencySpec = $"{b.Id}:FS:0" });
            db.SaveChanges();
        }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db()) Assert.Equal(mon.AddDays(3), db.ProjectTasks.Single(x => x.Id == bId).StartDate);   // gap kept

        // B moved later by hand: it stays there, and C (now too early) is pushed after it
        using (var db = Db()) { db.ProjectTasks.Single(x => x.Id == bId).StartDate = mon.AddDays(8); db.SaveChanges(); }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db())
        {
            Assert.Equal(mon.AddDays(8), db.ProjectTasks.Single(x => x.Id == bId).StartDate);
            Assert.Equal(mon.AddDays(9), db.ProjectTasks.Single(x => x.Name == "C").StartDate);
        }

        // Same-day hand-off (B on the day A finishes, as the old program allowed) is kept
        using (var db = Db()) { db.ProjectTasks.Single(x => x.Id == bId).StartDate = mon; db.SaveChanges(); }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db()) Assert.Equal(mon, db.ProjectTasks.Single(x => x.Id == bId).StartDate);

        // B given a start time (an hour task, 11:00 on the day A finishes) is kept as well
        using (var db = Db()) { var bb = db.ProjectTasks.Single(x => x.Id == bId); bb.StartDate = mon.AddHours(11); bb.DurationHours = 8; db.SaveChanges(); }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db()) Assert.Equal(mon.AddHours(11), db.ProjectTasks.Single(x => x.Id == bId).StartMoment);
        using (var db = Db()) { var bb = db.ProjectTasks.Single(x => x.Id == bId); bb.DurationHours = 0; db.SaveChanges(); }

        // B set before A finishes: it snaps to the earliest allowed day (Tue)
        using (var db = Db()) { db.ProjectTasks.Single(x => x.Id == bId).StartDate = mon.AddDays(-3); db.SaveChanges(); }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db()) Assert.Equal(mon.AddDays(1), db.ProjectTasks.Single(x => x.Id == bId).StartDate);
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void Schedule_follows_dependencies_lag_and_working_days()
    {
        int pid;
        var mon = new DateTime(2026, 12, 14);
        using (var db = Db())
        {
            var p = new Project { Number = 2612001, Name = "Schedule" }; db.Projects.Add(p); db.SaveChanges(); pid = p.Id;
            var a = new ProjectTask { ProjectId = pid, Name = "A", StartDate = mon, DurationDays = 3 };           // Mon-Wed
            db.ProjectTasks.Add(a); db.SaveChanges();
            db.ProjectTasks.Add(new ProjectTask { ProjectId = pid, Name = "B fs", DurationDays = 2, StartDate = mon, DependencySpec = $"{a.Id}:FS:0" });
            db.ProjectTasks.Add(new ProjectTask { ProjectId = pid, Name = "C fs+2", DurationDays = 1, StartDate = mon, DependencySpec = $"{a.Id}:FS:2" });
            db.ProjectTasks.Add(new ProjectTask { ProjectId = pid, Name = "D ss+1", DurationDays = 1, StartDate = mon, DependencySpec = $"{a.Id}:SS:1" });
            db.ProjectTasks.Add(new ProjectTask { ProjectId = pid, Name = "E ff", DurationDays = 2, StartDate = mon, DependencySpec = $"{a.Id}:FF:0" });
            db.ProjectTasks.Add(new ProjectTask { ProjectId = pid, Name = "F 4h", DurationHours = 4, StartDate = mon, DependencySpec = $"{a.Id}:FS:0" });
            db.SaveChanges();
        }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db())
        {
            var t = db.ProjectTasks.Where(x => x.ProjectId == pid).ToDictionary(x => x.Name);
            Assert.Equal(new DateTime(2026, 12, 17), t["B fs"].StartDate.Date);      // Thu
            Assert.Equal(new DateTime(2026, 12, 21), t["C fs+2"].StartDate.Date);    // Thu + 2 working days = Mon
            Assert.Equal(new DateTime(2026, 12, 15), t["D ss+1"].StartDate.Date);    // Tue
            Assert.Equal(new DateTime(2026, 12, 15), t["E ff"].StartDate.Date);      // finishes with A on Wed
            Assert.Equal(new DateTime(2026, 12, 17, 8, 0, 0), t["F 4h"].StartMoment); // hour task starts Thu 08:00
        }
        // moving the first task moves everything after it
        using (var db = Db()) { db.ProjectTasks.Single(x => x.Name == "A").StartDate = mon.AddDays(7); db.SaveChanges(); }
        ScheduleCascadeService.Recalculate(pid);
        using (var db = Db()) Assert.Equal(new DateTime(2026, 12, 24), db.ProjectTasks.Single(x => x.Name == "B fs").StartDate.Date);
    }

    [Fact, Trait("MSM", "MSM-064")]
    public void A_dependency_loop_does_not_hang()
    {
        int pid;
        using (var db = Db())
        {
            var p = new Project { Number = 2612002, Name = "Loop" }; db.Projects.Add(p); db.SaveChanges(); pid = p.Id;
            var a = new ProjectTask { ProjectId = pid, Name = "A" }; var b = new ProjectTask { ProjectId = pid, Name = "B" };
            db.ProjectTasks.AddRange(a, b); db.SaveChanges();
            a.DependencySpec = $"{b.Id}:FS:0"; b.DependencySpec = $"{a.Id}:FS:0"; db.SaveChanges();
        }
        var task = Task.Run(() => ScheduleCascadeService.Recalculate(pid));
        Assert.True(task.Wait(TimeSpan.FromSeconds(10)));
    }

    [Fact, Trait("MSM", "MSM-068"), Trait("MSM", "MSM-051"), Trait("MSM", "MSM-089")]
    public void Attached_files_are_copied_in_and_survive_the_original_being_moved()
    {
        var src = Path.Combine(Root, "photo of site.jpg");
        File.WriteAllBytes(src, new byte[] { 1, 2, 3 });
        var rel = AttachmentFileService.CopyIntoStorage("projects", 7, src);
        File.Delete(src);                                                   // the original is gone
        var stored = Path.Combine(AppDbContext.FilesFolder, rel);
        Assert.True(File.Exists(stored));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(stored));
        var rel2 = AttachmentFileService.CopyIntoStorage("projects", 7, stored);   // same name again: no overwrite
        Assert.NotEqual(rel, rel2);
        AttachmentFileService.Delete(rel);
        Assert.False(File.Exists(stored));
        AttachmentFileService.Delete(rel);                                  // deleting a missing file is harmless
        var outside = Path.Combine(Root, "keep-me.txt"); File.WriteAllText(outside, "user file");
        var sneaky = Path.GetRelativePath(AppDbContext.FilesFolder, outside);   // "../keep-me.txt"
        Assert.False(AttachmentFileService.IsInsideStorage(sneaky));
        AttachmentFileService.Delete(sneaky);                                // can't reach outside the files folder
        AttachmentFileService.Delete(outside);                               // nor an absolute path
        Assert.True(File.Exists(outside));
    }

    [Fact, Trait("MSM", "MSM-069")]
    public void Project_money_reconciles_to_invoices_expenses_and_purchase_orders()
    {
        int pid; using (var db = Db()) { var p = new Project { Number = 2612001, Name = "Money", ContractValue = 10000 }; db.Projects.Add(p); db.SaveChanges(); pid = p.Id; }
        AddDoc(DocType.Invoice, 2612001, rate: 4000, projectId: pid, taxRate: 8.625m, payments: new[] { 2000m });
        AddDoc(DocType.Invoice, 2612002, rate: 1000, projectId: pid);
        using (var db = Db())
        {
            db.Expenses.Add(new Expense { ProjectId = pid, Amount = 750.25m, Description = "Steel", Date = DateTime.Today });
            var po = new PurchaseOrder { Number = 2612001, ProjectId = pid, Status = "Sent" };
            po.Items.Add(new PurchaseOrderItem { Description = "Glass", Qty = 2, UnitCost = 300 });
            db.PurchaseOrders.Add(po); db.SaveChanges();
        }
        var f = ProjectFinance.Build(pid);
        Assert.Equal(4345m + 1000m, f.Billed);
        Assert.Equal(2000m, f.Received);
        Assert.Equal(f.Billed - f.Received, f.Owed);
        Assert.Equal(750.25m, f.CashOut);
        Assert.Equal(600m, f.Committed);
        Assert.Equal(Math.Round(2000m * 345m / 4345m, 2, MidpointRounding.AwayFromZero), f.SalesTaxReceived);
    }

    [Fact, Trait("MSM", "MSM-070")]
    public void Make_work_order_completes_into_stock_once()
    {
        var steel = AddPart("STEEL", 10, 5);
        int hp;
        using (var db = Db())
        {
            var h = new HousePart { PartNumber = "LEG", Name = "Leg" };
            h.BomItems.Add(new BomItem { ComponentPartId = steel, Quantity = 2 });
            db.HouseParts.Add(h); db.SaveChanges(); hp = h.Id;
            var wo = PurchaseOrderService.MakeWorkOrder(db, hp, 4);
            db.SaveChanges();
            Assert.Equal(hp, wo.MakeHousePartId); Assert.Equal(4, wo.MakeQty); Assert.False(wo.MakeReceived);
        }
        Assert.Equal(4, Stock(null, hp).OnOrder);
        // completing: components out, finished parts in, all at once
        AppDbContext.Batch(() =>
        {
            InventoryTransactionService.IssueOrBackorder(steel, null, 8, null, "WO", "");
            InventoryTransactionService.Post(null, hp, "Receipt", 4, "WO", "Made in-house", "MAIN", 10);
            using var db = Db(); db.WorkOrders.Single().MakeReceived = true; db.WorkOrders.Single().Status = "Completed"; db.SaveChanges();
        });
        Assert.Equal(2, Stock(steel).OnHand);
        Assert.Equal(4, Stock(null, hp).OnHand);
        Assert.Equal(0, Stock(null, hp).OnOrder);
    }

    [Fact, Trait("MSM", "MSM-072"), Trait("MSM", "MSM-073")]
    public void RFQs_and_RFIs()
    {
        using (var db = Db())
        {
            var rfq = new Rfq { Number = 2612001, Subject = "Laser cut plates" };
            rfq.Items.Add(new RfqItem { Description = "Plate", Qty = 10 });
            rfq.Vendors.Add(new RfqVendor { Name = "Cutter A", Quote = 950 });
            rfq.Vendors.Add(new RfqVendor { Name = "Cutter B", Quote = 875.50m });
            rfq.Vendors.Add(new RfqVendor { Name = "No reply", Quote = 0 });
            db.Rfqs.Add(rfq);
            db.Rfis.Add(new Rfi { Number = 2612001, Subject = "Wall?", Status = "Open" });
            db.SaveChanges();
        }
        using (var db = Db())
        {
            var rfq = db.Rfqs.Include(r => r.Vendors).Single();
            var quoted = rfq.Vendors.Where(v => v.Quote > 0).OrderBy(v => v.Quote).ToList();
            Assert.Equal("Cutter B", quoted.First().Name);
            var rfi = db.Rfis.Single(); rfi.Response = "4 inches"; rfi.Status = "Answered"; rfi.ResponseDate = DateTime.Today; db.SaveChanges();
            rfi.Status = "Closed"; db.SaveChanges();
            Assert.Contains(db.ActivityLog, a => a.Text.Contains("status Answered -> Closed"));
            Assert.Equal(new[] { 2612001 }, db.UsedNumbers("Rfq").ToArray());
        }
    }
}
