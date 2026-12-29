using System;

namespace MettleShopManager.Models;

public class Client : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    public string Company { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string DisplayName { get; set; } = "";   // "Name shown on documents" (defaults to the company)
    public string Notes { get; set; } = "";
    public string Name => !string.IsNullOrWhiteSpace(DisplayName) ? DisplayName : !string.IsNullOrWhiteSpace(Company) ? Company : Contact;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
