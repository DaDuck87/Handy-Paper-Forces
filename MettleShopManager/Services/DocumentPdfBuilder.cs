using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using PdfDocument = QuestPDF.Fluent.Document;

namespace MettleShopManager.Services;

public static class DocumentPdfBuilder
{
    /// <summary>
    /// Renders the given document (Invoice or Estimate) to a PDF file under
    /// %APPDATA%\MettleShopManager\pdf\ and returns the full path to the file.
    /// </summary>
    /// <summary>The same PDF name is reused each time; if that file is still open in a PDF viewer
    /// (Windows locks it), a time-stamped name is used instead of failing.</summary>
    public static string WritablePath(string path)
    {
        if (!File.Exists(path)) return path;
        try
        {
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            return path;
        }
        catch (IOException)
        {
            return Path.Combine(Path.GetDirectoryName(path)!,
                $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:yyyyMMddHHmmss}{Path.GetExtension(path)}");
        }
        catch (UnauthorizedAccessException)
        {
            return Path.Combine(Path.GetDirectoryName(path)!,
                $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:yyyyMMddHHmmss}{Path.GetExtension(path)}");
        }
    }

    public static string Generate(MettleShopManager.Models.Document doc, Company company)
    {
        var typeLabel = doc.Type == DocType.Invoice ? "Invoice" : "Estimate";
        var fileName = $"{typeLabel}-{doc.Number}.pdf";
        var kind = doc.Type == DocType.Invoice ? "Invoices" : "Estimates";
        var folder = doc.ProjectId is int pid ? AppDbContext.ProjectFolder(pid, kind) : AppDbContext.JobFolder(doc.CustomerName, null, "Clients", kind);
        var path = WritablePath(Path.Combine(folder, fileName));

        byte[]? qrBytes = null;
        if (doc.Type == DocType.Invoice && company.PayLinkEnabled && !string.IsNullOrWhiteSpace(company.PayLinkUrl) && doc.Balance > 0)
        {
            qrBytes = BuildQrPng(company.PayLinkUrl);
        }
        // An uploaded payment QR image (Zelle, Venmo...) takes priority over the generated one.
        if (doc.Type == DocType.Invoice && company.PayQrImage is { Length: > 0 } && doc.Balance > 0)
            qrBytes = company.PayQrImage;

        // Billed expense receipts get printed as an appendix to the invoice (image receipts only --
        // a receipt saved as a PDF is listed by name instead of embedded).
        var receiptImages = new System.Collections.Generic.List<(string Description, byte[] Bytes)>();
        var receiptFileNames = new System.Collections.Generic.List<string>();
        if (doc.Type == DocType.Invoice && doc.Id != 0)
        {
            using var db = new AppDbContext();
            // Only receipts the user chose to include ("Include this receipt ... on the invoice"), or
            // ones billed through the older "Add unbilled expenses" flow before that option existed.
            var billedExpenses = db.Expenses.Where(e => e.DocumentId == doc.Id && e.ReceiptFilePath != "" && (e.AttachReceiptToInvoice || e.BilledPrice == 0)).ToList();
            foreach (var exp in billedExpenses)
            {
                var full = Path.Combine(AppDbContext.FilesFolder, exp.ReceiptFilePath);
                if (!File.Exists(full)) continue;
                var ext = Path.GetExtension(full).ToLowerInvariant();
                if (ext is ".jpg" or ".jpeg" or ".png")
                    receiptImages.Add((exp.Description, File.ReadAllBytes(full)));
                else
                    receiptFileNames.Add(Path.GetFileName(full));
            }
        }

        Paper.Setup();

        // Old app's Preview (the printed invoice / estimate "paper").
        var isInv = doc.Type == DocType.Invoice;
        PdfDocument.Create(container =>
        {
            container.Page(page =>
            {
                Paper.Setup(page);
                page.Content().Column(col =>
                {
                    Paper.Head(col.Item(), company, true, typeLabel, doc.Type == DocType.Invoice ? $"#{doc.Number}" : doc.NumberLabel, new[]
                    {
                        $"Date: {doc.Date:MM/dd/yyyy}",
                        doc.Due is DateTime due ? $"{(isInv ? "Due" : "Valid until")}: {due:MM/dd/yyyy}" : null,
                    });

                    // .bill: Bill To
                    col.Item().PaddingVertical(16.5f).Column(b =>
                    {
                        Paper.Heading(b, "Bill To", 0);
                        var head = !string.IsNullOrWhiteSpace(doc.CustomerCompany) ? doc.CustomerCompany : doc.CustomerName;
                        b.Item().Text(string.IsNullOrWhiteSpace(head) ? "—" : head).Bold();
                        if (!string.IsNullOrWhiteSpace(doc.CustomerCompany) && !string.IsNullOrWhiteSpace(doc.CustomerName) && doc.CustomerName != doc.CustomerCompany)
                            b.Item().Text(doc.CustomerName);
                        if (!string.IsNullOrWhiteSpace(doc.CustomerContact)) b.Item().Text($"Attn: {doc.CustomerContact}");
                        var lines = new[] { doc.CustomerAddress, doc.CustomerPhone, doc.CustomerEmail }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                        if (lines.Count > 0) b.Item().PaddingTop(9).Text(string.Join("\n", lines)).FontSize(Paper.Small);
                        if (!string.IsNullOrWhiteSpace(doc.Job))
                            b.Item().PaddingTop(6).Text(t => { t.Span("Job location: ").Bold().FontSize(Paper.Small); t.Span(doc.Job).FontSize(Paper.Small); });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c => { c.RelativeColumn(1.6f); c.RelativeColumn(4); c.RelativeColumn(0.8f); c.RelativeColumn(1.3f); c.RelativeColumn(1.3f); });
                        table.Header(h =>
                        {
                            Paper.Th(h, "Category"); Paper.Th(h, "Description"); Paper.Th(h, "Qty."); Paper.Th(h, "Rate"); Paper.Th(h, "Amount");
                        });
                        foreach (var item in doc.Items)
                        {
                            Paper.TdText(table, item.Category);
                            Paper.TdText(table, item.Description);
                            Paper.TdText(table, item.Qty.ToString("0.##"));
                            Paper.TdText(table, item.Rate.ToString("C"));
                            Paper.TdText(table, item.Amount.ToString("C"));
                        }
                    });

                    // .paperBottom: notes, terms, how to pay, payments on the left; totals on the right.
                    col.Item().PaddingTop(22).Row(row =>
                    {
                        row.RelativeItem().PaddingRight(37.5f).Column(c =>
                        {
                            Paper.Heading(c, "Notes", 0);
                            Paper.Para(c, string.IsNullOrWhiteSpace(doc.Notes) ? " " : doc.Notes);
                            Paper.Heading(c, "Terms");
                            Paper.Para(c, doc.Terms);
                            if (isInv && (!string.IsNullOrWhiteSpace(company.PaymentInstructions) || qrBytes != null ||
                                          (company.PayLinkEnabled && !string.IsNullOrWhiteSpace(company.PayLinkUrl))))
                            {
                                Paper.Heading(c, "How to pay");
                                Paper.Para(c, company.PaymentInstructions);
                                if (qrBytes != null) c.Item().PaddingTop(4.5f).Width(82.5f).Height(82.5f).Image(qrBytes).FitArea();
                                if (company.PayLinkEnabled && !string.IsNullOrWhiteSpace(company.PayLinkUrl))
                                    c.Item().PaddingTop(4.5f).Hyperlink(company.PayLinkUrl).Text($"Pay now: {company.PayLinkUrl}").FontSize(Paper.Small).Bold().Underline();
                            }
                            if (isInv && doc.Payments.Count > 0)
                            {
                                Paper.Heading(c, "Payments received");
                                c.Item().Table(t =>
                                {
                                    t.ColumnsDefinition(cd => { cd.RelativeColumn(1.2f); cd.RelativeColumn(1.5f); cd.RelativeColumn(1.8f); cd.RelativeColumn(1.2f); });
                                    foreach (var p in doc.Payments.OrderBy(p => p.Date))
                                    {
                                        Paper.TdText(t, p.Date.ToString("MM/dd/yyyy"), size: 8.25f);
                                        Paper.TdText(t, p.Method, size: 8.25f);
                                        Paper.TdText(t, p.Reference, size: 8.25f);
                                        Paper.TdText(t, p.Amount.ToString("C"), size: 8.25f);
                                    }
                                });
                            }
                            if (doc.SignatureImage is { Length: > 0 })
                            {
                                Paper.Heading(c, "Customer signature");
                                c.Item().MaxHeight(52).Image(doc.SignatureImage).FitArea();
                                c.Item().Text($"{doc.SignedByName} · {doc.SignedAt:MM/dd/yyyy}").FontSize(Paper.Small);
                            }
                        });
                        var tot = new System.Collections.Generic.List<(string, string, bool)>
                        {
                            ("Subtotal", doc.Subtotal.ToString("C"), false),
                            ($"{doc.TaxOption} ({doc.TaxRate:0.##}%)", doc.Tax.ToString("C"), false),
                            ("Total", doc.Total.ToString("C"), true),
                        };
                        if (!isInv && doc.DepositPct > 0) tot.Add(($"Deposit requested ({doc.DepositPct:0.##}%)", doc.DepositAmount.ToString("C"), false));
                        if (isInv) { tot.Add(("Paid", doc.AmountPaid.ToString("C"), false)); tot.Add(("Balance due", doc.Balance.ToString("C"), true)); }
                        Paper.Totals(row.ConstantItem(191), tot);
                    });

                    if (isInv && BillingSnapshot.Read(doc.BillingSnapshot) is BillingSnapshot bill) ContractSummary(col, doc, bill);

                    // Receipts appendix: each image on its own page, the first headed "Receipts:".
                    for (int i = 0; i < receiptImages.Count; i++)
                    {
                        col.Item().PageBreak();
                        if (i == 0) col.Item().PaddingBottom(13.5f).Text("Receipts:").FontSize(19.5f).Bold();
                        col.Item().MaxHeight(648).AlignCenter().Image(receiptImages[i].Bytes).FitArea();
                    }
                    if (receiptFileNames.Count > 0)
                    {
                        if (receiptImages.Count == 0) { col.Item().PageBreak(); col.Item().PaddingBottom(13.5f).Text("Receipts:").FontSize(19.5f).Bold(); }
                        foreach (var fileName in receiptFileNames)
                            col.Item().PaddingTop(4).Text($"See attached file: {fileName}").FontSize(Paper.Small);
                    }
                });
                Paper.Footer(page, company);
            });
        }).GeneratePdfSafely(path);

        return path;
    }

    /// <summary>Under a stage invoice: the contract line by line, with what was billed before, on this invoice, and what's left.
    /// "This invoice" is read from the invoice's own lines, so it follows edits made to them.</summary>
    private static void ContractSummary(ColumnDescriptor col, MettleShopManager.Models.Document doc, BillingSnapshot bill)
    {
        var known = bill.Rows.Select(r => r.Key).ToHashSet();
        string KeyOf(DocItem i) => ProjectBilling.KeyOf(i) is var k && known.Contains(k) ? k : ProjectBilling.RestKey;
        var now = doc.Items.Where(i => !i.IsRetainage).GroupBy(KeyOf).ToDictionary(g => g.Key, g => g.Sum(i => i.Amount));
        var rows = bill.Rows.ToList();
        if (now.ContainsKey(ProjectBilling.RestKey) && !known.Contains(ProjectBilling.RestKey)) rows.Add(new BillingRow { Label = "Other work" });
        var held = bill.HeldBefore - doc.Items.Where(i => i.IsRetainage).Sum(i => i.Amount);

        col.Item().PaddingTop(20).ShowEntire().Column(c =>
        {
            Paper.Heading(c, "Contract summary (before sales tax)", 0);
            Paper.Para(c, $"Original contract {bill.Original:C}" + (bill.Changes != 0 ? $" · approved change orders {bill.Changes:C} · contract now {bill.Original + bill.Changes:C}" : ""));
            decimal Now(BillingRow r) => now.GetValueOrDefault(r.Key);
            string[] Line(string label, decimal value, decimal before, decimal amount) => new[]
            {
                label, value.ToString("C"), before.ToString("C"), amount.ToString("C"), value == 0 ? "" : $"{(before + amount) / value * 100:0.#}%", (value - before - amount).ToString("C"),
            };
            Paper.ReportTable(c, new[] { "Item", "Value", "Billed before", "This invoice", "Billed", "Left" },
                rows.Select(r => Line(r.Label, r.Value, r.Billed, Now(r))), Line("Total", rows.Sum(r => r.Value), rows.Sum(r => r.Billed), rows.Sum(Now)),
                new[] { false, true, true, true, true, true }, new[] { 2.6f, 1.3f, 1.3f, 1.3f, 0.8f, 1.3f });
            if (held != 0 || bill.HeldBefore != 0) c.Item().PaddingTop(6).Text($"Retainage held back after this invoice: {held:C}").FontSize(Paper.Small);
        });
    }

    private static byte[] BuildQrPng(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        var pngQr = new PngByteQRCode(data);
        return pngQr.GetGraphic(10);
    }
}
