using System.Windows.Controls;
using MettleShopManager.Controls;
using MettleShopManager.ViewModels;
using System.Linq;

namespace MettleShopManager.Views;

public partial class TimeClockView : UserControl
{
    public TimeClockView()
    {
        InitializeComponent();
        if (!Services.PageAccess.CanSeeLaborCost)
            JobCostColumn.Visibility = LogCostColumn.Visibility = System.Windows.Visibility.Collapsed;
        if (!Services.PageAccess.CanManageTime)
            ManualPanel.Visibility = CancelChangeButton.Visibility = LogButtons.Visibility = PeopleColumn.Visibility = System.Windows.Visibility.Collapsed;
        var vm = new TimeClockViewModel();
        DataContext = vm;
        vm.Reloaded += () => Draw(vm);
        Draw(vm);
    }

    private void Draw(TimeClockViewModel vm)
    {
        WeekBars.Render(vm.LastSevenDays.Select(x => (x.Label, x.Value)), LineChart.Palette[0], "0.00 h");
    }
}
