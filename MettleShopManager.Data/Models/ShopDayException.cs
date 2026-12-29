using System;

namespace MettleShopManager.Models;

/// <summary>A date that differs from the shop's normal week: a day off (holiday, shutdown) or a day
/// with its own hours (e.g. 8:00-12:00 on New Year's Eve, or a Saturday worked).</summary>
public class ShopDayException
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public bool Closed { get; set; } = true;
    /// <summary>Opening and closing time ("08:00", "12:00") when the shop is open that day.</summary>
    public string Open { get; set; } = "";
    public string Close { get; set; } = "";
    public string Note { get; set; } = "";
}
