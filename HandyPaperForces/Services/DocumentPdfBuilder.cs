using System;
using System.IO;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using PdfDocument = QuestPDF.Fluent.Document;

namespace HandyPaperForces.Services;

public static class DocumentPdfBuilder
{
    /// <summary>
    /// Renders the given document (Invoice or Estimate) to a PDF file under
    /// %APPDATA%\HandyPaperForces\pdf\ and returns the full path to the file.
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

    public static string Generate(HandyPaperForces.Models.Document doc, Company company)
    {
        var typeLabel = doc.Type == DocType.Invoice ? "Invoice" : "Estimate";
        var fileName = $"{typeLabel}-{doc.Number}.pdf";
        string? projectName = null;
        if (doc.ProjectId is int pid)
            try { using var pdb = new AppDbContext(); projectName = pdb.Projects.Find(pid)?.Name; } catch { }
        var path = WritablePath(Path.Combine(AppDbContext.JobFolder(doc.CustomerName, projectName), fileName));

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

        QuestPDF.Settings.License = LicenseType.Community;

        PdfDocument.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(company.Name).FontSize(18).Bold();
                            if (!string.IsNullOrWhiteSpace(company.Address))
                                c.Item().Text(company.Address);
                            var contactLine = string.Join("  ·  ", new[] { company.Phone, company.Email, company.Website }
                                .Where(s => !string.IsNullOrWhiteSpace(s)));
                            if (!string.IsNullOrWhiteSpace(contactLine))
                                c.Item().Text(contactLine);
                            if (!string.IsNullOrWhiteSpace(company.ShopHours))
                                c.Item().Text(company.ShopHours).FontSize(8);
                        });

                        if (company.Logo is { Length: > 0 })
                            row.ConstantItem(90).Height(60).Image(company.Logo).FitArea();
                    });

                    col.Item().PaddingTop(10).LineHorizontal(1);
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text($"{typeLabel.ToUpper()} #{doc.Number}").FontSize(16).Bold();
                            c.Item().Text($"Date: {doc.Date:MM/dd/yyyy}");
                            if (doc.Due.HasValue)
                                c.Item().Text(doc.Type == DocType.Invoice ? $"Due: {doc.Due:MM/dd/yyyy}" : $"Valid until: {doc.Due:MM/dd/yyyy}");
                            if (!string.IsNullOrWhiteSpace(doc.Job))
                                c.Item().Text($"Job location: {doc.Job}");
                        });

                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Bill To:").Bold();
                            if (!string.IsNullOrWhiteSpace(doc.CustomerName))
                                c.Item().Text(doc.CustomerName).SemiBold();
                            if (!string.IsNullOrWhiteSpace(doc.CustomerCompany) && doc.CustomerCompany != doc.CustomerName)
                                c.Item().Text(doc.CustomerCompany);
                            if (!string.IsNullOrWhiteSpace(doc.CustomerContact))
                                c.Item().Text($"Attn: {doc.CustomerContact}");
                            if (!string.IsNullOrWhiteSpace(doc.CustomerAddress))
                                c.Item().Text(doc.CustomerAddress);
                            if (!string.IsNullOrWhiteSpace(doc.CustomerPhone))
                                c.Item().Text(doc.CustomerPhone);
                            if (!string.IsNullOrWhiteSpace(doc.CustomerEmail))
                                c.Item().Text(doc.CustomerEmail);
                        });
                    });

                    col.Item().PaddingTop(16).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(1.5f);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("Category").Bold();
                            header.Cell().Text("Description").Bold();
                            header.Cell().Text("Qty").Bold();
                            header.Cell().Text("Rate").Bold();
                            header.Cell().Text("Amount").Bold();
                            header.Cell().ColumnSpan(5).PaddingTop(4).BorderBottom(1);
                        });

                        foreach (var item in doc.Items)
                        {
                            table.Cell().Text(item.Category);
                            table.Cell().Text(item.Description);
                            table.Cell().Text(item.Qty.ToString("0.##"));
                            table.Cell().Text(item.Rate.ToString("C"));
                            table.Cell().Text(item.Amount.ToString("C"));
                        }
                    });

                    col.Item().PaddingTop(10).AlignRight().Column(c =>
                    {
                        c.Item().Text($"Subtotal: {doc.Subtotal:C}");
                        c.Item().Text($"{doc.TaxOption} ({doc.TaxRate:0.##}%): {doc.Tax:C}");
                        c.Item().Text($"Total: {doc.Total:C}").Bold().FontSize(12);
                        if (doc.Type == DocType.Estimate && doc.DepositPct > 0)
                            c.Item().Text($"Deposit requested ({doc.DepositPct:0.##}%): {doc.DepositAmount:C}");

                        if (doc.Type == DocType.Invoice && doc.Payments.Count > 0)
                        {
                            c.Item().PaddingTop(4).Text($"Paid: {doc.AmountPaid:C}");
                            c.Item().Text($"Balance due: {doc.Balance:C}").Bold();
                        }
                    });

                    if (doc.Type == DocType.Invoice && doc.Payments.Count > 0)
                    {
                        col.Item().PaddingTop(14).Text("Payments received").Bold();
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1.5f);
                                columns.RelativeColumn(1.5f);
                                columns.RelativeColumn(2);
                                columns.RelativeColumn(1.5f);
                            });
                            table.Header(header =>
                            {
                                header.Cell().Text("Date").Bold();
                                header.Cell().Text("Method").Bold();
                                header.Cell().Text("Reference").Bold();
                                header.Cell().Text("Amount").Bold();
                            });
                            foreach (var p in doc.Payments.OrderBy(p => p.Date))
                            {
                                table.Cell().Text(p.Date.ToString("MM/dd/yyyy"));
                                table.Cell().Text(p.Method);
                                table.Cell().Text(p.Reference);
                                table.Cell().Text(p.Amount.ToString("C"));
                            }
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(doc.Notes))
                    {
                        col.Item().PaddingTop(14).Text("Notes").Bold();
                        col.Item().Text(doc.Notes);
                    }
                    col.Item().PaddingTop(8).Text("Terms").Bold();
                    col.Item().Text(doc.Terms);

                    if (doc.Type == DocType.Invoice && (qrBytes != null || !string.IsNullOrWhiteSpace(company.PaymentInstructions)))
                    {
                        col.Item().PaddingTop(16).BorderTop(1).PaddingTop(8).Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("Payment").Bold();
                                if (!string.IsNullOrWhiteSpace(company.PaymentInstructions))
                                    c.Item().Text(company.PaymentInstructions);
                                if (company.PayLinkEnabled && !string.IsNullOrWhiteSpace(company.PayLinkUrl) && doc.Balance > 0)
                                    c.Item().PaddingTop(4).Hyperlink(company.PayLinkUrl).Text($"Pay now: {company.PayLinkUrl}").FontColor(Colors.Blue.Darken2);
                            });

                            if (qrBytes != null)
                                row.ConstantItem(90).Height(90).Image(qrBytes).FitArea();
                        });
                    }

                    if (doc.SignatureImage is { Length: > 0 })
                    {
                        col.Item().PaddingTop(16).Column(c =>
                        {
                            c.Item().Text("Signature").Bold();
                            c.Item().Height(60).Image(doc.SignatureImage).FitArea();
                            c.Item().Text($"{doc.SignedByName}  -  {doc.SignedAt:MM/dd/yyyy h:mm tt}").FontSize(8);
                        });
                    }

                    if (receiptImages.Count > 0 || receiptFileNames.Count > 0)
                    {
                        col.Item().PaddingTop(16).Column(c =>
                        {
                            c.Item().Text("Billed expense receipts").Bold();
                            foreach (var (description, bytes) in receiptImages)
                            {
                                c.Item().PaddingTop(8).Text(description).FontSize(9).Italic();
                                c.Item().Height(220).Image(bytes).FitArea();
                            }
                            foreach (var fileName in receiptFileNames)
                                c.Item().PaddingTop(4).Text($"See attached file: {fileName}").FontSize(9);
                        });
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Generated by Handy Paper Forces").FontSize(8).FontColor(Colors.Grey.Medium);
                });
            });
        }).GeneratePdf(path);

        return path;
    }

    private static byte[] BuildQrPng(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        var pngQr = new PngByteQRCode(data);
        return pngQr.GetGraphic(10);
    }
}
