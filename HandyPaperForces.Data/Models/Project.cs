using System;
using System.Collections.Generic;

namespace HandyPaperForces.Models;

public class Project
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    public string Location { get; set; } = "";
    public DateTime StartDate { get; set; } = DateTime.Today;
    public string Status { get; set; } = "Planning"; // Planning, Active, On Hold, Completed, Cancelled
    public string Notes { get; set; } = "";
    public decimal ContractValue { get; set; }

    public List<ProjectTask> Tasks { get; set; } = new();
    public List<ProjectAttachment> Attachments { get; set; } = new();
    public List<ProjectAssembly> Assemblies { get; set; } = new();
    public List<ProjectComponent> Components { get; set; } = new();
}
