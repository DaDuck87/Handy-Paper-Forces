using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>
/// Old Tasks &amp; Gantt "Save as template" / "Use as template...": a project's phases, tasks and milestones
/// (with their order, lengths, owners, notes, phase membership and dependencies) saved under a name, and copied into
/// another project shifted to that project's start date with status reset to Not started.
/// </summary>
public static class TaskTemplateService
{
    public static readonly string[] Presets = { "Signature", "Free Standing", "Perfect Fit", "Wall Mount", "Transporter", "Additional Signature Units", "Additional Perfect Fit Units" };

    public record TDep(int Key, string Type, int Lag);
    public record TTask(int Key, string Name, int Offset, int Duration, bool Phase, bool Milestone, int? PhaseKey, string Owner, string Notes, decimal Hours, string Color, List<TDep> Deps);

    public static string Serialize(IList<ProjectTaskViewModel> tasks)
    {
        if (tasks.Count == 0) return "[]";
        var start = tasks.Min(t => t.StartDate).Date;
        var key = tasks.Select((t, i) => (t, i)).ToDictionary(x => x.t, x => x.i);
        var list = tasks.Select((t, i) => new TTask(i, t.Name, (t.StartDate.Date - start).Days, t.DurationDays, t.IsPhase, t.IsMilestone,
            t.Phase != null && key.TryGetValue(t.Phase, out var pk) ? pk : null, t.Owner, t.Notes, t.EstimatedHours, t.Color,
            t.Deps.Where(d => key.ContainsKey(d.Task)).Select(d => new TDep(key[d.Task], d.Type, d.Lag)).ToList())).ToList();
        return JsonSerializer.Serialize(list);
    }

    /// <summary>Another project's tasks, in template form.</summary>
    public static string FromProject(int projectId)
    {
        using var db = new AppDbContext();
        var tasks = db.ProjectTasks.Where(t => t.ProjectId == projectId).ToList();
        var vms = tasks.ToDictionary(t => t.Id, t => new ProjectTaskViewModel
        {
            Name = t.Name, StartDate = t.StartDate, DurationDays = t.DurationDays, IsPhase = t.IsPhase, IsMilestone = t.IsMilestone,
            Owner = t.Owner, Notes = t.Notes, EstimatedHours = t.EstimatedHours, Color = t.Color,
        });
        foreach (var t in tasks)
        {
            vms[t.Id].SetDeps(t.Dependencies().Where(d => vms.ContainsKey(d.TaskId)).Select(d => new DepLink(vms[d.TaskId], d.Type, d.LagDays)));
            if (t.ParentTaskId is int p && vms.TryGetValue(p, out var ph)) vms[t.Id].Phase = ph;
        }
        return Serialize(tasks.OrderBy(t => t.StartDate).ThenBy(t => t.Id).Select(t => vms[t.Id]).ToList());
    }

    /// <summary>New task view-models from a template, starting on <paramref name="start"/>.</summary>
    public static List<ProjectTaskViewModel> Instantiate(string json, DateTime start)
    {
        var list = JsonSerializer.Deserialize<List<TTask>>(json) ?? new();
        var made = list.ToDictionary(t => t.Key, t => new ProjectTaskViewModel
        {
            Name = t.Name, StartDate = start.Date.AddDays(t.Offset), DurationDays = Math.Max(1, t.Duration), IsPhase = t.Phase, IsMilestone = t.Milestone,
            Owner = t.Owner, Notes = t.Notes, EstimatedHours = t.Hours, Color = t.Color ?? "", Status = "Not started", PercentComplete = 0,
        });
        foreach (var t in list)
        {
            if (t.PhaseKey is int pk && made.TryGetValue(pk, out var ph)) made[t.Key].Phase = ph;
            made[t.Key].SetDeps(t.Deps.Where(d => made.ContainsKey(d.Key)).Select(d => new DepLink(made[d.Key], d.Type, d.Lag)));
        }
        return list.Select(t => made[t.Key]).ToList();
    }

    public static List<TaskTemplate> All()
    {
        using var db = new AppDbContext();
        return db.TaskTemplates.OrderBy(t => t.Name).ToList();
    }

    public static void Save(string name, string savedFrom, string json)
    {
        using var db = new AppDbContext();
        var t = db.TaskTemplates.FirstOrDefault(x => x.Name == name) ?? db.TaskTemplates.Add(new TaskTemplate { Name = name }).Entity;
        t.SavedFrom = savedFrom; t.SavedAt = DateTime.Now; t.TasksJson = json;
        db.SaveChanges();
    }

    public static void Delete(int id)
    {
        using var db = new AppDbContext();
        var t = db.TaskTemplates.Find(id);
        if (t != null) { db.TaskTemplates.Remove(t); db.SaveChanges(); }
    }
}
