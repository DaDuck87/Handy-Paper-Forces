using System;
using System.Linq;
using MettleShopManager.Models;

namespace MettleShopManager.Data;

/// <summary>Estimate -> invoice and estimate -> work order, the old program's Convert buttons.</summary>
public static class DocumentConversion
{
    /// <summary>New invoice (not yet saved) with the estimate's customer, job, tax and every line.</summary>
    public static Document ToInvoice(AppDbContext db, Document est)
    {
        var inv = new Document
        {
            Type = DocType.Invoice,
            Number = DocNumbers.Next(db.UsedNumbers(DocType.Invoice)),
            Date = DateTime.Today,
            ClientId = est.ClientId, CustomerName = est.CustomerName, CustomerCompany = est.CustomerCompany,
            CustomerContact = est.CustomerContact, CustomerAddress = est.CustomerAddress, CustomerPhone = est.CustomerPhone,
            CustomerEmail = est.CustomerEmail, Job = est.Job, Notes = est.Notes, ProjectId = est.ProjectId,
            TaxOption = est.TaxOption, TaxRate = est.TaxRate, SourceEstimateId = est.Id,
        };
        foreach (var it in est.Items) inv.Items.Add(new DocItem { Category = it.Category, Description = it.Description, Qty = it.Qty, Rate = it.Rate });
        return inv;
    }

    /// <summary>Saves a work order for the estimate: labor lines become its tasks, material lines its materials list.</summary>
    public static WorkOrder ToWorkOrder(AppDbContext db, Document est)
    {
        var work = est.Items.Where(i => i.Category != "Material" && !string.IsNullOrWhiteSpace(i.Description)).ToList();
        var mats = est.Items.Where(i => i.Category == "Material" && !string.IsNullOrWhiteSpace(i.Description)).ToList();
        var wo = new WorkOrder
        {
            Number = DocNumbers.Next(db.UsedNumbers("WorkOrder")),
            Date = DateTime.Today, ClientId = est.ClientId, ProjectId = est.ProjectId,
            Job = est.Job,
            Description = $"Work per Estimate EST:{est.Number}.",
            Materials = string.Join(Environment.NewLine, mats.Select(i => $"{i.Qty:0.##} × {i.Description}")),
            Notes = $"From estimate EST:{est.Number}",
            SourceEstimateId = est.Id,
        };
        int n = 0;
        foreach (var i in work) wo.Tasks.Add(new WorkOrderTask { Text = i.Description, Done = false, SortOrder = n++ });
        db.WorkOrders.Add(wo);
        db.SaveChanges();
        return wo;
    }
}
