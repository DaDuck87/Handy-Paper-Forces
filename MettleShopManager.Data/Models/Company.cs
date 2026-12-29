namespace MettleShopManager.Models;

// Singleton settings row (always Id == 1). Holds business/letterhead info used
// on printed documents, plus payment-link / QR settings for the "pay now" feature.
public class Company
{
    public int Id { get; set; } = 1;

    public string Name { get; set; } = "";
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

    // Uploaded payment QR image (e.g. a Zelle/Venmo QR). When set, it is printed on
    // invoices instead of the QR generated from the pay link.
    public byte[]? PayQrImage { get; set; }

    // Money / rates
    public decimal TaxSetAsidePct { get; set; } = 25m;      // % of net cash to set aside for taxes
    public decimal MileageRate { get; set; } = 0.67m;      // default $/mile for new mileage entries
    public decimal LaborRate1 { get; set; }                // job labor: first person on a job ($/hr)
    public decimal LaborRate2 { get; set; }                // job labor: each additional person ($/hr)

    // Structured shop hours (used to schedule project tasks on working days only)
    public bool ShopHoursEnabled { get; set; }
    public string ShopOpen { get; set; } = "07:00";
    public string ShopClose { get; set; } = "15:30";
    public string WorkingDays { get; set; } = "0111110";   // Sun..Sat, '1' = working day

    /// <summary>First day of the pay week overtime is counted in (0 = Sunday). Set on the Payroll Runs page.</summary>
    public System.DayOfWeek PayWeekStart { get; set; }

    // Owner recovery key (PBKDF2 hash, same format as passwords). Empty = none set.
    public string RecoveryKeyHash { get; set; } = "";
    // Wrong recovery keys in a row and the lockout they caused.
    public int RecoveryFailures { get; set; }
    public System.DateTime? RecoveryLockedUntil { get; set; }

    // Shared data: the one PC (and Windows account) that makes the daily backup, and when it last did.
    public string BackupPc { get; set; } = "";
    public System.DateTime? LastAutoBackupAt { get; set; }
    // Key made from the backup password (BackupCrypto.Key text). Empty = backups are plain zips.
    public string BackupKey { get; set; } = "";

    // Set once the original app's system types + component list have been preloaded.
    public bool SystemsSeeded { get; set; }
    /// <summary>Dashboard cards the admin turned off (comma-separated keys).</summary>
    public string DashboardHidden { get; set; } = "";
    /// <summary>Dashboard banner text the admin can change (blank = the built-in wording).</summary>
    public string BannerLabel { get; set; } = "";
    public string BannerLine1 { get; set; } = "";
    public string BannerLine2 { get; set; } = "";
    public string BannerSubtitle { get; set; } = "";
    public bool BannerHidden { get; set; }
}
