using System;

namespace MettleShopManager.Models;

/// <summary>A saved set of project tasks (old app: Tasks &amp; Gantt "Save as template" / "Use as template").</summary>
public class TaskTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SavedFrom { get; set; } = "";
    public DateTime SavedAt { get; set; } = DateTime.Now;
    /// <summary>JSON list of tasks with offsets in days from the first task's start.</summary>
    public string TasksJson { get; set; } = "[]";
}
