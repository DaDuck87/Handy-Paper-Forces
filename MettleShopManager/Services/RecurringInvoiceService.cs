using System;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

public static class RecurringInvoiceService
{
    public static DateTime Advance(DateTime from, string frequency) => frequency switch
    {
        "Weekly" => from.AddDays(7),
        "Monthly" => from.AddMonths(1),
        "Every 2 months" => from.AddMonths(2),
        "Quarterly" => from.AddMonths(3),
        "Every 6 months" => from.AddMonths(6),
        "Yearly" => from.AddYears(1),
        _ => from.AddMonths(1),
    };

    /// <summary>
    /// Finds every recurring invoice whose NextRunDate has arrived, generates a fresh
    /// invoice copy (new number, today's date, items/customer snapshot carried over),
    /// and advances the template's NextRunDate to the following cycle.
    /// Returns the number of new invoices created.
    /// </summary>
    public static int GenerateDueInvoices() =>
        // One write-locked transaction: if two PCs start at the same moment, the second waits,
        // then sees the advanced dates and makes nothing -- no duplicate invoices.
        AppDbContext.Batch(GenerateDueInvoicesCore);

    private static int GenerateDueInvoicesCore()
    {
        using var db = new AppDbContext();
        var today = DateTime.Today;

        var due = db.Documents
            .Include(d => d.Items)
            .Where(d => d.Type == DocType.Invoice && d.IsRecurring && d.NextRunDate != null && d.NextRunDate <= today)
            .ToList();

        if (due.Count == 0) return 0;

        var usedNumbers = db.UsedNumbers(DocType.Invoice);
        var maxNumber = 0;

        int created = 0;
        foreach (var template in due)
        for (int guard = 0; guard < 24 && template.NextRunDate is DateTime runDate && runDate <= today; guard++)
        {
            // Like the old program: every missed date gets its own draft, dated on the day it was due.
            maxNumber = DocNumbers.Next(usedNumbers, template.NextRunDate);
            usedNumbers.Add(maxNumber);

            var copy = new Document
            {
                Type = DocType.Invoice,
                Number = maxNumber,
                Date = runDate,
                Due = template.Due.HasValue ? runDate.Add(template.Due.Value - template.Date) : null,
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
