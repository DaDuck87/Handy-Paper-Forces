using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class VendorsView : UserControl
{
    public VendorsView()
    {
        InitializeComponent();
        DataContext = new VendorsViewModel();
    }
}
