using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace HandyPaperForces.ViewModels;

public class ProjectEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    public ObservableCollection<Client> Clients { get; } = new();

    private Client? _selectedClient;
    public Client? SelectedClient { get => _selectedClient; set => Set(ref _selectedClient, value); }

    private string _location = "";
    public string Location { get => _location; set => Set(ref _location, value); }

    private DateTime _startDate = DateTime.Today;
    public DateTime StartDate { get => _startDate; set => Set(ref _startDate, value); }

    public string[] StatusOptions { get; } = { "Planning", "Active", "On Hold", "Completed", "Cancelled" };

    private string _status = "Planning";
    public string Status { get => _status; set => Set(ref _status, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    // ---- Tasks / Gantt ----
    public ObservableCollection<ProjectTaskViewModel> Tasks { get; } = new();

    private ProjectTaskViewModel? _selectedTask;
    public ProjectTaskViewModel? SelectedTask { get => _selectedTask; set => Set(ref _selectedTask, value); }

    public RelayCommand AddTaskCommand { get; }
    public RelayCommand EditTaskCommand { get; }
    public RelayCommand RemoveTaskCommand { get; }

    public event Action? TasksChanged;

    // ---- Attachments ----
    public ObservableCollection<AttachmentViewModel> Attachments { get; } = new();
    public RelayCommand AddAttachmentCommand { get; }
    public RelayCommand RemoveAttachmentCommand { get; }
    public RelayCommand OpenAttachmentCommand { get; }

    private AttachmentViewModel? _selectedAttachment;
    public AttachmentViewModel? SelectedAttachment
    {
        get => _selectedAttachment;
        set => Set(ref _selectedAttachment, value);
    }

    public ProjectEditViewModel(int? id)
    {
        _id = id;

        using var db = new AppDbContext();
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);

        if (id is int projectId)
        {
            var p = db.Projects
                .Include(p => p.Tasks)
                .Include(p => p.Attachments)
                .First(p => p.Id == projectId);

            Name = p.Name;
            Location = p.Location;
            StartDate = p.StartDate;
            Status = p.Status;
            Notes = p.Notes;
            if (p.ClientId is int cid) _selectedClient = Clients.FirstOrDefault(c => c.Id == cid);

            var vmById = new Dictionary<int, ProjectTaskViewModel>();
            foreach (var t in p.Tasks)
            {
                var vm = new ProjectTaskViewModel { Id = t.Id, Name = t.Name, StartDate = t.StartDate, DurationDays = t.DurationDays };
                Tasks.Add(vm);
                vmById[t.Id] = vm;
            }
            foreach (var t in p.Tasks)
            {
                if (t.DependsOnTaskId is int depId && vmById.TryGetValue(depId, out var depVm))
                    vmById[t.Id].DependsOn = depVm;
            }

            foreach (var a in p.Attachments.OrderBy(a => a.AddedAt))
                Attachments.Add(new AttachmentViewModel { Id = a.Id, FileName = a.FileName, RelativePath = a.RelativePath, AddedAt = a.AddedAt });
        }

        AddTaskCommand = new RelayCommand(AddTask);
        EditTaskCommand = new RelayCommand(EditTask, () => SelectedTask != null);
        RemoveTaskCommand = new RelayCommand(RemoveTask, () => SelectedTask != null);

        AddAttachmentCommand = new RelayCommand(AddAttachment, () => IsSaved);
        RemoveAttachmentCommand = new RelayCommand(RemoveAttachment, () => SelectedAttachment != null);
        OpenAttachmentCommand = new RelayCommand(OpenAttachment, () => SelectedAttachment != null);
    }

    private void AddTask()
    {
        var task = new ProjectTaskViewModel { DurationDays = 1, StartDate = DateTime.Today };
        var win = new Views.ProjectTaskEditWindow(task, Tasks) { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() == true)
        {
            Tasks.Add(task);
            TasksChanged?.Invoke();
        }
    }

    private void EditTask()
    {
        if (SelectedTask == null) return;
        var win = new Views.ProjectTaskEditWindow(SelectedTask, Tasks) { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() == true)
            TasksChanged?.Invoke();
    }

    private void RemoveTask()
    {
        if (SelectedTask == null) return;
        // Clear anything that depended on this task so we don't leave a dangling reference.
        foreach (var t in Tasks.Where(t => t.DependsOn == SelectedTask))
            t.DependsOn = null;
        Tasks.Remove(SelectedTask);
        TasksChanged?.Invoke();
    }

    public void Save()
    {
        using var db = new AppDbContext();
        Project entity = _id is int id
            ? db.Projects.Include(p => p.Tasks).First(p => p.Id == id)
            : new Project();

        entity.Name = Name.Trim();
        entity.ClientId = SelectedClient?.Id;
        entity.Location = Location.Trim();
        entity.StartDate = StartDate;
        entity.Status = Status;
        entity.Notes = Notes.Trim();

        // Replace tasks wholesale, same pattern used for document line items.
        entity.Tasks.Clear();
        var vmToEntity = new Dictionary<ProjectTaskViewModel, ProjectTask>();
        foreach (var t in Tasks)
        {
            var taskEntity = new ProjectTask { Name = t.Name, StartDate = t.StartDate, DurationDays = t.DurationDays };
            entity.Tasks.Add(taskEntity);
            vmToEntity[t] = taskEntity;
        }

        bool wasNew = _id == null;
        if (wasNew) db.Projects.Add(entity);
        db.SaveChanges(); // assigns Ids to new task entities

        // Second pass: resolve predecessor Ids now that everything has a real Id.
        foreach (var t in Tasks)
        {
            if (t.DependsOn != null && vmToEntity.TryGetValue(t.DependsOn, out var predEntity))
                vmToEntity[t].DependsOnTaskId = predEntity.Id;
        }
        db.SaveChanges();

        if (wasNew) _id = entity.Id;

        ScheduleCascadeService.Recalculate(entity.Id);

        // Reload computed start dates back into the VM collection so the Gantt view reflects the cascade.
        var refreshed = db.ProjectTasks.Where(t => t.ProjectId == entity.Id).ToDictionary(t => t.Id);
        foreach (var t in Tasks)
        {
            if (vmToEntity.TryGetValue(t, out var e) && refreshed.TryGetValue(e.Id, out var fresh))
            {
                t.Id = fresh.Id;
                t.StartDate = fresh.StartDate;
            }
        }

        AddAttachmentCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
        TasksChanged?.Invoke();
    }

    private void AddAttachment()
    {
        if (_id is not int projectId) return;

        var dlg = new OpenFileDialog
        {
            Filter = "PDF and drawing files (*.pdf;*.dwg;*.dxf)|*.pdf;*.dwg;*.dxf|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        var relPath = AttachmentFileService.CopyIntoStorage("projects", projectId, dlg.FileName);

        using var db = new AppDbContext();
        var attachment = new ProjectAttachment
        {
            ProjectId = projectId,
            FileName = Path.GetFileName(dlg.FileName),
            RelativePath = relPath,
            AddedAt = DateTime.Now
        };
        db.ProjectAttachments.Add(attachment);
        db.SaveChanges();

        Attachments.Add(new AttachmentViewModel
        {
            Id = attachment.Id,
            FileName = attachment.FileName,
            RelativePath = attachment.RelativePath,
            AddedAt = attachment.AddedAt
        });
    }

    private void RemoveAttachment()
    {
        if (SelectedAttachment == null) return;
        var result = MessageBox.Show($"Remove attachment \"{SelectedAttachment.FileName}\"?", "Confirm",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.ProjectAttachments.Find(SelectedAttachment.Id);
        if (entity != null)
        {
            AttachmentFileService.Delete(entity.RelativePath);
            db.ProjectAttachments.Remove(entity);
            db.SaveChanges();
        }
        Attachments.Remove(SelectedAttachment);
    }

    private void OpenAttachment()
    {
        if (SelectedAttachment == null) return;
        var full = AttachmentFileService.FullPath(SelectedAttachment.RelativePath);
        if (!File.Exists(full))
        {
            MessageBox.Show("That file could not be found on disk.", "Missing file", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
    }

    public int? SavedProjectId => _id;
}
