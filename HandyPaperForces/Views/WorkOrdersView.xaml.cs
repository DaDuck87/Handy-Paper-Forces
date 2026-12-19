using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class WorkOrdersView : UserControl
{
    public WorkOrdersView() : this(null) { }

    public WorkOrdersView(int? projectIdFilter)
    {
        InitializeComponent();
        DataContext = new WorkOrdersViewModel(projectIdFilter);
    }
}
