using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

public class WorkOrderEditViewModel : ViewModelBase
{
    private readonly int? _id;

    public int Number { get; }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    public ObservableCollection<Client> Clients { get; } = new();

    private Client? _selectedClient;
    public Client? SelectedClient { get => _selectedClient; set => Set(ref _selectedClient, value); }

    // "No project" is represented as a null entry at the front of this list.
    public ObservableCollection<Project> Projects { get; } = new();

    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }

    private string _job = "";
    public string Job { get => _job; set => Set(ref _job, value); }

    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    public string[] StatusOptions { get; } = { "Open", "In Progress", "Completed", "Cancelled" };

    private string _status = "Open";
    public string Status { get => _status; set => Set(ref _status, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    private DateTime? _scheduledDate;
    public DateTime? ScheduledDate { get => _scheduledDate; set => Set(ref _scheduledDate, value); }

    private string _assignedTo = "";
    public string AssignedTo { get => _assignedTo; set => Set(ref _assignedTo, value); }

    public WorkOrderEditViewModel(int? id, int? presetProjectId)
    {
        _id = id;

        using var db = new AppDbContext();
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);

        foreach (var p in db.Projects.OrderBy(p => p.Name))
            Projects.Add(p);

        if (id is int woId)
        {
            var wo = db.WorkOrders.First(w => w.Id == woId);
            Number = wo.Number;
            Date = wo.Date;
            Job = wo.Job;
            Description = wo.Description;
            Status = wo.Status;
            Notes = wo.Notes;
            ScheduledDate = wo.ScheduledDate;
            AssignedTo = wo.AssignedTo;
            if (wo.ClientId is int cid) _selectedClient = Clients.FirstOrDefault(c => c.Id == cid);
            if (wo.ProjectId is int pid) _selectedProject = Projects.FirstOrDefault(p => p?.Id == pid);
        }
        else
        {
            var max = db.WorkOrders.Select(w => (int?)w.Number).Max() ?? 2999;
            Number = max + 1;
            if (presetProjectId is int preset)
                _selectedProject = Projects.FirstOrDefault(p => p?.Id == preset);
        }
    }

    public void Save()
    {
        using var db = new AppDbContext();
        WorkOrder entity = _id is int id ? db.WorkOrders.First(w => w.Id == id) : new WorkOrder { Number = Number };

        entity.Date = Date;
        entity.ClientId = SelectedClient?.Id;
        entity.ProjectId = SelectedProject?.Id;
        entity.Job = Job.Trim();
        entity.Description = Description.Trim();
        entity.Status = Status;
        entity.ScheduledDate = ScheduledDate;
        entity.AssignedTo = AssignedTo.Trim();
        entity.Notes = Notes.Trim();

        if (_id == null) db.WorkOrders.Add(entity);
        db.SaveChanges();
    }
}
