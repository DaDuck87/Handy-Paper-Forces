using System.Windows.Controls;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class DocumentListView : UserControl
{
    public DocumentListView(DocType type)
    {
        InitializeComponent();
        DataContext = new DocumentListViewModel(type);
    }

    // Parameterless constructor required by the XAML designer/compiler; not used at runtime.
    public DocumentListView() : this(DocType.Invoice)
    {
    }
}
