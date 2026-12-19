using System;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.Services;

public static class RecurringInvoiceService
{
    public static DateTime Advance(DateTime from, string frequency) => frequency switch
    {
        "Weekly" => from.AddDays(7),
        "Monthly" => from.AddMonths(1),
        "Quarterly" => from.AddMonths(3),
        "Yearly" => from.AddYears(1),
        _ => from.AddMonths(1),
    };

    /// <summary>
    /// Finds every recurring invoice whose NextRunDate has arrived, generates a fresh
    /// invoice copy (new number, today's date, items/customer snapshot carried over),
    /// and advances the template's NextRunDate to the following cycle.
    /// Returns the number of new invoices created.
    /// </summary>
    public static int GenerateDueInvoices()
    {
        using var db = new AppDbContext();
        var today = DateTime.Today;

        var due = db.Documents
            .Include(d => d.Items)
            .Where(d => d.Type == DocType.Invoice && d.IsRecurring && d.NextRunDate != null && d.NextRunDate <= today)
            .ToList();

        if (due.Count == 0) return 0;

        var maxNumber = db.Documents.Where(d => d.Type == DocType.Invoice)
            .Select(d => (int?)d.Number).Max() ?? 999;

        int created = 0;
        foreach (var template in due)
        {
            maxNumber++;

            var copy = new Document
            {
                Type = DocType.Invoice,
                Number = maxNumber,
                Date = today,
                Due = template.Due.HasValue ? today.Add(template.Due.Value - template.Date) : null,
                ClientId = template.ClientId,
                CustomerName = template.CustomerName,
                CustomerAddress = template.CustomerAddress,
                CustomerPhone = template.CustomerPhone,
                CustomerEmail = template.CustomerEmail,
                CustomerCompany = template.CustomerCompany,
                CustomerContact = template.CustomerContact,
                ProjectId = template.ProjectId,
                TaxOption = template.TaxOption,
                TaxRate = template.TaxRate,
                Job = template.Job,
                Notes = template.Notes,
                Status = "Draft",
                IsRecurring = false,
                RecurrenceSourceId = template.Id,
                Items = template.Items.Select(i => new DocItem
                {
                    Category = i.Category,
                    Description = i.Description,
                    Qty = i.Qty,
                    Rate = i.Rate,
                }).ToList(),
            };

            db.Documents.Add(copy);

            template.NextRunDate = Advance(template.NextRunDate!.Value, template.RecurrenceFrequency);
            created++;
        }

        db.SaveChanges();
        return created;
    }
}
