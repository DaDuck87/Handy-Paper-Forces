using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class MileageView : UserControl
{
    public MileageView()
    {
        InitializeComponent();
        DataContext = new MileageViewModel();
    }
}
