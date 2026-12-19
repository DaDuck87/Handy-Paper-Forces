using System;

namespace HandyPaperForces.Models;

public class Client
{
    public int Id { get; set; }
    public string Company { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
