using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using UglyToad.PdfPig;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Change orders, stages, retainage: what the contract is, what's billed, and what's left.</summary>
public class ContractBillingTests : TestDb
{
    private static int AddProject(decimal contract, params (string Name, decimal Amount)[] stages)
    {
        using var db = Db();
        var p = new Project { Number = 2612000 + db.Projects.Count() + 1, Name = "Mexican Art", ContractValue = contract, SheetContingency = 5, SheetMarkup = 20 };
        int n = 0;
        foreach (var s in stages) p.BillingLines.Add(new ProjectBillingLine { SortOrder = n++, Description = s.Name, Amount = s.Amount });
        db.Projects.Add(p); db.SaveChanges();
        return p.Id;
    }

    private static int AddChange(int pid, decimal price, bool approve = true, decimal cost = 0, string title = "Extra frame")
    {
        int id;
        using (var db = Db())
        {
            var c = new ChangeOrder { ProjectId = pid, Number = db.UsedChangeOrderNumbers(pid).DefaultIfEmpty(0).Max() + 1, Title = title };
            c.Items.Add(new ChangeOrderItem { Description = title, UnitPrice = price, UnitCost = cost, Category = "Labor" });
            db.ChangeOrders.Add(c); db.SaveChanges(); id = c.Id;
        }
        if (approve) Assert.Null(ChangeOrderRules.Approve(id, "Pat Lee", DateTime.Today, "Email", "", "tester"));
        return id;
    }

    private static ProjectBilling Look(int pid) { using var db = Db(); return ProjectBilling.Build(db, pid); }
    private static ProjectBillingViewModel Tab(int pid, decimal contract) => new(pid, () => contract);

    /// <summary>What the Create invoice button does, without the windows.</summary>
    private static int Bill(int pid, ProjectBillingViewModel t)
    {
        using var db = Db();
        var inv = new Document { Type = DocType.Invoice, Number = DocNumbers.Next(db.UsedNumbers(DocType.Invoice)), CustomerName = "Museum", ProjectId = pid };
        ProjectBilling.CopyTax(db, inv);
        ProjectBilling.Build(db, pid).Fill(inv, t.Amounts(), t.RetainagePct, t.Release);
        db.Documents.Add(inv); db.SaveChanges();
        t.ClearBill(); t.Refresh(pid);
        return inv.Id;
    }

    private static Document Doc(int id) { using var db = Db(); return db.Documents.Include(d => d.Items).Include(d => d.Payments).Single(d => d.Id == id); }

    [Fact]
    public void Only_approved_change_orders_are_in_the_contract()
    {
        var pid = AddProject(10000);
        AddChange(pid, 1500); AddChange(pid, -400, title: "Drop the door"); var waiting = AddChange(pid, 700, approve: false);
        var b = Look(pid);
        Assert.Equal((10000m, 1100m, 11100m, 700m), (b.Original, b.Changes, b.Contract, b.Pending));
        Assert.Null(ChangeOrderRules.Decline(waiting, "tester"));
        Assert.Equal(0, Look(pid).Pending);
        Assert.Equal(new[] { 1, 2, 3 }, b.ChangeOrders.Select(c => c.Number));
        Assert.Equal(1, Db().ChangeOrders.Count(c => c.Number == 1));
        AddChange(AddProject(5), 1);
        Assert.Equal(2, Db().ChangeOrders.Count(c => c.Number == 1));   // each project counts its own
    }

    [Fact]
    public void Stages_are_billed_bit_by_bit_down_to_nothing_left()
    {
        var pid = AddProject(10000, ("Deposit", 3000), ("Fabrication", 5000));
        var co = AddChange(pid, 1000);
        var t = Tab(pid, 10000);
        Assert.Equal(new[] { "Deposit", "Fabrication", "Rest of the contract", "CO-1 Extra frame" }, t.Rows.Select(r => r.Label));
        Assert.Equal(new[] { 3000m, 5000m, 2000m, 1000m }, t.Rows.Select(r => r.Value));

        t.Rows[0].UpToText = "100%"; t.Rows[1].UpToText = "33.33";
        Assert.Equal(1666.5m, t.Rows[1].BillNow);
        var first = Bill(pid, t);
        Assert.Equal(new[] { "Deposit", "Fabrication - 33.33% of $5,000.00" }, Doc(first).Items.Select(i => i.Description));
        Assert.Equal((4666.5m, 6333.5m), (t.Billed, t.Left));

        t.Rows[1].UpToText = "50";
        Assert.Equal(833.5m, t.Rows[1].BillNow);
        Bill(pid, t);
        Assert.Equal(2500m, t.Rows[1].Billed);

        t.BillEverything();
        var last = Bill(pid, t);
        Assert.Equal((11000m, 0m), (t.Billed, t.Left));
        Assert.Equal(co, Doc(last).Items.Single(i => i.ChangeOrderId != null).ChangeOrderId);
        Assert.All(t.Rows, r => Assert.Equal(0, r.LeftAfter));

        // The invoices are the record: deleting one puts its amounts back, and restoring it takes them off again.
        using (var db = Db()) { db.Documents.Remove(db.Documents.Find(first)!); db.SaveChanges(); }
        Assert.Equal(4666.5m, Look(pid).Left);
        Assert.Null(AppDbContext.RestoreFromTrash(Db().Trash.Single().Id));
        Assert.Equal(0, Look(pid).Left);
        Assert.Equal(3000m, Look(pid).Rows.Single(r => r.Label == "Deposit").Billed);
    }

    [Fact]
    public void Retainage_is_held_back_and_billed_at_the_end_without_changing_whats_left()
    {
        var pid = AddProject(10000);
        var t = Tab(pid, 10000); t.RetainagePct = 10;
        t.Rows.Single().BillNowText = "60%";
        Assert.Contains("$6,000.00 - $600.00 held back = $5,400.00", t.BillText);
        var first = Doc(Bill(pid, t));
        Assert.Equal(5400m, first.Subtotal);
        Assert.Equal((6000m, 4000m, 600m), (t.Billed, t.Left, t.Held));
        t.BillEverything();
        Assert.True(t.Release);
        Assert.Equal(4600m, Doc(Bill(pid, t)).Subtotal);
        Assert.Equal((10000m, 0m, 0m), (t.Billed, t.Left, t.Held));
        Assert.Equal(10000m, Db().Documents.Include(d => d.Items).ToList().Sum(d => d.Subtotal));
        t.Release = true;   // nothing held any more
        t.Refresh(pid);
        Assert.False(t.Release);
    }

    [Fact]
    public void Older_project_invoices_count_against_the_rest_of_the_contract_and_tax_follows()
    {
        var pid = AddProject(10000);
        AddDoc(DocType.Invoice, 2612001, rate: 4000, projectId: pid, taxRate: 8.75m);
        var b = Look(pid);
        Assert.Equal((4000m, 6000m), (b.Billed, b.Left));
        Assert.Equal("Contract", b.Rows.Single().Label);
        var t = Tab(pid, 10000);
        t.BillEverything();
        var d = Doc(Bill(pid, t));
        Assert.Equal((6000m, 8.75m, 525m), (d.Subtotal, d.TaxRate, d.Tax));
        Assert.Equal("Contract - 100% of $10,000.00, less $4,000.00 billed before", d.Items.Single().Description);
    }

    [Fact]
    public void Typing_a_share_a_bad_number_or_too_much()
    {
        var pid = AddProject(10000);
        var t = Tab(pid, 10000);
        t.AddStage(); t.Rows[0].ValueText = "30%";
        Assert.Equal((3000m, 7000m), (t.Rows[0].Value, t.Rows[1].Value));
        t.Rows[0].ValueText = "$10,000.00";
        Assert.Single(t.Rows);   // nothing outside the stage any more
        Assert.Throws<FormatException>(() => t.Rows[0].BillNowText = "abc");
        t.Rows[0].BillNowText = "10,000.01"; Assert.True(t.Rows[0].Over);
        t.Rows[0].BillNowText = ""; Assert.False(t.Rows[0].Over);
        Assert.Equal("", t.Warning);
        t.Rows[0].ValueText = "10500";
        Assert.Contains("$500.00 more", t.Warning);
    }

    [Fact]
    public void Stages_keep_their_place_when_the_project_is_saved_and_billed_ones_cant_be_removed()
    {
        var pid = AddProject(1000);
        var t = Tab(pid, 1000);
        void Save() { using var db = Db(); var p = db.Projects.Include(x => x.BillingLines).Single(x => x.Id == pid); var done = t.SaveTo(p); db.SaveChanges(); done(); }
        t.AddStage(); t.Rows[0].Label = "Deposit"; t.Rows[0].Value = 400; t.Rows[0].BillNow = 400;
        t.AddStage(); t.Rows[1].Value = 100;
        Save(); Bill(pid, t);
        var id = t.Rows[0].StageId;
        t.Rows[0].Label = "Down payment"; Save(); t.Refresh(pid);
        Assert.Equal((id, 400m), (t.Rows[0].StageId, t.Rows[0].Billed));
        Assert.NotNull(t.RemoveStage(t.Rows[0]));
        Assert.Null(t.RemoveStage(t.Rows[1])); Save();
        Assert.Equal("Down payment", Db().ProjectBillingLines.Single().Description);
        Assert.Equal(400m, Tab(pid, 1000).Rows[0].Billed);
    }

    [Fact]
    public void Approval_is_kept_locked_and_logged_until_undone()
    {
        var pid = AddProject(1000);
        var vm = new ChangeOrderEditViewModel(null, pid) { Title = "Glass" };
        Assert.Equal(26m, vm.MarkupPct);    // 5% contingency and 20% markup
        vm.AddLine(); vm.Lines[0].Description = "Pane"; vm.Lines[0].Qty = 2; vm.Lines[0].UnitCost = 100;
        Assert.Equal(252m, vm.Price);
        vm.Lines[0].UnitPrice = 130;
        Assert.Equal("Enter who approved it for the customer.", vm.Approve());
        vm.ApprovedBy = "Pat"; vm.ApprovalReference = "PO 77";
        Assert.Null(vm.Approve());
        Assert.False(vm.IsEditable);
        Assert.Contains("$1,260.00", vm.ContractText);
        vm = new ChangeOrderEditViewModel(vm.Id);
        Assert.Equal((260m, "Pat", "PO 77"), (vm.Price, vm.ApprovedBy, vm.ApprovalReference));   // the typed price stays
        Assert.Contains(Db().ActivityLog.Select(a => a.Text), x => x.Contains("CO-1") && x.Contains("Draft -> Approved"));
        Assert.Contains("undo the approval", ChangeOrderRules.Delete(vm.Id));

        var t = Tab(pid, 1000); t.BillEverything(); var inv = Bill(pid, t);
        Assert.Contains("already billed on invoice", vm.Reopen());
        using (var db = Db()) { db.Documents.Remove(db.Documents.Find(inv)!); db.SaveChanges(); }
        Assert.Null(vm.Reopen());
        Assert.Equal((0m, 260m), (Look(pid).Changes, Look(pid).Pending));
        Assert.Null(ChangeOrderRules.Delete(vm.Id));
        Assert.Equal(2, new ChangeOrderEditViewModel(null, pid).Number);   // a deleted one's number isn't used again
        Assert.Null(AppDbContext.RestoreFromTrash(Db().Trash.Single(x => x.Kind == "ChangeOrder").Id));
        Assert.Equal(260m, Look(pid).Pending);
    }

    [Fact]
    public void An_editor_opened_before_the_approval_cant_overwrite_it()
    {
        var pid = AddProject(1000);
        var id = AddChange(pid, 100, approve: false);
        var stale = new ChangeOrderEditViewModel(id);
        Assert.Null(ChangeOrderRules.Approve(id, "Pat", DateTime.Today, "Email", "", "x"));
        stale.Lines[0].UnitPrice = 9999;
        Assert.False(stale.Save(out var why)); Assert.Contains("approved this change order", why);
        Assert.Equal(100m, Look(pid).Changes);
    }

    [Fact]
    public void A_deleted_project_comes_back_with_its_stages_and_change_orders()
    {
        var pid = AddProject(1000, ("Deposit", 300));
        AddChange(pid, 250);
        using (var db = Db()) { db.Projects.Remove(db.Projects.Find(pid)!); db.SaveChanges(); }
        Assert.Empty(Db().ChangeOrders); Assert.Empty(Db().Set<ChangeOrderItem>());
        Assert.Null(AppDbContext.RestoreFromTrash(Db().Trash.Single(t => t.Kind == "Project").Id));
        var b = Look(pid);
        Assert.Equal((1250m, 3), (b.Contract, b.Rows.Count));
    }

    [Fact]
    public void Approved_cost_goes_in_the_projects_forecast()
    {
        var pid = AddProject(1000);
        AddChange(pid, 250, cost: 200); AddChange(pid, 90, approve: false, cost: 80);
        var labor = ProjectFinance.Build(pid).Compare(new[] { new ProjectSheetLine { Category = "Labor", Qty = 1, UnitCost = 500 } }).Single(r => r.Category == "Labor");
        Assert.Equal(700m, labor.Estimated);
    }

    private static string Text(string pdf) { using var d = PdfDocument.Open(pdf); return string.Join(" ", d.GetPages().SelectMany(p => p.GetWords()).Select(w => w.Text)); }

    [Fact]
    public void Printouts_show_the_contract_and_not_the_cost()
    {
        var pid = AddProject(10000, ("Deposit", 3000), ("Fabrication", 5000));
        AddChange(pid, 1500, cost: 1234.56m); var second = AddChange(pid, 500, approve: false, title: "Rush");
        var co = ChangeOrderPdfBuilder.Generate(second); var txt = Text(co);
        Assert.Contains("$11,500.00", txt); Assert.Contains("$12,000.00", txt); Assert.Contains("Change Orders", co);
        var firstText = Text(ChangeOrderPdfBuilder.Generate(Db().ChangeOrders.First(c => c.Number == 1).Id));
        Assert.DoesNotContain("1,234.56", firstText); Assert.Contains("Pat Lee", firstText);

        var t = Tab(pid, 10000); t.RetainagePct = 10; t.Rows[0].UpToText = "100"; Bill(pid, t);
        t.Rows[1].UpToText = "60"; t.Rows[3].UpToText = "100"; var id = Bill(pid, t);
        var pdf = DocumentPdfBuilder.Generate(Doc(id), new Company { Name = "Shop" }); txt = Text(pdf);
        Assert.Contains("Contract summary", txt); Assert.Contains("contract now $11,500.00", txt);
        Assert.Contains("$4,050.00", txt);                                        // 3,000 + 1,500 less 10%
        Assert.Contains("Total $11,500.00 $3,000.00 $4,500.00 65.2% $4,000.00", txt);
        Assert.Contains("held back after this invoice: $750.00", txt);
        if (Environment.GetEnvironmentVariable("KEEP_PDFS") is { Length: > 0 } dir) { File.Copy(pdf, Path.Combine(dir, "invoice.pdf"), true); File.Copy(co, Path.Combine(dir, "co.pdf"), true); }
    }

    [Fact]
    public void Upgrade_keeps_every_invoice_line_and_gives_pricing_roles_the_page()
    {
        using var db = Db();
        var steps = db.Database.GetMigrations().ToList();
        db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>().Migrate(steps[steps.FindIndex(m => m.EndsWith("ChangeOrdersAndProgressBilling")) - 1]);
        db.Database.ExecuteSqlRaw("INSERT INTO AppRoles (Name, Pages, Notes) VALUES ('Sales', 'clients,estimates', ''), ('Shop', 'timeclock,timeestimates', '')");
        var cols = db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Documents') WHERE \"notnull\" = 1 AND name <> 'Id'").ToList();
        db.Database.ExecuteSqlRaw($"INSERT INTO Documents (Id, {string.Join(",", cols.Select(c => $"\"{c}\""))}) VALUES (7, {string.Join(",", cols.Select(c => c == "Type" ? "'Invoice'" : c == "Date" ? "'2026-12-01'" : "0"))})");
        db.Database.ExecuteSqlRaw("INSERT INTO DocItems (DocumentId, Category, Description, Qty, Rate) VALUES (7,'Material','Tube','3','12.5'), (7,'Material','Bar','1','0.99')");
        db.Database.Migrate();
        Assert.Equal(new[] { 37.5m, 0.99m }, db.DocItems.OrderBy(i => i.Id).ToList().Select(i => i.Amount));
        Assert.Contains("changeorders", db.AppRoles.Single(r => r.Name == "Sales").Pages);
        Assert.DoesNotContain("changeorders", db.AppRoles.Single(r => r.Name == "Shop").Pages);
        Assert.Empty(DatabaseHealth.Check());
    }

    [Fact]
    public void Search_finds_a_change_order_by_number_or_title()
    {
        AddChange(AddProject(1), 5, title: "Bronze trim");
        Assert.Single(SearchService.Find("bronze"), h => h.Kind == "Change Order");
        Assert.Single(SearchService.Find("CO-1"), h => h.Kind == "Change Order");
    }
}
