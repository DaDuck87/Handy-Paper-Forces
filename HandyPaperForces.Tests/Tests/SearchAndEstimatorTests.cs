using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HandyPaperForces.Tests;

/// <summary>Global search, the invoice/estimate list filter, and the manufacturing time estimator.</summary>
public class SearchAndEstimatorTests : TestDb
{
    private void Seed()
    {
        using var db = Db();
        db.Clients.Add(new Client { Company = "Northwind Displays Inc", Contact = "Ann Marie", Email = "ann@nwd.example", Phone = "631-555-0100" });
        db.Clients.Add(new Client { Company = "Café Société" });
        db.Vendors.Add(new Vendor { Name = "Metro Steel", Email = "sales@metro.example" });
        db.WorkOrders.Add(new WorkOrder { Number = 2612009, Job = "Install cases" });
        db.Projects.Add(new Project { Number = 2612002, Name = "Contoso museum" });
        db.PurchaseOrders.Add(new PurchaseOrder { Number = 2612004 });
        db.Rfqs.Add(new Rfq { Number = 2612001, Subject = "Laser cutting" });
        db.Parts.Add(new Part { PartNumber = "BOLT-1/2", Name = "Hex bolt" });
        db.Employees.Add(new Employee { Name = "Tim O'Neil", Email = "tim@handyforce.example" });
        db.SaveChanges();
        AddDoc(DocType.Estimate, 2612007, "Northwind Displays Inc", status: "Sent");
        AddDoc(DocType.Invoice, 2612016, "Contoso", status: "Paid");
    }

    [Theory, Trait("HPF", "HPF-039")]
    [InlineData("northwind", "Client", "Estimate")]           // part of a name, any case, finds the client and their estimate
    [InlineData("ANN@NWD", "Client")]
    [InlineData("555-0100", "Client")]
    [InlineData("société", "Client")]                       // accents
    [InlineData("o'neil", "Employee")]                      // apostrophes
    [InlineData("EST:2612007", "Estimate")]                 // numbers the way they're printed
    [InlineData("est 2612007", "Estimate")]
    [InlineData("WO:2612009", "Work Order")]
    [InlineData("PO:2612004", "Purchase Order")]
    [InlineData("RFQ:2612001", "RFQ")]
    [InlineData("PRJ:2612002", "Project")]
    [InlineData("2612016", "Invoice")]                      // and bare
    [InlineData("bolt-1/2", "Part")]
    [InlineData("metro", "Vendor")]
    public void Global_search_finds_records_by_any_part(string term, params string[] kinds)
    {
        Seed();
        var found = SearchService.Find(term).Select(h => h.Kind).Distinct().OrderBy(k => k).ToArray();
        Assert.Equal(kinds.OrderBy(k => k).ToArray(), found);
    }

    [Theory, Trait("HPF", "HPF-039")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("zzz-no-such-thing")]
    public void Global_search_with_nothing_to_find(string term)
    {
        Seed();
        Assert.Empty(SearchService.Find(term));
    }

    [Theory, Trait("HPF", "HPF-054")]
    [InlineData("", 3)]
    [InlineData("sent", 1)]                // status
    [InlineData("PAID", 1)]
    [InlineData("csi", 0)]                 // not in any field
    [InlineData("northwind", 1)]             // customer
    [InlineData("Cabinets", 1)]            // job
    [InlineData("museum", 1)]              // project
    [InlineData("EST:2612007", 1)]         // printed number
    [InlineData("2612", 3)]                // part of a number
    public void Invoice_and_estimate_list_filter(string q, int expected)
    {
        Seed();
        int pid; using (var db = Db()) pid = db.Projects.Single().Id;
        using (var db = Db())
        {
            var e = new Document { Type = DocType.Estimate, Number = 2612008, CustomerName = "Other", Job = "Cabinets", ProjectId = pid, Status = "Draft" };
            db.Documents.Add(e); db.SaveChanges();
            db.Documents.Single(d => d.Number == 2612016).Job = "";
            db.SaveChanges();
        }
        using var db2 = Db();
        var all = db2.Documents.Include(d => d.Project).ToList();
        Assert.Equal(expected, all.Count(d => SearchService.ListMatches(d, q)));
    }

    [Fact, Trait("HPF", "HPF-103")]
    public void Time_estimator_math_matches_the_original_program()
    {
        var lib = new List<FabricationComponent>
        {
            new() { Id = 1, Name = "Weld frame", MinutesPerUnit = 30, QtyPer = 1, ScalesBy = "Panels" },
            new() { Id = 2, Name = "Crate", MinutesPerUnit = 60, QtyPer = 1, ScalesBy = "Units" },
            new() { Id = 3, Name = "Setup", MinutesPerUnit = 45, QtyPer = 1, ScalesBy = "Job" },
            new() { Id = 4, Name = "Structure base", MinutesPerUnit = 90, QtyPer = 2, ScalesBy = "Structures", StructuresOnly = true },
            new() { Id = 5, Name = "Oversize brace", MinutesPerUnit = 20, QtyPer = 1, ScalesBy = "Panels", OversizeOnly = true },
            new() { Id = 6, Name = "Touch-up", MinutesPerUnit = 10, QtyPer = 1, ScalesBy = "Manual only" },
        };
        var inp = new EstimatorInputs { QtySingle = 2, QtyDouble = 1, QtyTriple = 1, Width = 96, Height = 168, Structures = 0, ShopHours = 8, Workers = 2 };
        var r = SystemEstimator.Calculate(lib, inp);
        Assert.Equal(4m, r.Units);
        Assert.Equal(2 * 1 + 1 * 2 + 1 * 3m, r.Panels);                 // 7 panels
        Assert.DoesNotContain(r.Lines, l => l.Component.Id == 6);         // manual-only isn't calculated
        Assert.False(r.Lines.Single(l => l.Component.Id == 4).Counts);     // no structures
        Assert.True(r.Lines.Single(l => l.Component.Id == 5).Counts);      // 168" side is over 144"
        var minutes = 7 * 30 + 4 * 60 + 45 + 7 * 20m;
        Assert.Equal(minutes / 60m, r.TotalHours);
        Assert.Equal(r.TotalHours / 8, r.ShopDays);
        Assert.Equal(r.ShopDays / 2, r.CrewDays);
        inp.Excluded.Add(2); inp.Structures = 3; inp.Height = 120;
        var r2 = SystemEstimator.Calculate(lib, inp);
        Assert.Equal((7 * 30 + 45 + 3 * 2 * 90m) / 60m, r2.TotalHours); // crate excluded, base counts, no oversize
        Assert.Equal(0, SystemEstimator.Calculate(lib, new EstimatorInputs { QtySingle = 1, ShopHours = 0, Workers = 0 }).ShopDays);
    }
}
