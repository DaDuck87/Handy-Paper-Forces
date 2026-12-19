namespace HandyPaperForces.Models;

// Singleton settings row (always Id == 1). Holds business/letterhead info used
// on printed documents, plus payment-link / QR settings for the "pay now" feature.
public class Company
{
    public int Id { get; set; } = 1;

    public string Name { get; set; } = "Handy Force LLC";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Website { get; set; } = "";
    public string ShopHours { get; set; } = "";

    public byte[]? Logo { get; set; }

    public string PaymentInstructions { get; set; } = "";

    // Click-to-pay link (e.g. PayPal.Me, Venmo, Square invoice link, Stripe payment link, etc.)
    public bool PayLinkEnabled { get; set; }
    public string PayLinkUrl { get; set; } = "";
}
