using System;

namespace MettleShopManager.ViewModels;

public class DashboardTaskRow
{
    public string ProjectName { get; set; } = "";
    public string TaskName { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}
