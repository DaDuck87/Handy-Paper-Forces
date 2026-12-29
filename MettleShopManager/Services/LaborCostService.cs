using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

/// <summary>
/// Job labor rates, same rule as the original app: on each job (project, or work order when it has
/// no project) the first employee to log time is charged at "first person" rate and everyone else
/// at "each additional person" rate (Settings > General). Payroll is separate and always uses
/// the employee's own pay rate.
/// </summary>
public static class LaborCostService
{
    public static Dictionary<int, decimal> BuildRates(IEnumerable<TimeClockEntry> entries, IEnumerable<WorkOrder> workOrders, Company co)
    {
        var r1 = co.LaborRate1 > 0 ? co.LaborRate1 : 85m;
        var r2 = co.LaborRate2 >= 0 && co.LaborRate2 != 0 ? co.LaborRate2 : 50m;
        var woProject = workOrders.ToDictionary(w => w.Id, w => w.ProjectId);
        var rates = new Dictionary<int, decimal>();
        var firstOnJob = new Dictionary<string, int>();
        foreach (var t in entries.OrderBy(t => t.ClockIn).ThenBy(t => t.Id))
        {
            var key = JobKey(t, woProject);
            if (!firstOnJob.ContainsKey(key)) firstOnJob[key] = t.EmployeeId;
            rates[t.Id] = firstOnJob[key] == t.EmployeeId ? r1 : r2;
        }
        return rates;
    }

    public static string JobKey(TimeClockEntry t, IDictionary<int, int?> woProject)
    {
        int? project = t.ProjectId;
        if (project == null && t.WorkOrderId is int w && woProject.TryGetValue(w, out var p)) project = p;
        if (project != null) return "P" + project;
        if (t.WorkOrderId != null) return "W" + t.WorkOrderId;
        return "";
    }

    public static string JobLabel(TimeClockEntry t)
    {
        if (t.WorkOrder != null)
            return $"WO WO:{t.WorkOrder.Number}" + (t.WorkOrder.Client != null ? $" · {t.WorkOrder.Client.Name}" : "");
        if (t.Project != null) return $"Project: {t.Project.Name}";
        return "No job";
    }
}
