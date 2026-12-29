using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

/// <summary>"Job (work order or project)" picker entry used wherever time is charged.</summary>
public class JobOption
{
    public int? WorkOrderId { get; init; }
    public int? ProjectId { get; init; }
    public string Label { get; init; } = "No job";
    public override string ToString() => Label;

    public static List<JobOption> Load(AppDbContext db, bool openOnly = true)
    {
        var list = new List<JobOption> { new() };
        var wos = db.WorkOrders.Include(w => w.Client).ToList()
            .Where(w => !openOnly || (w.Status != "Completed" && w.Status != "Cancelled"))
            .OrderByDescending(w => w.Number);
        list.AddRange(wos.Select(w => new JobOption { WorkOrderId = w.Id, Label = $"WO WO:{w.Number}" + (w.Client != null ? $" · {w.Client.Name}" : "") + (string.IsNullOrWhiteSpace(w.Job) ? "" : $" · {w.Job}") }));
        var projects = db.Projects.ToList().Where(p => !openOnly || (p.Status != "Completed" && p.Status != "Cancelled")).OrderBy(p => p.Name);
        list.AddRange(projects.Select(p => new JobOption { ProjectId = p.Id, Label = $"Project: {p.Name}" }));
        return list;
    }
}
