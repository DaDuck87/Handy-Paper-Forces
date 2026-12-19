using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class PurchaseOrdersView : UserControl
{
    public PurchaseOrdersView()
    {
        InitializeComponent();
        DataContext = new PurchaseOrdersViewModel();
    }
}
