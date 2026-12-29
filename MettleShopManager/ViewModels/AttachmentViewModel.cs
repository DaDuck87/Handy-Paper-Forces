using System;

namespace MettleShopManager.ViewModels;

public class AttachmentViewModel : ViewModelBase
{
    public int Id { get; set; }
    public string FileName { get; set; } = "";
    public string Category { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public DateTime AddedAt { get; set; }
}
