using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;
using MettleShopManager.Views;

namespace MettleShopManager.Services;

/// <summary>Opens a record's window only if the signed-in person's role may open that kind of record.
/// Every record window is opened through <see cref="ShowRecord"/>, so a link from another page, a list
/// or the search can't get around the pages a role was given.</summary>
public static class RecordAccess
{
    private static string? KindOf(Window w) => w switch
    {
        DocumentEditWindow { DataContext: DocumentEditViewModel d } => d.Type == DocType.Invoice ? "Invoice" : "Estimate",
        ClientEditWindow or ClientDetailWindow => "Client",
        VendorEditWindow or VendorDetailWindow => "Vendor",
        WorkOrderEditWindow => "Work Order",
        ProjectEditWindow => "Project",
        PurchaseOrderEditWindow => "Purchase Order",
        RfqEditWindow => "RFQ",
        RfiEditWindow => "RFI",
        ChangeOrderEditWindow => "Change Order",
        PartEditWindow => "Part",
        HousePartEditWindow => "House Part",
        EmployeeEditWindow or EmployeeDetailWindow => "Employee",
        ExpenseEditWindow => "Expense",
        FabricationComponentEditWindow => "Component",
        AssemblyEditWindow => "Assembly",
        TimeEstimateEditWindow => "Time Estimate",
        PayrollRunEditWindow => "Payroll Run",
        MileageEditWindow => "Mileage",
        TimeClockEntryEditWindow => "Time Clock Entry",
        _ => null,
    };

    /// <summary>ShowDialog for a record window. Says so and returns false when the role can't open it.</summary>
    public static bool? ShowRecord(this Window w)
    {
        if (KindOf(w) is string kind && !PageAccess.CanOpenRecord(kind))
        {
            w.Close();
            MessageBox.Show($"Your role can't open this ({kind.ToLowerInvariant()}). An Admin can add the page under Team > Roles.", "No access",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }
        return w.ShowDialog();
    }
}
