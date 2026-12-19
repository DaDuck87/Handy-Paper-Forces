using System;

namespace HandyPaperForces.ViewModels;

public class ProjectTaskViewModel : ViewModelBase
{
    public int Id { get; set; }

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private DateTime _startDate = DateTime.Today;
    public DateTime StartDate { get => _startDate; set => Set(ref _startDate, value); }

    private int _durationDays = 1;
    public int DurationDays { get => _durationDays; set => Set(ref _durationDays, value); }

    private ProjectTaskViewModel? _dependsOn;
    public ProjectTaskViewModel? DependsOn { get => _dependsOn; set => Set(ref _dependsOn, value); }

    public DateTime EndDate => HandyPaperForces.Models.ShopCalendar.EndDate(StartDate, DurationDays);

    /// <summary>Set when the task came from an assembly added to the project.</summary>
    public ProjectAssemblyItem? FromAssembly { get; set; }
    public string AssemblyLabel => FromAssembly?.ToString() ?? "";

    public string DependsOnLabel => DependsOn == null ? "" : $"After: {DependsOn.Name}";
}
