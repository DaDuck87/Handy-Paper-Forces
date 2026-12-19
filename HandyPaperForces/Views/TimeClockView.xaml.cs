using System.Windows.Controls;
using HandyPaperForces.Controls;
using HandyPaperForces.ViewModels;
using System.Linq;

namespace HandyPaperForces.Views;

public partial class TimeClockView : UserControl
{
    public TimeClockView()
    {
        InitializeComponent();
        var vm = new TimeClockViewModel();
        DataContext = vm;
        vm.Reloaded += () => Draw(vm);
        Draw(vm);
    }

    private void Draw(TimeClockViewModel vm)
    {
        WeekBars.Render(vm.LastSevenDays.Select(x => (x.Label, x.Value)), LineChart.Palette[0]);
    }
}
