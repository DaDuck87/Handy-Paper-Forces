using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Estimates, invoices, payments, credit, recurring invoices, tax, rounding, reports, payroll.</summary>
public class MoneyTests : TestDb
{
    private static Document Doc(DocType t, decimal taxRate, params (decimal Qty, decimal Rate)[] lines)
    {
        var d = new Document { Type = t, TaxRate = taxRate };
        foreach (var (q, r) in lines) d.Items.Add(new DocItem { Description = "x", Qty = q, Rate = r });
        return d;
    }

    [Fact, Trait("MSM", "MSM-040"), Trait("MSM", "MSM-098")]
    public void Estimate_math_with_fractional_quantities_and_tax()
    {
        var e = Doc(DocType.Estimate, 8.625m, (2.5m, 85m), (0.333m, 120m), (12, 4.99m));
        Assert.Equal(212.50m + 39.96m + 59.88m, e.Subtotal);
        Assert.Equal(Math.Round(e.Subtotal * 0.08625m, 2, MidpointRounding.AwayFromZero), e.Tax);   // tax rounded once, to the cent
        Assert.Equal(e.Subtotal + e.Tax, e.Total);
        e.DepositPct = 33.333m;
        Assert.Equal(Math.Round(e.Total * 0.33333m, 2, MidpointRounding.AwayFromZero), e.DepositAmount);
    }

    [Fact, Trait("MSM", "MSM-098")]
    public void Large_values_keep_every_cent()
    {
        var d = Doc(DocType.Invoice, 0, (1000, 123456.78m), (0.01m, 0.01m));
        Assert.Equal(123456780.0001m, d.Subtotal);
        var big = Doc(DocType.Invoice, 7m, (1, 9_999_999.99m));
        Assert.Equal(700_000.00m, big.Tax);
        Assert.Equal(10_699_999.99m, big.Total);
    }

    [Theory, Trait("MSM", "MSM-096")]
    [InlineData(0, 100, 0, 100)]
    [InlineData(8.625, 100, 8.63, 108.63)]   // exactly half a cent rounds UP, as sales tax does (was 8.62 before v0.24)
    [InlineData(6.5, 19.99, 1.30, 21.29)]
    [InlineData(5, 0.10, 0.01, 0.11)]       // 0.005 -> 0.01, not 0.00
    public void Tax_options(double rate, double amount, double tax, double total)
    {
        var d = Doc(DocType.Invoice, (decimal)rate, (1, (decimal)amount));
        Assert.Equal((decimal)tax, d.Tax);
        Assert.Equal((decimal)total, d.Total);
    }

    [Fact, Trait("MSM", "MSM-041")]
    public void Editing_lines_recalculates_totals_and_balance()
    {
        var inv = AddDoc(DocType.Invoice, 2612001, rate: 100, qty: 2, taxRate: 5, payments: new[] { 50m });
        using (var db = Db())
        {
            var d = db.Documents.Include(x => x.Items).Include(x => x.Payments).Single();
            Assert.Equal(210m, d.Total); Assert.Equal(160m, d.Balance);
            d.Items.Single().Qty = 3; d.Items.Add(new DocItem { Description = "extra", Qty = 1, Rate = 10 });
            d.CustomerName = "Changed"; d.Due = new DateTime(2027, 1, 15);
            db.SaveChanges();
        }
        using (var db = Db())
        {
            var d = db.Documents.Include(x => x.Items).Include(x => x.Payments).Single();
            Assert.Equal(325.50m, d.Total); Assert.Equal(275.50m, d.Balance);
            Assert.Equal("Changed", d.CustomerName); Assert.Equal(new DateTime(2027, 1, 15), d.EffectiveDue);
        }
    }

    [Fact, Trait("MSM", "MSM-043")]
    public void Estimate_converts_to_invoice_and_work_order_without_losing_or_doubling_lines()
    {
        int estId;
        using (var db = Db())
        {
            var est = new Document { Type = DocType.Estimate, Number = 2612007, CustomerName = "NWD", Job = "Cabinets", TaxRate = 8.625m };
            est.Items.Add(new DocItem { Category = "Labor / Service", Description = "Install", Qty = 8, Rate = 85 });
            est.Items.Add(new DocItem { Category = "Material", Description = "Steel", Qty = 4, Rate = 120 });
            est.Items.Add(new DocItem { Category = "Labor / Service", Description = "Design", Qty = 2, Rate = 95 });
            db.Documents.Add(est); db.SaveChanges(); estId = est.Id;
        }
        using (var db = Db())
        {
            var est = db.Documents.Include(d => d.Items).Single(d => d.Id == estId);
            var inv = DocumentConversion.ToInvoice(db, est);
            db.Documents.Add(inv); db.SaveChanges();
            Assert.Equal(3, inv.Items.Count);
            Assert.Equal(est.Total, inv.Total);
            Assert.Equal(estId, inv.SourceEstimateId);
            Assert.Equal("NWD", inv.CustomerName);
            var wo = DocumentConversion.ToWorkOrder(db, est);
            Assert.Equal(2, wo.Tasks.Count);                   // labor lines become tasks
            Assert.Contains("4 × Steel", wo.Materials);         // material lines become the materials list
            Assert.Equal(estId, wo.SourceEstimateId);
        }
        using (var db = Db())
        {
            Assert.Equal(6, db.DocItems.Count());              // 3 on the estimate + 3 on the invoice, nothing extra
            var inv2 = DocumentConversion.ToInvoice(db, db.Documents.Include(d => d.Items).Single(d => d.Id == estId));
            Assert.NotEqual(db.Documents.Single(d => d.Type == DocType.Invoice).Number, inv2.Number); // a second convert gets a new number
        }
    }

    [Fact, Trait("MSM", "MSM-044")]
    public void Invoice_due_dates_and_overdue()
    {
        var d = Doc(DocType.Invoice, 0, (1, 100)); d.Date = new DateTime(2026, 12, 1);
        Assert.Equal(new DateTime(2026, 12, 31), d.EffectiveDue);          // no due date: 30 days
        d.Due = new DateTime(2026, 12, 15);
        Assert.Equal(new DateTime(2026, 12, 15), d.EffectiveDue);
        d.Date = DateTime.Today.AddDays(-40); d.Due = null;
        Assert.True(d.IsOverdue);
        d.Payments.Add(new Payment { Amount = 100 });
        Assert.False(d.IsOverdue);
    }

    [Fact, Trait("MSM", "MSM-047")]
    public void Partial_multiple_and_over_payments()
    {
        var d = Doc(DocType.Invoice, 0, (1, 500));
        d.Payments.Add(new Payment { Amount = 100 }); Assert.Equal(400, d.Balance);
        d.Payments.Add(new Payment { Amount = 150.25m }); Assert.Equal(249.75m, d.Balance);
        d.Payments.Add(new Payment { Amount = 300 }); Assert.Equal(0, d.Balance);   // never below zero
        Assert.Equal(550.25m, d.AmountPaid);
        // the extra becomes client credit, usable once
        int cid; using (var db = Db()) { var c = new Client { Company = "Credit Co" }; db.Clients.Add(c); db.SaveChanges(); cid = c.Id; }
        AddDoc(DocType.Invoice, 2612001, "Credit Co", rate: 500, clientId: cid, payments: new[] { 550.25m });
        var second = AddDoc(DocType.Invoice, 2612002, "Credit Co", rate: 80, clientId: cid);
        Assert.Equal(50.25m, CreditService.Available(cid, "Credit Co", second.Id));
        using (var db = Db()) { db.Payments.Add(new Payment { DocumentId = second.Id, Amount = 50.25m, Method = CreditService.Method }); db.SaveChanges(); }
        Assert.Equal(0, CreditService.Available(cid, "Credit Co", null));
    }

    [Fact, Trait("MSM", "MSM-048")]
    public void Removing_or_changing_a_payment_puts_every_total_back()
    {
        var inv = AddDoc(DocType.Invoice, 2612001, rate: 300, date: new DateTime(2026, 11, 3), payments: new[] { 100m, 200m });
        Assert.Equal(300, FinanceData.Load().PaymentsReceived(2026, 11));
        Assert.Equal(0, FinanceData.Load().OutstandingReceivables);
        using (var db = Db()) { var p = db.Payments.OrderBy(x => x.Id).First(); db.Payments.Remove(p); db.SaveChanges(); }
        Assert.Equal(200, FinanceData.Load().PaymentsReceived(2026, 11));
        Assert.Equal(100, FinanceData.Load().OutstandingReceivables);
        using (var db = Db()) { db.Payments.Single().Amount = 50; db.SaveChanges(); }
        var f = FinanceData.Load();
        Assert.Equal(250, f.OutstandingReceivables);
        Assert.Single(ARAgingService.Build(DateTime.Today).Rows);
    }

    [Theory, Trait("MSM", "MSM-049")]
    [InlineData("Weekly", "2026-01-31", "2026-02-07")]
    [InlineData("Monthly", "2026-01-31", "2026-02-28")]
    [InlineData("Every 2 months", "2026-12-31", "2027-02-28")]
    [InlineData("Quarterly", "2026-11-30", "2027-02-28")]
    [InlineData("Every 6 months", "2026-08-31", "2027-02-28")]
    [InlineData("Yearly", "2028-02-29", "2029-02-28")]
    public void Recurring_frequencies(string freq, string from, string next)
        => Assert.Equal(DateTime.Parse(next), RecurringInvoiceService.Advance(DateTime.Parse(from), freq));

    [Fact, Trait("MSM", "MSM-049"), Trait("MSM", "MSM-050")]
    public void Missed_recurring_dates_each_get_one_invoice_and_running_again_makes_none()
    {
        int tid;
        using (var db = Db())
        {
            var t = new Document { Type = DocType.Invoice, Number = 2601001, CustomerName = "Monthly Co", Date = DateTime.Today.AddMonths(-3),
                Due = DateTime.Today.AddMonths(-3).AddDays(15), IsRecurring = true, RecurrenceFrequency = "Monthly", NextRunDate = DateTime.Today.AddMonths(-2), TaxRate = 5 };
            t.Items.Add(new DocItem { Description = "Retainer", Qty = 1, Rate = 1000 });
            db.Documents.Add(t); db.SaveChanges(); tid = t.Id;
        }
        Assert.Equal(3, RecurringInvoiceService.GenerateDueInvoices());   // -2, -1 and this month: the program was closed on those days
        Assert.Equal(0, RecurringInvoiceService.GenerateDueInvoices());   // a second run (or second PC) makes none
        using var db2 = Db();
        var copies = db2.Documents.Include(d => d.Items).Where(d => d.RecurrenceSourceId == tid).OrderBy(d => d.Date).ToList();
        Assert.Equal(3, copies.Count);
        Assert.All(copies, c => { Assert.Equal(1050m, c.Total); Assert.Equal("Draft", c.Status); Assert.False(c.IsRecurring); Assert.Equal(15, (c.Due!.Value - c.Date).Days); });
        Assert.Equal(3, copies.Select(c => c.Number).Distinct().Count());
        Assert.True(db2.Documents.Single(d => d.Id == tid).NextRunDate > DateTime.Today);
        // stopping: no longer recurring -> nothing more
        var tpl = db2.Documents.Single(d => d.Id == tid); tpl.IsRecurring = false; tpl.NextRunDate = DateTime.Today.AddDays(-1); db2.SaveChanges();
        Assert.Equal(0, RecurringInvoiceService.GenerateDueInvoices());
    }

    [Fact, Trait("MSM", "MSM-053")]
    public void Statement_lists_open_invoices_and_the_right_total()
    {
        int cid; using (var db = Db()) { var c = new Client { Company = "Statement Co", Contact = "Ann" }; db.Clients.Add(c); db.SaveChanges(); cid = c.Id; }
        AddDoc(DocType.Invoice, 2612001, "Statement Co", rate: 1000, clientId: cid, payments: new[] { 1000m });
        AddDoc(DocType.Invoice, 2612002, "Statement Co", rate: 400, clientId: cid, payments: new[] { 150m });
        AddDoc(DocType.Invoice, 2612003, "Statement Co", rate: 99.99m, clientId: cid);
        using var db2 = Db();
        var open = db2.Documents.Include(d => d.Items).Include(d => d.Payments).Where(d => d.ClientId == cid && d.Type == DocType.Invoice).ToList().Where(d => d.Balance > 0).ToList();
        var text = StatementPdfBuilder.Text(db2.Clients.Find(cid)!, open, db2.Companies.Find(1)!);
        Assert.DoesNotContain("2612001", text);
        Assert.Contains("Invoice 2612002", text); Assert.Contains("$250.00", text);
        Assert.Contains("Total due: $349.99", text);
        Assert.True(File.Exists(StatementPdfBuilder.Generate(db2.Clients.Find(cid)!, open, db2.Companies.Find(1)!)));
    }

    [Fact, Trait("MSM", "MSM-091"), Trait("MSM", "MSM-105")]
    public void Monthly_overview_matches_the_records_it_comes_from()
    {
        AddDoc(DocType.Invoice, 2611001, rate: 1000, taxRate: 8, date: new DateTime(2026, 11, 10), payments: new[] { 540m });
        AddDoc(DocType.Invoice, 2612001, rate: 500, date: new DateTime(2026, 12, 1));
        AddDoc(DocType.Estimate, 2612001, rate: 99999, date: new DateTime(2026, 12, 1)); // estimates never count
        using (var db = Db())
        {
            db.Expenses.Add(new Expense { Date = new DateTime(2026, 11, 2), Amount = 120.40m, Description = "Steel" });
            db.Expenses.Add(new Expense { Date = new DateTime(2026, 12, 2), Amount = 10, Description = "Gas" });
            var emp = new Employee { Name = "Tim" }; db.Employees.Add(emp); db.SaveChanges();
            var run = new PayrollRun { RunDate = new DateTime(2026, 11, 30), Status = "Finalized" };
            run.Items.Add(new PayrollRunItem { EmployeeId = emp.Id, EmployeeName = "Tim", HourlyRate = 25, RegularHours = 40, OvertimeHours = 2 });
            db.PayrollRuns.Add(run);
            db.SaveChanges();
        }
        var f = FinanceData.Load();
        Assert.Equal(1080m, f.Invoiced(2026, 11));
        Assert.Equal(540m, f.PaymentsReceived(2026, 11));
        Assert.Equal(120.40m, f.ExpensesIn(2026, 11));
        Assert.Equal(1075m, f.Payroll(2026, 11));
        Assert.Equal(540m - 120.40m - 1075m, f.NetCash(2026, 11));
        Assert.Equal(80m, f.TaxInvoiced(2026, 11));
        Assert.Equal(40m, f.TaxCollected(2026, 11));            // half paid -> half the tax collected
        Assert.Equal(540m + 500m, f.OutstandingReceivables);
    }

    [Theory, Trait("MSM", "MSM-093")]
    [InlineData(0, "Current")]
    [InlineData(1, "1-30 days")]
    [InlineData(30, "1-30 days")]
    [InlineData(31, "31-60 days")]
    [InlineData(60, "31-60 days")]
    [InlineData(61, "61-90 days")]
    [InlineData(90, "61-90 days")]
    [InlineData(91, "90+ days")]
    public void AR_aging_boundaries(int daysOverdue, string bucket)
    {
        var today = new DateTime(2026, 12, 20);
        AddDoc(DocType.Invoice, 2612001, rate: 300, date: today.AddDays(-daysOverdue - 10), due: today.AddDays(-daysOverdue), payments: new[] { 100m });
        var (rows, buckets) = ARAgingService.Build(today);
        Assert.Equal(bucket, rows.Single().Bucket);
        Assert.Equal(200m, buckets.Single(b => b.Label == bucket).Total);   // the partial payment is taken off
        Assert.Equal(200m, buckets.Sum(b => b.Total));
    }

    [Fact, Trait("MSM", "MSM-094"), Trait("MSM", "MSM-106")]
    public void Year_end_and_leap_day_dates_land_in_the_right_period()
    {
        AddDoc(DocType.Invoice, 2512001, rate: 100, date: new DateTime(2025, 12, 31, 23, 59, 0), payments: new[] { 100m });
        AddDoc(DocType.Invoice, 2601001, rate: 200, date: new DateTime(2026, 1, 1), payments: new[] { 200m });
        AddDoc(DocType.Invoice, 2802001, rate: 300, date: new DateTime(2028, 2, 29));
        var f = FinanceData.Load();
        Assert.Equal(100m, f.Invoiced(2025, 12)); Assert.Equal(200m, f.Invoiced(2026, 1));
        Assert.Equal(300m, f.Invoiced(2028, 2)); Assert.Equal(0m, f.Invoiced(2028, 3));
        var r2025 = ReportService.Build(2025); var r2026 = ReportService.Build(2026);
        Assert.NotEmpty(r2025); Assert.NotEmpty(r2026);
        Assert.Equal(new[] { (2026, 7), (2026, 8), (2026, 9), (2026, 10), (2026, 11), (2026, 12) }, FinanceData.LastMonths(2026, 12).ToArray());
        Assert.Contains((2025, 12), FinanceData.LastMonths(2026, 1));
    }

    [Theory, Trait("MSM", "MSM-095")]
    [InlineData(2025, 599.99, false)]
    [InlineData(2025, 600.00, true)]
    [InlineData(2026, 1999.99, false)]
    [InlineData(2026, 2000.00, true)]
    public void Form_1099_threshold(int year, double paid, bool listed)
    {
        using (var db = Db())
        {
            var v = new Vendor { Name = "Sub Welding", Is1099Subcontractor = true, TaxId = "12-3456789" }; db.Vendors.Add(v);
            var notSub = new Vendor { Name = "Big Box Store" }; db.Vendors.Add(notSub); db.SaveChanges();
            db.Expenses.Add(new Expense { VendorId = v.Id, Date = new DateTime(year, 6, 1), Amount = (decimal)paid - 0.01m });
            db.Expenses.Add(new Expense { VendorId = v.Id, Date = new DateTime(year, 12, 31), Amount = 0.01m });
            db.Expenses.Add(new Expense { VendorId = v.Id, Date = new DateTime(year + 1, 1, 1), Amount = 5000 });   // next year: not counted
            db.Expenses.Add(new Expense { VendorId = notSub.Id, Date = new DateTime(year, 6, 1), Amount = 9000 });
            db.SaveChanges();
        }
        var vm = new Report1099ViewModel { SelectedYear = year };
        vm.Reload();
        Assert.Equal(listed, vm.Rows.Any(r => r.VendorName == "Sub Welding"));
        Assert.DoesNotContain(vm.Rows, r => r.VendorName == "Big Box Store");
        if (listed) Assert.Equal((decimal)paid, vm.Rows.Single().TotalPaid);
    }

    [Fact, Trait("MSM", "MSM-097")]
    public void Tax_set_aside_uses_the_company_percentage()
    {
        using (var db = Db()) { db.Companies.Find(1)!.TaxSetAsidePct = 30; db.SaveChanges(); }
        AddDoc(DocType.Invoice, 2603001, rate: 1000.01m, date: new DateTime(2026, 3, 1), payments: new[] { 1000.01m });
        var r = ReportService.Build(2026);
        var text = string.Join("\n", r.SelectMany(x => x.Rows).Select(row => string.Join("|", row)));
        Assert.Contains("300", text);   // 30% of the year's net
    }

    [Fact, Trait("MSM", "MSM-099"), Trait("MSM", "MSM-100")]
    public void Payroll_hourly_overtime_salary_mileage_and_withholding()
    {
        var hourly = new PayrollRunItem { HourlyRate = 25.50m, RegularHours = 40, OvertimeHours = 3.5m, MileageReimbursement = 33.50m, WithholdingPct = 12.5m };
        Assert.Equal(25.50m * 40 + 25.50m * 1.5m * 3.5m + 33.50m, hourly.GrossPay);
        Assert.Equal(Math.Round(hourly.GrossPay * 0.125m, 2, MidpointRounding.AwayFromZero), hourly.Withheld);
        Assert.Equal(hourly.GrossPay - hourly.Withheld, hourly.NetPay);
        var salary = new PayrollRunItem { FlatPay = 2307.69m, WithholdingPct = 15 };
        Assert.Equal(2307.69m, salary.GrossPay);
        Assert.Equal(346.15m, salary.Withheld);   // 346.1535 -> cents
        var vm = new PayrollRunItemEditViewModel { HourlyRate = 20, RegularHours = 10, OvertimeHours = 1, WithholdingPct = 10 };
        Assert.Equal(230m, vm.GrossPay); Assert.Equal(207m, vm.NetPay);
    }

    [Fact, Trait("MSM", "MSM-090")]
    public void Mileage_reimbursement()
    {
        Assert.Equal(31.15m, new MileageEntry { Miles = 44.5m, RatePerMile = 0.70m }.Reimbursement);
        using (var db = Db()) { var e = new Employee { Name = "Tim" }; db.Employees.Add(e); db.SaveChanges(); db.MileageEntries.Add(new MileageEntry { EmployeeId = e.Id, Miles = 10, RatePerMile = 0.7m, Date = new DateTime(2026, 5, 1) }); db.SaveChanges(); }
        Assert.Equal(7m, FinanceData.Load().Mileage.Sum(m => m.Reimbursement));
    }

    [Fact, Trait("MSM", "MSM-088")]
    public void Expenses_total_by_month_and_markup_price()
    {
        using (var db = Db())
        {
            db.Expenses.Add(new Expense { Date = new DateTime(2026, 4, 30), Amount = 99.99m, Category = "Materials" });
            db.Expenses.Add(new Expense { Date = new DateTime(2026, 5, 1), Amount = 0.01m, Category = "Materials" });
            db.SaveChanges();
            db.Expenses.Remove(db.Expenses.First()); db.SaveChanges();
        }
        var f = FinanceData.Load();
        Assert.Equal(0m, f.ExpensesIn(2026, 4)); Assert.Equal(0.01m, f.ExpensesIn(2026, 5));
        Assert.Equal(120m, new Expense { Amount = 100, Markup = true }.PriceToBill);
        Assert.Equal(100m, new Expense { Amount = 100, Markup = false }.PriceToBill);
    }

    [Fact, Trait("MSM", "MSM-092"), Trait("MSM", "MSM-104")]
    public void Job_cost_and_profit_add_up_without_double_counting_labor()
    {
        int pid, eid, woId;
        using (var db = Db())
        {
            var co = db.Companies.Find(1)!; co.LaborRate1 = 85; co.LaborRate2 = 50;
            var p = new Project { Number = 2612001, Name = "Cabinets" }; db.Projects.Add(p);
            var e = new Employee { Name = "Tim", HourlyRate = 30 }; var e2 = new Employee { Name = "Sam", HourlyRate = 25 };
            db.Employees.AddRange(e, e2); db.SaveChanges(); pid = p.Id; eid = e.Id;
            var wo = new WorkOrder { Number = 2612001, ProjectId = pid }; db.WorkOrders.Add(wo); db.SaveChanges(); woId = wo.Id;
            var start = new DateTime(2026, 12, 7, 8, 0, 0);
            db.TimeClockEntries.Add(new TimeClockEntry { EmployeeId = e.Id, ProjectId = pid, ClockIn = start, ClockOut = start.AddHours(8) });
            db.TimeClockEntries.Add(new TimeClockEntry { EmployeeId = e2.Id, WorkOrderId = woId, ClockIn = start.AddHours(1), ClockOut = start.AddHours(5) });
            db.Expenses.Add(new Expense { ProjectId = pid, Date = new DateTime(2026, 12, 8), Amount = 400, Description = "Steel" });
            db.SaveChanges();
        }
        AddDoc(DocType.Invoice, 2612001, rate: 2000, projectId: pid, date: new DateTime(2026, 12, 10), payments: new[] { 1000m });
        var pf = ProjectFinance.Build(pid);
        Assert.Equal(2000m, pf.Billed); Assert.Equal(1000m, pf.Received); Assert.Equal(1000m, pf.Owed);
        Assert.Equal(400m, pf.CashOut);
        Assert.Equal(12m, pf.LaborHours);                     // 8 h on the project + 4 h on its work order, each once
        Assert.Equal(8 * 85m + 4 * 50m, pf.LaborCost);       // first person on the job at rate 1, the next at rate 2
        Assert.Equal(pf.CashOut + pf.LaborCost, pf.Spent);
        var jc = JobCostData.Build(2026);
        var row = jc.Projects.Single(r => r.Project.Contains("Cabinets"));
        Assert.Equal(2000m, row.Billed); Assert.Equal(400m, row.Expenses); Assert.Equal(pf.LaborCost, row.Labor);
        Assert.Equal(2000m - 400m - pf.LaborCost, row.Profit);
    }

    [Fact, Trait("MSM", "MSM-107")]
    public void Reports_with_no_data_and_with_lots_of_data()
    {
        var empty = ReportService.Build(2026);
        Assert.NotEmpty(empty);
        Assert.All(empty, r => { var _ = r.ToCsv(); var __ = r.ToTable(); });
        using (var db = Db())
        {
            for (int i = 0; i < 2000; i++)
            {
                var d = new Document { Type = DocType.Invoice, Number = 2601000 + i % 999 + (i / 999) * 1000 + 0, CustomerName = "C" + i, Date = new DateTime(2026, 1 + i % 12, 1 + i % 28) };
                d.Number = (2600 + 1 + i % 12) * 1000 + i / 12 + 1;
                d.Items.Add(new DocItem { Description = "w", Qty = 1, Rate = 10 });
                d.Payments.Add(new Payment { Amount = 10, Date = d.Date });
                db.Documents.Add(d);
                db.Expenses.Add(new Expense { Date = d.Date, Amount = 1 });
            }
            db.SaveChanges();
        }
        var big = ReportService.Build(2026);
        var path = ReportService.ExportPdf(big[0], 2026, new Company { Name = "Handy Force LLC" });
        Assert.True(new FileInfo(path).Length > 1000);
        Assert.Equal(20000m, FinanceData.Load().Invoices.Sum(d => d.Total));
    }

}
