using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>First account, sign-in, users, the recovery key; clients and vendors; edit conflicts.</summary>
public class AccountsTests : TestDb
{
    [Fact, Trait("MSM", "MSM-010")]
    public void First_start_creates_the_owner_admin_account()
    {
        var vm = new LoginViewModel();
        Assert.True(vm.IsFirstRun);
        vm.Username = "  Owner  ";
        Assert.Null(vm.CreateFirstAdmin("short", "short"));
        Assert.Contains("8 characters", vm.ErrorText);
        Assert.Null(vm.CreateFirstAdmin("longenough1", "different1"));
        Assert.Contains("match", vm.ErrorText);
        var u = vm.CreateFirstAdmin("longenough1", "longenough1");
        Assert.NotNull(u);
        Assert.Equal("Owner", u!.Username);
        Assert.Equal("Admin", u.Role);
        Assert.False(new LoginViewModel().IsFirstRun);
        using var db = Db();
        Assert.DoesNotContain("longenough1", db.Users.Single().PasswordHash); // only a hash is stored
    }

    [Theory, Trait("MSM", "MSM-013")]
    [InlineData("owner", "correct horse", true)]
    [InlineData("OWNER", "correct horse", true)]   // usernames ignore case
    [InlineData(" owner ", "correct horse", true)] // and surrounding spaces
    [InlineData("owner", "Correct horse", false)]  // passwords don't
    [InlineData("owner", "", false)]
    [InlineData("owner", "   ", false)]
    [InlineData("", "correct horse", false)]
    [InlineData("nobody", "correct horse", false)]
    public void Sign_in_accepts_only_the_right_password(string user, string pw, bool ok)
    {
        AddUser("Owner");
        var vm = new LoginViewModel { Username = user };
        var result = vm.TryLogin(pw);
        Assert.Equal(ok, result != null);
        if (!ok) Assert.Equal("Incorrect username or password.", vm.ErrorText); // never says which part was wrong
    }

    [Fact, Trait("MSM", "MSM-013")]
    public void Inactive_user_cannot_sign_in()
    {
        AddUser("Gone", active: false);
        Assert.Null(new LoginViewModel { Username = "Gone" }.TryLogin("correct horse"));
    }

    [Fact, Trait("MSM", "MSM-014")]
    public void Five_wrong_passwords_lock_the_account_then_it_unlocks()
    {
        AddUser("Owner");
        var vm = new LoginViewModel { Username = "Owner" };
        for (int i = 0; i < 5; i++) Assert.Null(vm.TryLogin("wrong password"));
        Assert.Contains("Too many wrong tries", vm.ErrorText);
        Assert.Null(vm.TryLogin("correct horse")); // even the right password waits out the lock
        using (var db = Db()) { var u = db.Users.Single(); u.LockedUntil = DateTime.Now.AddSeconds(-1); db.SaveChanges(); }
        Assert.NotNull(vm.TryLogin("correct horse"));
        using (var db = Db()) { Assert.Equal(0, db.Users.Single().FailedLogins); Assert.Contains(db.ActivityLog, a => a.Text.StartsWith("Account locked")); }
    }

    [Fact, Trait("MSM", "MSM-016")]
    public void The_last_active_admin_cannot_be_demoted_or_deactivated()
    {
        var admin = AddUser("Owner");
        CurrentSession.CurrentUser = admin;
        using (var db = Db())
        {
            var vm = new UserEditViewModel(db.Users.Single()) { Role = "Standard" };
            Assert.Contains("At least one active Admin", vm.Save("", ""));
            vm = new UserEditViewModel(db.Users.Single()) { Active = false };
            Assert.NotNull(vm.Save("", ""));
        }
        var second = AddUser("Second");
        using (var db = Db())
        {
            var vm = new UserEditViewModel(db.Users.Single(u => u.Id == admin.Id)) { Active = false };
            Assert.Contains("can't deactivate the account you're signed in with", vm.Save("", ""));
            var vm2 = new UserEditViewModel(db.Users.Single(u => u.Id == second.Id)) { Role = "Standard" };
            Assert.Null(vm2.Save("", "")); // another admin remains, so this is fine
        }
    }

    [Fact, Trait("MSM", "MSM-017"), Trait("MSM", "MSM-015")]
    public void Users_are_created_edited_deactivated_and_reactivated_by_an_admin_only()
    {
        var admin = AddUser("Owner");
        var staff = AddUser("Staff", role: "Standard");
        CurrentSession.CurrentUser = staff;
        Assert.Contains("Only an Admin", new UserEditViewModel(new User()) { Username = "Sneaky" }.Save("password123", "password123"));
        CurrentSession.CurrentUser = admin;
        var create = new UserEditViewModel(new User()) { Username = "Tim", Role = "Standard" };
        Assert.Equal("Password is required for a new user.", create.Save("", ""));
        Assert.Contains("8 characters", create.Save("short", "short"));
        Assert.Null(create.Save("timspassword", "timspassword"));
        Assert.Equal("That username is already taken.", new UserEditViewModel(new User()) { Username = "TIM" }.Save("timspassword", "timspassword"));
        User tim; using (var db = Db()) tim = db.Users.Single(u => u.Username == "Tim");
        Assert.Null(new UserEditViewModel(tim) { Active = false }.Save("", ""));
        Assert.Null(new LoginViewModel { Username = "Tim" }.TryLogin("timspassword"));
        using (var db = Db()) tim = db.Users.Single(u => u.Username == "Tim");
        Assert.Null(new UserEditViewModel(tim) { Active = true }.Save("newpassword9", "newpassword9"));
        Assert.NotNull(new LoginViewModel { Username = "Tim" }.TryLogin("newpassword9"));
    }

    [Fact, Trait("MSM", "MSM-018")]
    public void Recovery_key_resets_an_admin_password_and_wrong_keys_lock_it()
    {
        AddUser("Owner"); AddUser("Staff", role: "Standard");
        Assert.Equal("No recovery key has been set up for this company.", RecoveryService.ResetPassword("Owner", "x", "newpassword1", "newpassword1"));
        var key = RecoveryService.CreateKey();
        Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}-[A-Z2-9]{4}-[A-Z2-9]{4}$", key);
        Assert.Equal("That recovery key isn't right.", RecoveryService.ResetPassword("Owner", "AAAA-BBBB-CCCC-DDDD", "newpassword1", "newpassword1"));
        Assert.Equal("No Admin account with that username.", RecoveryService.ResetPassword("Staff", key, "newpassword1", "newpassword1"));
        Assert.Contains("8 characters", RecoveryService.ResetPassword("Owner", key, "short", "short"));
        Assert.Null(RecoveryService.ResetPassword("owner", key.ToLower().Replace("-", " "), "newpassword1", "newpassword1")); // case/spacing forgiven
        Assert.NotNull(new LoginViewModel { Username = "Owner" }.TryLogin("newpassword1"));
        // rotating: the old key stops working
        var newKey = RecoveryService.CreateKey();
        Assert.Equal("That recovery key isn't right.", RecoveryService.ResetPassword("Owner", key, "another12", "another12"));
        Assert.Null(RecoveryService.ResetPassword("Owner", newKey, "another12", "another12"));
        // five wrong keys lock the reset
        for (int i = 0; i < 5; i++) RecoveryService.ResetPassword("Owner", "WRONG-WRONG", "another12", "another12");
        Assert.Contains("Too many wrong tries", RecoveryService.ResetPassword("Owner", newKey, "another12", "another12"));
        using var db2 = Db();
        Assert.DoesNotContain(newKey, db2.Companies.Single().RecoveryKeyHash);
    }

    [Fact, Trait("MSM", "MSM-034")]
    public void Clients_are_created_edited_and_deleted_to_the_trash()
    {
        var vm = new ClientEditViewModel(new Client()) { Company = " Northwind Displays Inc ", Contact = "Ann", Email = "ann@nwd.example", Phone = "631-555-0100" };
        Assert.True(vm.Save());
        Client c; using (var db = Db()) c = db.Clients.Single();
        Assert.Equal("Northwind Displays Inc", c.Company);
        var edit = new ClientEditViewModel(c) { Phone = "631-555-0199" };
        Assert.True(edit.Save());
        using (var db = Db()) { Assert.Equal("631-555-0199", db.Clients.Single().Phone); db.Clients.Remove(db.Clients.Single()); db.SaveChanges(); Assert.Single(db.Trash); }
    }

    [Fact, Trait("MSM", "MSM-036")]
    public void Client_totals_match_their_invoices_and_payments()
    {
        int cid; using (var db = Db()) { var c = new Client { Company = "Contoso" }; db.Clients.Add(c); db.SaveChanges(); cid = c.Id; }
        AddDoc(DocType.Invoice, 2612001, "Contoso", rate: 1000, clientId: cid, payments: new[] { 400m });
        AddDoc(DocType.Invoice, 2612002, "Contoso", rate: 250.50m, clientId: cid);
        AddDoc(DocType.Estimate, 2612001, "Contoso", rate: 9999, clientId: cid);
        using var db2 = Db();
        var docs = db2.Documents.Include(d => d.Items).Include(d => d.Payments).Where(d => d.ClientId == cid).ToList();
        var invoices = docs.Where(d => d.Type == DocType.Invoice).ToList();
        Assert.Equal(1250.50m, invoices.Sum(d => d.Total));
        Assert.Equal(400m, invoices.Sum(d => d.AmountPaid));
        Assert.Equal(850.50m, invoices.Sum(d => d.Balance));
        var statement = StatementPdfBuilder.Text(db2.Clients.Find(cid)!, invoices.Where(d => d.Balance > 0).ToList(), db2.Companies.Find(1)!);
        Assert.Contains("$850.50", statement);
    }

    [Fact, Trait("MSM", "MSM-037")]
    public void Vendors_are_created_edited_and_names_kept_unique()
    {
        Assert.True(new VendorEditViewModel(new Vendor()) { Name = "Steel Supply", Is1099Subcontractor = true }.Save());
        Assert.Equal("A vendor with that name already exists.", new VendorEditViewModel(new Vendor()) { Name = "steel supply" }.Validate());
        Vendor v; using (var db = Db()) v = db.Vendors.Single();
        Assert.True(new VendorEditViewModel(v) { Terms = "Net 30" }.Save());
        using var db2 = Db();
        Assert.Equal("Net 30", db2.Vendors.Single().Terms);
        Assert.True(db2.Vendors.Single().Is1099Subcontractor);
    }

    [Theory, Trait("MSM", "MSM-038")]
    [InlineData("ann@nwd.example", "631-555-0100", 0)]
    [InlineData("ann@nwd.example; bob@csi.example", "(631) 555 0100 x12", 0)]
    [InlineData("ann at csi", "631-555-0100", 1)]
    [InlineData("ann@csi", "555", 2)]
    [InlineData("", "", 0)]
    public void Contact_details_that_look_mistyped_are_flagged(string email, string phone, int problems)
        => Assert.Equal(problems, ContactCheck.Problems(email, phone).Count);

    [Fact, Trait("MSM", "MSM-029")]
    public void Saving_over_someone_elses_change_asks_first()
    {
        Assert.True(new ClientEditViewModel(new Client()) { Company = "Shared" }.Save());
        Client c; using (var db = Db()) c = db.Clients.Single();
        var mine = new ClientEditViewModel(c) { Phone = "mine" };
        // another PC saves the same client meanwhile
        using (var db = Db())
        {
            var other = db.Clients.Single(); other.Notes = "theirs";
            db.SaveChanges();
            db.Database.ExecuteSqlRaw("UPDATE Clients SET ChangedSession = 'otherpc', ChangedBy = 'Tim on OFFICE-PC'");
        }
        EditConflict.AnswerOverwrite = false;
        Assert.False(mine.Save());
        Assert.Equal(1, EditConflict.Asked);
        using (var db = Db()) Assert.Equal("", db.Clients.Single().Phone);
        EditConflict.AnswerOverwrite = true;
        Assert.True(mine.Save());
        using (var db = Db()) Assert.Equal("mine", db.Clients.Single().Phone);
    }
}
