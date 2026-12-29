using System;

namespace MettleShopManager.ViewModels;

public class SearchResultRow
{
    public string TypeLabel { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";

    private Action _openAction = () => { };
    public Action OpenAction
    {
        get => _openAction;
        set { _openAction = value; OpenCommand = new RelayCommand(_openAction); }
    }

    public RelayCommand OpenCommand { get; private set; } = new RelayCommand(() => { });
}
