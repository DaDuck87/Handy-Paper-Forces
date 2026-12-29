using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;

namespace MettleShopManager.ViewModels;

/// <summary>
/// Lists unbilled, billable expenses for one client so they can be picked and added as line
/// items on the invoice being edited (the Expense <-> Invoice billing sync).
/// </summary>
public class ExpensePickerViewModel : ViewModelBase
{
    public ObservableCollection<ExpensePickerItemViewModel> Expenses { get; } = new();

    public ExpensePickerViewModel(int clientId)
    {
        using var db = new AppDbContext();
        foreach (var e in db.Expenses
                     .Where(e => e.Billable && !e.IsBilled && e.ClientId == clientId)
                     .OrderBy(e => e.Date))
        {
            Expenses.Add(new ExpensePickerItemViewModel
            {
                Id = e.Id,
                Date = e.Date,
                Description = e.Description,
                Amount = e.Amount
            });
        }
    }
}
