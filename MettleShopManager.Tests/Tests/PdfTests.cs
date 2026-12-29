using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Every printout is rendered and read back: pages, totals and tricky text.</summary>
public class PdfTests : TestDb
{
    private static (int Pages, string Text) Read(string path)
    {
        Assert.True(File.Exists(path), path);
        using var pdf = PdfDocument.Open(path);
        var text = string.Join("\n", pdf.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text))));
        return (pdf.NumberOfPages, text);
    }

    private static Document Saved(int id)
    {
        using var db = Db();
        return db.Documents.Include(d => d.Items).Include(d => d.Payments).Include(d => d.Project).Single(d => d.Id == id);
    }

    private static Company Co() { using var db = Db(); return db.Companies.Find(1)!; }

    [Fact, Trait("MSM", "MSM-055")]
    public void Long_invoice_runs_onto_more_pages_with_the_right_total()
    {
        int id;
        using (var db = Db())
        {
            var d = new Document { Type = DocType.Invoice, Number = 2612016, CustomerName = "Northwind Displays Inc", TaxRate = 8.625m };
            for (int i = 1; i <= 120; i++)
                d.Items.Add(new DocItem { Category = "Labor / Service", Description = $"Line {i}: " + new string('w', i % 3 == 0 ? 180 : 20), Qty = 1.5m, Rate = 10 });
            d.Payments.Add(new Payment { Amount = 500 });
            db.Documents.Add(d); db.SaveChanges(); id = d.Id;
        }
        var inv = Saved(id);
        var (pages, text) = Read(DocumentPdfBuilder.Generate(inv, Co()));
        Assert.True(pages >= 3, $"only {pages} page(s)");
        Assert.Contains("Line 120:", text);
        Assert.Contains(inv.Total.ToString("N2"), text);          // 1,955.25
        Assert.Contains(inv.Balance.ToString("N2"), text);
    }

    [Fact, Trait("MSM", "MSM-056")]
    public void Estimate_prints_its_deposit_and_terms()
    {
        int id;
        using (var db = Db())
        {
            var e = new Document { Type = DocType.Estimate, Number = 2612003, CustomerName = "Contoso Exhibit Workshop", DepositPct = 50 };
            e.Items.Add(new DocItem { Category = "Labor / Service", Description = "Fabricate frame", Qty = 10, Rate = 85 });
            db.Documents.Add(e); db.SaveChanges(); id = e.Id;
        }
        var est = Saved(id);
        var (pages, text) = Read(DocumentPdfBuilder.Generate(est, Co()));
        Assert.Equal(1, pages);
        Assert.Contains("2612003", text);
        Assert.Contains("850.00", text);
        Assert.Contains("425.00", text);   // 50% deposit
    }

    [Fact, Trait("MSM", "MSM-057")]
    public void Purchase_order_prints_items_delivery_and_total()
    {
        int id;
        using (var db = Db())
        {
            var v = new Vendor { Name = "Metro Steel", Address = "12 Industrial Way" }; db.Vendors.Add(v); db.SaveChanges();
            var po = new PurchaseOrder { Number = 2612004, VendorId = v.Id, DeliveryDate = new DateTime(2027, 1, 8), Shipping = 45 };
            for (int i = 0; i < 25; i++) po.Items.Add(new PurchaseOrderItem { Description = "Tube 2x2x.125 #" + i, Qty = 4, UnitCost = 18.25m });
            db.PurchaseOrders.Add(po); db.SaveChanges(); id = po.Id;
        }
        var (_, text) = Read(PurchaseOrderPdfBuilder.Generate(id));
        Assert.Contains("PO:2612004", text.Replace(" ", ""));
        Assert.Contains("Metro Steel", text);
        Assert.Contains("Tube 2x2x.125 #24", text);
        Assert.Contains((25 * 4 * 18.25m + 45).ToString("N2"), text);   // 1,870.00
    }

    [Fact, Trait("MSM", "MSM-058")]
    public void Printouts_still_work_with_no_installed_fonts()
    {
        var inv = AddDoc(DocType.Invoice, 2612001, "No Fonts Co", rate: 123.45m);
        var before = QuestPDF.Settings.UseSystemFonts;
        try
        {
            QuestPDF.Settings.UseSystemFonts = false;           // like a clean PC without Segoe UI: only the bundled font
            QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
            var (_, text) = Read(DocumentPdfBuilder.Generate(Saved(inv.Id), Co()));
            Assert.Contains("No Fonts Co", text);
            Assert.Contains("123.45", text);
        }
        finally { QuestPDF.Settings.UseSystemFonts = before; }
    }

    [Theory, Trait("MSM", "MSM-060")]
    [InlineData("Café Société – Zürich “Müller & Söhne” №7 ½", 0)]
    [InlineData("A very long customer name that keeps going and going well past the edge of any sensible column on the page", 1)]
    [InlineData("O'Brien <Fab> & \"Sons\"", -250)]
    [InlineData("Big Job", 9_999_999.99)]
    public void Tricky_names_and_amounts_print(string customer, double rate)
    {
        var inv = AddDoc(DocType.Invoice, 2612001, customer, rate: (decimal)rate);
        var (pages, text) = Read(DocumentPdfBuilder.Generate(Saved(inv.Id), Co()));
        Assert.True(pages >= 1);
        Assert.Contains(customer.Split(' ')[0], text);
        Assert.Contains(Math.Abs((decimal)rate).ToString("N2"), text);
    }

    [Fact, Trait("MSM", "MSM-059")]
    public void Every_other_printout_renders()
    {
        int woId, rfqId, rfiId;
        using (var db = Db())
        {
            var wo = new WorkOrder { Number = 2612009, Job = "Install cases", Description = "Two cases", Materials = "4 × glass" };
            wo.Tasks.Add(new WorkOrderTask { Text = "Level floor" });
            db.WorkOrders.Add(wo);
            var rfq = new Rfq { Number = 2612001, Subject = "Laser cutting" }; rfq.Items.Add(new RfqItem { Description = "Plate", Qty = 10, Unit = "ea" });
            db.Rfqs.Add(rfq);
            var rfi = new Rfi { Number = 2612001, Subject = "Wall thickness?", Question = "What is it?" }; db.Rfis.Add(rfi);
            db.SaveChanges(); woId = wo.Id; rfqId = rfq.Id; rfiId = rfi.Id;
        }
        Assert.Contains("Install cases", Read(WorkOrderPdfBuilder.Generate(woId)).Text);
        Assert.Contains("Laser cutting", Read(RfqRfiPdfBuilder.GenerateRfq(rfqId)).Text);
        Assert.Contains("Wall thickness?", Read(RfqRfiPdfBuilder.GenerateRfi(rfiId)).Text);
        var te = TimeEstimatePdfBuilder.Generate("Signature x2", DateTime.Today, "Signature", "2 units", new[]
        {
            new EstimatePrintLine("Frames", "Weld frame", "", 30, 1, "unit", true, 2, 60),
        }, 8, 2, 850);
        Assert.Contains("Weld frame", Read(te).Text);
        var acct = AccountantReportPdfBuilder.Generate(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 12000, 3400.5m,
            new[] { new AccountantCategoryRow { Category = "Materials", Total = 3400.5m } });
        var at = Read(acct).Text;
        Assert.Contains("12,000.00", at); Assert.Contains("3,400.50", at);
    }
}
