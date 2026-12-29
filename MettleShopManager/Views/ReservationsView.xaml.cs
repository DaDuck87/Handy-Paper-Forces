using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ReservationsView : UserControl
{
    public ReservationsView()
    {
        InitializeComponent();
        DataContext = new ReservationsViewModel();
    }
}
