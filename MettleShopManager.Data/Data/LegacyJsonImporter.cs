using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Data;

/// <summary>
/// Reads a backup made by the earlier version of Mettle Shop Manager (the .json files named
/// mettle-shop-manager-YYYY-MM-DD.json, or the "Back up data" download) into this database.
/// The caller is expected to have emptied the business tables first (users are never touched).
/// Every lookup is forgiving: missing fields get sensible defaults, numbers stored as text are parsed.
/// </summary>
public class LegacyJsonImporter
{
    public Dictionary<string, int> Counts { get; } = new();
    public List<string> Notes { get; } = new();

    private static readonly Dictionary<string, decimal> Tax = new()
    { ["No Tax"] = 0, ["NYS Tax"] = 4, ["Suffolk Tax"] = 4.75m, ["NYS + Suffolk Taxes"] = 8.75m };

    /// <summary>True when the file looks like an old-app backup.</summary>
    public static bool LooksLikeLegacy(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var r = doc.RootElement;
            return r.ValueKind == JsonValueKind.Object &&
                   new[] { "docs", "clients", "expenses", "projects", "workOrders", "company", "parts" }.Any(k => r.TryGetProperty(k, out _));
        }
        catch { return false; }
    }

    // ---------- tolerant readers ----------
    private static JsonElement? P(JsonElement e, string k)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind != JsonValueKind.Null && v.ValueKind != JsonValueKind.Undefined ? v : null;
    private static string S(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
            if (P(e, k) is JsonElement v)
                return v.ValueKind switch
                {
                    JsonValueKind.String => v.GetString() ?? "",
                    JsonValueKind.Number => v.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => "",
                };
        return "";
    }
    private static decimal N(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
            if (P(e, k) is JsonElement v)
            {
                if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return d;
                if (v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString()?.Replace("$", "").Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out d)) return d;
            }
        return 0;
    }
    private static bool B(JsonElement e, string k, bool def = false)
        => P(e, k) is JsonElement v ? v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && v.GetString() == "true") || (v.ValueKind == JsonValueKind.Number && v.GetDecimal() != 0) : def;
    private static DateTime? Dt(JsonElement e, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (P(e, k) is not JsonElement v) continue;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var ms) && ms > 100000000000)
                return DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
            var s = v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            if (string.IsNullOrWhiteSpace(s)) continue;
            if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
            if ((s.EndsWith("Z") || s.Contains('+')) && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var off)) return off.LocalDateTime;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
        }
        return null;
    }
    private static IEnumerable<JsonElement> A(JsonElement e, string k)
        => P(e, k) is JsonElement v && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();
    private static JsonElement O(JsonElement e, string k)
        => P(e, k) is JsonElement v && v.ValueKind == JsonValueKind.Object ? v : default;
    private static int? Num(string s)
    {
        var digits = new string(s.Where(char.IsDigit).ToArray());
        return digits.Length is > 0 and <= 9 ? int.Parse(digits) : null;
    }
    private static byte[]? DataUrl(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var i = s.IndexOf("base64,", StringComparison.Ordinal);
        try { return Convert.FromBase64String(i >= 0 ? s[(i + 7)..] : s); } catch { return null; }
    }
    private void Count(string k, int n = 1) => Counts[k] = (Counts.TryGetValue(k, out var c) ? c : 0) + n;

    /// <summary>Hands out unique numbers per series: the old number's digits when free, else the next one.</summary>
    private class Numbers
    {
        private readonly HashSet<int> _used = new();
        private int _max;
        public Numbers(int start) { _max = start; }
        public int Take(string old)
        {
            var n = Num(old);
            if (n is int v && v > 0 && _used.Add(v)) { _max = Math.Max(_max, v); return v; }
            _max++;
            while (!_used.Add(_max)) _max++;
            return _max;
        }
    }

    public void Import(string jsonPath, string filesFolder)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
        var r = doc.RootElement;
        using var db = new AppDbContext { SuppressTracking = true };

        // ---------- company ----------
        if (P(r, "company") is JsonElement co && co.ValueKind == JsonValueKind.Object)
        {
            var c = db.Companies.Find(1) ?? db.Companies.Add(new Company { Id = 1 }).Entity;
            if (S(co, "name") is { Length: > 0 } nm) c.Name = nm;
            c.Address = S(co, "address"); c.Phone = S(co, "phone"); c.Email = S(co, "email");
            if (P(co, "taxPct") != null) c.TaxSetAsidePct = N(co, "taxPct");
            if (P(co, "mileageRate") != null) c.MileageRate = N(co, "mileageRate");
            if (P(co, "laborRate1") != null) c.LaborRate1 = N(co, "laborRate1");
            if (P(co, "laborRate2") != null) c.LaborRate2 = N(co, "laborRate2");
            c.PaymentInstructions = S(co, "payInstructions");
            if (DataUrl(S(co, "logo")) is byte[] logo) c.Logo = logo;
            if (DataUrl(S(co, "payQr")) is byte[] qr) c.PayQrImage = qr;
            Count("Company information");
        }

        // ---------- clients ----------
        var clientsByName = new Dictionary<string, Client>(StringComparer.OrdinalIgnoreCase);
        Client? ClientFor(JsonElement cust)
        {
            if (cust.ValueKind != JsonValueKind.Object) return null;
            var name = (S(cust, "name") is { Length: > 0 } n ? n : S(cust, "company") is { Length: > 0 } c2 ? c2 : S(cust, "contact")).Trim();
            if (name.Length == 0) return null;
            if (clientsByName.TryGetValue(name, out var found)) return found;
            var cl = new Client
            {
                Company = S(cust, "company") is { Length: > 0 } cc ? cc : name, DisplayName = name, Contact = S(cust, "contact"),
                Address = S(cust, "address"), Phone = S(cust, "phone"), Email = S(cust, "email"), Notes = S(cust, "notes"),
            };
            db.Clients.Add(cl);
            clientsByName[name] = cl;
            Count("Clients");
            return cl;
        }
        foreach (var c in A(r, "clients")) ClientFor(c);

        // ---------- vendors (suppliers) ----------
        var vendorsById = new Dictionary<string, Vendor>();
        var vendorsByName = new Dictionary<string, Vendor>(StringComparer.OrdinalIgnoreCase);
        Vendor? VendorNamed(string name, JsonElement? info = null)
        {
            name = name.Trim();
            if (name.Length == 0) return null;
            if (vendorsByName.TryGetValue(name, out var v)) return v;
            v = new Vendor { Name = name };
            if (info is JsonElement i)
            { v.Contact = S(i, "contact"); v.Phone = S(i, "phone"); v.Email = S(i, "email"); v.Address = S(i, "address"); }
            db.Vendors.Add(v);
            vendorsByName[name] = v;
            Count("Vendors");
            return v;
        }
        foreach (var s in A(r, "suppliers"))
        {
            var v = VendorNamed(S(s, "name"));
            if (v == null) continue;
            v.Code = S(s, "code"); v.Contact = S(s, "contact"); v.Email = S(s, "email"); v.Phone = S(s, "phone"); v.Address = S(s, "address");
            v.Terms = S(s, "terms"); v.LeadDays = (int)N(s, "leadDays"); v.Approved = B(s, "approved", true); v.Quality = (int)Math.Clamp(N(s, "quality"), 0, 5);
            v.Notes = S(s, "notes");
            vendorsById[S(s, "id")] = v;
        }

        // ---------- employees ----------
        var empById = new Dictionary<string, Employee>();
        foreach (var e in A(r, "employees"))
        {
            var salary = S(e, "type").Equals("Salary", StringComparison.OrdinalIgnoreCase);
            var emp = new Employee
            {
                Name = S(e, "name"), Phone = S(e, "phone"), Email = S(e, "email"), Address = S(e, "address"), Position = S(e, "position"),
                PayType = salary ? "Salary" : "Hourly", HourlyRate = salary ? 0 : N(e, "rate"), SalaryPerPeriod = salary ? N(e, "rate") : 0,
                CostRate = N(e, "costRate"), HireDate = Dt(e, "hired"), EmergencyContactName = S(e, "emName"), EmergencyContactPhone = S(e, "emPhone"),
                Notes = S(e, "notes"), Active = !S(e, "active").Equals("false"),
            };
            db.Employees.Add(emp);
            empById[S(e, "id")] = emp;
            Count("Employees");
        }

        // ---------- projects ----------
        var projById = new Dictionary<string, Project>();
        var projNums = new Numbers(0);
        foreach (var p in A(r, "projects"))
        {
            var pr = new Project
            {
                Number = projNums.Take(S(p, "number")), Name = S(p, "name") is { Length: > 0 } n ? n : "Project", Client = ClientFor(O(p, "client")),
                Location = S(p, "address"), Status = S(p, "status") is { Length: > 0 } st ? st : "Planning",
                StartDate = Dt(p, "start") ?? DateTime.Today, EndDate = Dt(p, "end"), Notes = S(p, "notes"), ContractValue = N(p, "contract"),
            };
            var sheet = O(p, "sheet");
            if (sheet.ValueKind == JsonValueKind.Object)
            {
                pr.SheetContingency = P(sheet, "contingency") != null ? N(sheet, "contingency") : 5;
                pr.SheetMarkup = P(sheet, "markup") != null ? N(sheet, "markup") : 20;
                int i = 0;
                foreach (var l in A(sheet, "lines"))
                    pr.SheetLines.Add(new ProjectSheetLine
                    {
                        SortOrder = i++, Category = S(l, "category") is { Length: > 0 } cat ? cat : "Materials", Description = S(l, "description"),
                        Qty = P(l, "qty") != null ? N(l, "qty") : 1, Unit = S(l, "unit") is { Length: > 0 } u ? u : "ea", UnitCost = N(l, "cost", "unitCost"),
                    });
            }
            db.Projects.Add(pr);
            projById[S(p, "id")] = pr;
            Count("Projects");
        }
        Project? Proj(JsonElement e) => projById.TryGetValue(S(e, "projectId"), out var pr) ? pr : null;

        // ---------- parts (Buy/Outsource -> Parts, Make -> House Parts) ----------
        var partById = new Dictionary<string, Part>();
        var houseById = new Dictionary<string, HousePart>();
        var makeIds = A(r, "boms").Select(b => S(b, "partId")).ToHashSet();
        foreach (var p in A(r, "parts"))
        {
            var id = S(p, "id");
            var make = S(p, "make");
            if (make.Equals("Make", StringComparison.OrdinalIgnoreCase) || make.Equals("House", StringComparison.OrdinalIgnoreCase))
            {
                var h = new HousePart
                {
                    PartNumber = S(p, "number"), Name = S(p, "desc", "name"), Description = S(p, "desc"), Unit = S(p, "uom") is { Length: > 0 } u ? u : "ea",
                    Revision = S(p, "rev") is { Length: > 0 } rv ? rv : "A", LeadDays = (int)N(p, "leadDays"), ReorderPoint = N(p, "reorderPoint"),
                    SafetyStock = N(p, "safetyStock"), Active = B(p, "active", true), Notes = S(p, "notes"),
                };
                db.HouseParts.Add(h);
                houseById[id] = h;
                Count("House parts");
            }
            else
            {
                var pt = new Part
                {
                    PartNumber = S(p, "number"), Name = S(p, "desc", "name"), Description = S(p, "desc"), Category = S(p, "category"),
                    Unit = S(p, "uom") is { Length: > 0 } u ? u : "ea", Revision = S(p, "rev") is { Length: > 0 } rv ? rv : "A",
                    PartType = make.Equals("Outsource", StringComparison.OrdinalIgnoreCase) ? "Outsource" : "Buy",
                    UnitCost = N(p, "stdCost"), LeadDays = (int)N(p, "leadDays"), ReorderPoint = N(p, "reorderPoint"), SafetyStock = N(p, "safetyStock"),
                    Active = B(p, "active", true), LotTracked = B(p, "lot"), Notes = S(p, "notes"),
                    Vendor = vendorsById.TryGetValue(S(p, "supplierId"), out var v) ? v : null,
                };
                db.Parts.Add(pt);
                partById[id] = pt;
                Count("Parts");
            }
        }
        db.SaveChanges();

        foreach (var b in A(r, "boms"))
        {
            if (!houseById.TryGetValue(S(b, "partId"), out var parent)) continue;
            foreach (var l in A(b, "lines"))
            {
                var cid = S(l, "partId");
                var item = new BomItem
                {
                    HousePartId = parent.Id, Quantity = P(l, "qty") != null ? N(l, "qty") : 1, ScrapPct = N(l, "scrap"), Reference = S(l, "ref"), Note = S(l, "note"),
                };
                if (partById.TryGetValue(cid, out var cp)) item.ComponentPartId = cp.Id;
                else if (houseById.TryGetValue(cid, out var ch)) item.ComponentHousePartId = ch.Id;
                else continue;
                db.BomItems.Add(item);
                Count("Bill of materials lines");
            }
            if (S(b, "rev") is { Length: > 0 } brev) parent.Revision = brev;
            // Released revisions (old "Revision history").
            foreach (var rv in A(b, "revs"))
            {
                var lines = A(rv, "lines").Select(l =>
                {
                    var cid = S(l, "partId");
                    return new
                    {
                        PartId = partById.TryGetValue(cid, out var cp) ? (int?)cp.Id : null,
                        HousePartId = houseById.TryGetValue(cid, out var ch) ? (int?)ch.Id : null,
                        Qty = P(l, "qty") != null ? N(l, "qty") : 1m, ScrapPct = N(l, "scrap"), Reference = S(l, "ref"), Note = S(l, "note"),
                    };
                }).Where(x => x.PartId != null || x.HousePartId != null).ToList();
                db.BomRevisions.Add(new BomRevision
                {
                    HousePartId = parent.Id, Rev = S(rv, "rev") is { Length: > 0 } rr ? rr : "A", Date = Dt(rv, "date") ?? DateTime.Today,
                    LinesJson = System.Text.Json.JsonSerializer.Serialize(lines),
                });
                Count("BOM revisions");
            }
        }

        // ---------- purchase orders ----------
        var poById = new Dictionary<string, PurchaseOrder>();
        var poNums = new Numbers(4999);
        foreach (var o in A(r, "purchaseOrders"))
        {
            var vend = O(o, "vendor");
            var po = new PurchaseOrder
            {
                Number = poNums.Take(S(o, "number")), Date = Dt(o, "date") ?? DateTime.Today, DeliveryDate = Dt(o, "delivery"),
                Status = S(o, "status") is { Length: > 0 } st ? st : "Draft", Shipping = N(o, "shipping"), Notes = S(o, "notes"),
                Vendor = vend.ValueKind == JsonValueKind.Object ? VendorNamed(S(vend, "name"), vend) : null, Project = Proj(o),
            };
            foreach (var it in A(o, "items"))
                po.Items.Add(new PurchaseOrderItem
                {
                    Part = partById.TryGetValue(S(it, "partId"), out var pp) ? pp : null, Category = S(it, "category") is { Length: > 0 } cat ? cat : "Materials",
                    Description = S(it, "description"), Qty = N(it, "qty"), UnitCost = N(it, "unitCost"), QtyReceived = N(it, "received"),
                });
            db.PurchaseOrders.Add(po);
            poById[S(o, "id")] = po;
            Count("Purchase orders");
        }

        // ---------- work orders ----------
        var woById = new Dictionary<string, WorkOrder>();
        var woNums = new Numbers(2999);
        foreach (var w in A(r, "workOrders"))
        {
            var wo = new WorkOrder
            {
                Number = woNums.Take(S(w, "number")), Date = Dt(w, "date") ?? DateTime.Today, ScheduledDate = Dt(w, "scheduled"),
                Status = S(w, "status") is { Length: > 0 } st ? (st == "Open" ? "New" : st) : "New", Priority = S(w, "priority") is { Length: > 0 } pr ? pr : "Normal",
                AssignedTo = S(w, "assignedTo"), Client = ClientFor(O(w, "customer")), Project = Proj(w), Job = S(w, "job"), Description = S(w, "description"),
                Materials = S(w, "materials"), EstimatedHours = N(w, "estHours"), Notes = S(w, "notes"), CompletedOn = Dt(w, "completedOn"), SignedOn = Dt(w, "signedOn"),
            };
            if (DataUrl(S(w, "signature")) is byte[] sig) wo.SignatureImage = sig;
            int i = 0;
            foreach (var t in A(w, "tasks"))
                wo.Tasks.Add(new WorkOrderTask { Text = S(t, "text"), Done = B(t, "done"), SortOrder = i++ });
            var mk = O(w, "makePart");
            if (mk.ValueKind == JsonValueKind.Object && houseById.TryGetValue(S(mk, "partId"), out var hp))
            { wo.MakeHousePart = hp; wo.MakeQty = N(mk, "qty"); wo.MakeReceived = B(mk, "received"); }
            db.WorkOrders.Add(wo);
            woById[S(w, "id")] = wo;
            Count("Work orders");
        }
        db.SaveChanges();

        // Work order photos are stored inside the old backup as images; write them out as files.
        foreach (var w in A(r, "workOrders"))
        {
            if (!woById.TryGetValue(S(w, "id"), out var wo)) continue;
            int i = 0;
            foreach (var ph in A(w, "photos"))
            {
                if (DataUrl(S(ph, "src")) is not byte[] img) continue;
                var ext = S(ph, "src").StartsWith("data:image/png") ? ".png" : ".jpg";
                var rel = Path.Combine("workorders", wo.Id.ToString(), $"imported-{++i}{ext}");
                var full = Path.Combine(filesFolder, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllBytes(full, img);
                db.Add(new WorkOrderPhoto { WorkOrderId = wo.Id, Kind = S(ph, "kind") is { Length: > 0 } k ? k : "Photo", RelativePath = rel, Caption = S(ph, "caption") });
                Count("Work order photos");
            }
        }

        // ---------- invoices and estimates ----------
        var docById = new Dictionary<string, Document>();
        var invNums = new Numbers(1000);
        var estNums = new Numbers(1000);
        foreach (var d in A(r, "docs"))
        {
            var isEst = S(d, "type").Equals("Estimate", StringComparison.OrdinalIgnoreCase);
            var cust = O(d, "customer");
            var taxName = S(d, "tax").Split(" (")[0];
            var status = S(d, "status") is { Length: > 0 } st ? (st == "Accepted" ? "Approved" : st) : "Draft";
            var dd = new Document
            {
                Type = isEst ? DocType.Estimate : DocType.Invoice, Number = (isEst ? estNums : invNums).Take(S(d, "number")),
                Date = Dt(d, "date") ?? DateTime.Today, Due = Dt(d, "due"), Status = status, Client = ClientFor(cust),
                CustomerName = S(cust, "name"), CustomerCompany = S(cust, "company"), CustomerContact = S(cust, "contact"),
                CustomerAddress = S(cust, "address"), CustomerPhone = S(cust, "phone"), CustomerEmail = S(cust, "email"),
                Job = S(d, "job"), TaxOption = taxName.Length > 0 ? taxName : "No Tax", TaxRate = Tax.TryGetValue(taxName, out var tr) ? tr : N(d, "taxRate"),
                DepositPct = N(d, "depositPct", "deposit"), Project = Proj(d),
                WorkOrder = woById.TryGetValue(S(d, "woId", "workOrderId"), out var dw) ? dw : null,
                Notes = S(d, "notes"),
            };
            var terms = S(d, "terms");
            if (terms.Length > 0 && terms != "Payment is due upon receipt." && !dd.Notes.Contains(terms)) dd.Notes = (dd.Notes + "\n\n" + terms).Trim();
            foreach (var it in A(d, "items"))
                dd.Items.Add(new DocItem
                {
                    Category = S(it, "category") is { Length: > 0 } c ? c : "Labor / Service", Description = S(it, "description"),
                    Qty = P(it, "qty") != null ? N(it, "qty") : 1, Rate = N(it, "rate"),
                });
            foreach (var p in A(d, "payments"))
            {
                var amt = N(p, "amount");
                if (amt == 0) continue;
                dd.Payments.Add(new Payment { Date = Dt(p, "date") ?? dd.Date, Method = S(p, "method"), Reference = S(p, "reference"), Amount = amt, Notes = S(p, "notes") });
            }
            db.Documents.Add(dd);
            docById[S(d, "id")] = dd;
            Count(isEst ? "Estimates" : "Invoices");
        }

        // Repeating invoices become recurring invoice templates.
        foreach (var rc in A(r, "recurring"))
        {
            var cust = O(rc, "customer");
            var taxName = S(rc, "tax").Split(" (")[0];
            var t = new Document
            {
                Type = DocType.Invoice, Number = invNums.Take(""), Date = DateTime.Today, Status = "Draft", Client = ClientFor(cust),
                CustomerName = S(cust, "name"), CustomerAddress = S(cust, "address"), CustomerPhone = S(cust, "phone"), CustomerEmail = S(cust, "email"),
                Job = S(rc, "job"), TaxOption = taxName.Length > 0 ? taxName : "No Tax", TaxRate = Tax.TryGetValue(taxName, out var tr) ? tr : 0,
                Notes = S(rc, "notes"), IsRecurring = B(rc, "active", true), RecurrenceFrequency = (int)N(rc, "every") switch { 2 => "Every 2 months", 3 => "Quarterly", 6 => "Every 6 months", 12 => "Yearly", _ => "Monthly" }, NextRunDate = Dt(rc, "next"),
            };
            foreach (var it in A(rc, "items"))
                t.Items.Add(new DocItem { Category = S(it, "category") is { Length: > 0 } c ? c : "Labor / Service", Description = S(it, "description"), Qty = N(it, "qty"), Rate = N(it, "rate") });
            db.Documents.Add(t);
            Count("Repeating invoices");
        }
        db.SaveChanges();

        // Link work orders/estimates that came from each other once ids exist.
        foreach (var d in A(r, "docs"))
            if (docById.TryGetValue(S(d, "id"), out var dd) && S(d, "sourceEstimateNumber") is { Length: > 0 } src && Num(src) is int sn)
                dd.SourceEstimateId = docById.Values.FirstOrDefault(x => x.Type == DocType.Estimate && x.Number == sn)?.Id;

        // ---------- expenses ----------
        foreach (var e in A(r, "expenses"))
        {
            var vname = S(e, "vendor");
            var ex = new Expense
            {
                Date = Dt(e, "date") ?? DateTime.Today, VendorName = vname, Vendor = vendorsByName.TryGetValue(vname.Trim(), out var vv) ? vv : null,
                Category = S(e, "category") is { Length: > 0 } c ? c : "Other", Description = S(e, "description"), Amount = N(e, "amount"),
                PaymentMethod = S(e, "method"), Reference = S(e, "reference"), Notes = S(e, "notes"), Markup = B(e, "markup", true),
                BilledPrice = N(e, "billedPrice", "price"), Project = Proj(e),
            };
            if (docById.TryGetValue(S(e, "invoiceId"), out var inv)) { ex.Document = inv; ex.Billable = true; ex.IsBilled = true; }
            if (poById.TryGetValue(S(e, "poId", "purchaseOrderId"), out var po)) { ex.PurchaseOrderId = po.Id; ex.Project ??= po.Project; }
            db.Expenses.Add(ex);
            Count("Expenses");
        }

        // ---------- time clock ----------
        foreach (var t in A(r, "timeEntries"))
        {
            if (!empById.TryGetValue(S(t, "employeeId"), out var emp)) continue;
            var start = Dt(t, "start") ?? Dt(t, "date") ?? DateTime.Today;
            var end = Dt(t, "end");
            var hours = N(t, "hours");
            var manual = hours > 0 && (end == null || end == start);
            db.TimeClockEntries.Add(new TimeClockEntry
            {
                Employee = emp, ClockIn = start, ClockOut = manual ? start : end, ManualHours = manual ? hours : null, Notes = S(t, "notes"),
                WorkOrder = woById.TryGetValue(S(t, "woId"), out var tw) ? tw : null, Project = Proj(t),
            });
            Count("Time clock entries");
        }

        // ---------- payroll: old entries paid on the same date become one pay run ----------
        foreach (var g in A(r, "payroll").GroupBy(p => (Dt(p, "date") ?? DateTime.Today).Date).OrderBy(g => g.Key))
        {
            var run = new PayrollRun
            {
                PeriodStart = g.Key, PeriodEnd = g.Key, RunDate = g.Key, Status = "Paid",
                Notes = string.Join("; ", g.Select(p => S(p, "notes")).Where(n => n.Length > 0).Distinct()),
            };
            foreach (var p in g)
            {
                if (!empById.TryGetValue(S(p, "employeeId"), out var emp)) { Notes.Add("A payroll entry for a deleted employee was skipped."); continue; }
                var hours = N(p, "hours");
                var gross = N(p, "gross");
                // Keep hours x rate when that is what was paid; otherwise keep the gross as entered.
                var rateNow = emp.HourlyRate;
                var useRate = hours > 0 && rateNow > 0 && Math.Abs(hours * rateNow - gross) < 0.01m;
                run.Items.Add(new PayrollRunItem
                {
                    Employee = emp, EmployeeName = emp.Name,
                    RegularHours = hours, HourlyRate = useRate ? rateNow : 0, FlatPay = useRate ? 0 : gross,
                    WithholdingPct = N(p, "withheldPct"),
                });
                Count("Payroll entries");
            }
            if (run.Items.Count == 0) continue;
            db.PayrollRuns.Add(run);
            Count("Pay runs");
        }

        // ---------- mileage ----------
        var rate = N(O(r, "company"), "mileageRate");
        foreach (var m in A(r, "mileage"))
        {
            db.MileageEntries.Add(new MileageEntry
            {
                Date = Dt(m, "date") ?? DateTime.Today, From = S(m, "from"), To = S(m, "to"), Miles = N(m, "miles"), Purpose = S(m, "purpose"),
                RatePerMile = P(m, "rate") != null ? N(m, "rate") : rate, Notes = S(m, "notes"),
            });
            Count("Mileage trips");
        }

        // ---------- price list ----------
        foreach (var pl in A(r, "priceList"))
        {
            db.PriceListItems.Add(new PriceListItem { Description = S(pl, "description", "name"), Category = S(pl, "category"), Rate = N(pl, "rate", "price") });
            Count("Price list items");
        }

        // ---------- RFQs / RFIs ----------
        var rfqNums = new Numbers(0);
        foreach (var q in A(r, "rfqs"))
        {
            var rfq = new Rfq
            {
                Number = rfqNums.Take(S(q, "number")), Date = Dt(q, "date") ?? DateTime.Today, Due = Dt(q, "due"), Subject = S(q, "subject"),
                Scope = S(q, "scope"), Status = S(q, "status") is { Length: > 0 } st ? st : "Draft", Project = Proj(q),
            };
            foreach (var it in A(q, "items")) rfq.Items.Add(new RfqItem { Description = S(it, "description"), Qty = N(it, "qty"), Unit = S(it, "unit") is { Length: > 0 } u ? u : "ea" });
            var aw = S(q, "awarded");
            foreach (var v in A(q, "vendors"))
                rfq.Vendors.Add(new RfqVendor
                {
                    Name = S(v, "name"), Email = S(v, "email"), Phone = S(v, "phone"), Status = S(v, "status") is { Length: > 0 } vs ? vs : "Invited",
                    Quote = N(v, "quote"), Notes = S(v, "notes"), Awarded = aw.Length > 0 && aw == S(v, "id"), VendorId = vendorsByName.TryGetValue(S(v, "name").Trim(), out var vv) ? vv.Id : null,
                });
            db.Rfqs.Add(rfq);
            Count("RFQs");
        }
        var rfiNums = new Numbers(0);
        foreach (var q in A(r, "rfis"))
        {
            var to = O(q, "to");
            db.Rfis.Add(new Rfi
            {
                Number = rfiNums.Take(S(q, "number")), Date = Dt(q, "date") ?? DateTime.Today, Due = Dt(q, "due"), Subject = S(q, "subject"),
                Question = S(q, "question"), ToName = S(to, "name"), ToCompany = S(to, "company"), ToEmail = S(to, "email"),
                Priority = S(q, "priority") is { Length: > 0 } pr ? pr : "Normal", Status = S(q, "status") is { Length: > 0 } st ? st : "Open",
                Response = S(q, "response"), ResponseDate = Dt(q, "responseDate"), CostImpact = N(q, "costImpact"), ScheduleImpactDays = (int)N(q, "scheduleImpact"),
                Project = Proj(q),
            });
            Count("RFIs");
        }
        db.SaveChanges();

        // ---------- inventory transactions and reservations ----------
        foreach (var t in A(r, "invTx"))
        {
            var pid = S(t, "partId");
            int? partId = partById.TryGetValue(pid, out var pp) ? pp.Id : null;
            int? houseId = houseById.TryGetValue(pid, out var hh) ? hh.Id : null;
            if (partId == null && houseId == null) continue;
            var q = N(t, "qty");
            db.InventoryTransactions.Add(new InventoryTransaction
            {
                Date = Dt(t, "date") ?? DateTime.Today, PartId = partId, HousePartId = houseId, Type = S(t, "type") is { Length: > 0 } ty ? ty : "Adjustment",
                QuantityChange = q, Location = S(t, "location") is { Length: > 0 } l ? l.ToUpperInvariant() : "MAIN", UnitCost = N(t, "unitCost"),
                Reference = S(t, "ref"), Notes = S(t, "reason", "notes"), User = S(t, "user"),
                PurchaseOrderId = poById.TryGetValue(S(t, "poId"), out var tp) ? tp.Id : null,
            });
            if (pp != null) pp.QuantityOnHand += q; else if (hh != null) hh.QuantityOnHand += q;
            Count("Inventory transactions");
        }
        foreach (var rv in A(r, "reservations"))
        {
            if (!partById.TryGetValue(S(rv, "partId"), out var pp)) continue;
            db.PartReservations.Add(new PartReservation
            {
                Part = pp, Qty = N(rv, "qty"), Project = Proj(rv), Date = Dt(rv, "date") ?? DateTime.Today,
                Status = S(rv, "status") is { Length: > 0 } st ? st : "Open", Notes = S(rv, "notes"),
            });
            Count("Reservations");
        }
        db.SaveChanges();

        // ---------- project tasks (phases, milestones, dependencies, baselines) ----------
        var taskById = new Dictionary<string, ProjectTask>();
        var rawTasks = A(r, "tasks").Where(t => projById.ContainsKey(S(t, "projectId"))).OrderBy(t => N(t, "ord")).ToList();
        foreach (var t in rawTasks)
        {
            var pr = projById[S(t, "projectId")];
            var ms = B(t, "ms");
            var status = S(t, "status") switch { "Not Started" => "Not started", "In Progress" => "In progress", "Complete" or "Completed" => "Done", var s when s.Length > 0 => s, _ => "Not started" };
            var start = Dt(t, "start") ?? pr.StartDate;
            var task = new ProjectTask
            {
                ProjectId = pr.Id, Name = S(t, "name") is { Length: > 0 } n ? n : "Task", StartDate = start,
                DurationDays = ms ? 1 : Math.Max(1, (int)Math.Ceiling(N(t, "days"))), IsPhase = B(t, "phase"), IsMilestone = ms,
                PercentComplete = (int)Math.Clamp(N(t, "pct"), 0, 100), Owner = S(t, "assignee"), Status = status, Notes = S(t, "notes"),
                EstimatedHours = N(t, "hours"), Color = S(t, "color"), SortOrder = (int)N(t, "ord"),
            };
            // Old tasks measured in hours ("dh") with a start time become hour-based tasks.
            var dh = N(t, "dh");
            if (!ms && dh > 0 && (N(t, "days") == 0 || dh % 24 != 0))
            {
                if (TimeSpan.TryParse(S(t, "startTime"), out var st)) task.StartDate = start.Date + st;
                task.DurationHours = dh;
                task.DurationDays = ProjectTask.DaysFor(task.StartDate, dh);
            }
            var bl = O(t, "baseline");
            if (bl.ValueKind == JsonValueKind.Object && Dt(bl, "start") is DateTime bs)
            {
                task.BaselineStart = bs;
                task.BaselineEnd = ShopCalendar.EndDate(bs, Math.Max(1, (int)Math.Ceiling(N(bl, "days"))));
            }
            db.ProjectTasks.Add(task);
            taskById[S(t, "id")] = task;
            Count("Project tasks");
        }
        db.SaveChanges();
        foreach (var t in rawTasks)
        {
            var task = taskById[S(t, "id")];
            var parent = S(t, "parentId");
            if (parent.Length > 0 && taskById.TryGetValue(parent, out var ph)) task.ParentTaskId = ph.Id;
            var deps = new List<TaskDependency>();
            foreach (var x in A(t, "deps"))
            {
                var did = x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : S(x, "id", "taskId");
                if (!taskById.TryGetValue(did, out var pt) || pt.IsPhase || pt == task) continue;
                var type = S(x, "type").ToUpperInvariant();
                deps.Add(new TaskDependency(pt.Id, ProjectTask.DependencyTypes.Contains(type) ? type : "FS", (int)Math.Round(N(x, "lag"))));
            }
            if (deps.Count > 0) { task.DependsOnTaskId = deps[0].TaskId; task.DependencySpec = ProjectTask.BuildSpec(deps); }
        }

        // Saved task templates (old Tasks & Gantt "Save as template"), stored in the same shape TaskTemplateService reads.
        foreach (var tpl in A(r, "taskTemplates"))
        {
            var ts = A(tpl, "tasks").ToList();
            if (ts.Count == 0) continue;
            var key = ts.Select((t, i) => (id: S(t, "id"), i)).Where(x => x.id.Length > 0).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().i);
            var min = ts.Select(t => Dt(t, "start") ?? DateTime.Today).Min();
            var list = ts.Select((t, i) => new
            {
                Key = i, Name = S(t, "name") is { Length: > 0 } n ? n : "Task", Offset = ((Dt(t, "start") ?? min) - min).Days,
                Duration = B(t, "ms") ? 1 : Math.Max(1, (int)Math.Ceiling(N(t, "days"))), Phase = B(t, "phase"), Milestone = B(t, "ms"),
                PhaseKey = key.TryGetValue(S(t, "parentId"), out var pk) ? (int?)pk : null, Owner = S(t, "assignee"), Notes = S(t, "notes"),
                Hours = N(t, "hours"), Color = S(t, "color"),
                Deps = A(t, "deps").Select(x => new { id = x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : S(x, "id"), type = S(x, "type"), lag = (int)Math.Round(N(x, "lag")) })
                    .Where(x => key.ContainsKey(x.id)).Select(x => new { Key = key[x.id], Type = ProjectTask.DependencyTypes.Contains(x.type.ToUpperInvariant()) ? x.type.ToUpperInvariant() : "FS", Lag = x.lag }).ToList(),
            }).ToList();
            db.TaskTemplates.Add(new TaskTemplate
            {
                Name = S(tpl, "name") is { Length: > 0 } tn ? tn : "Template", SavedFrom = S(tpl, "savedFrom"),
                SavedAt = Dt(tpl, "savedAt") ?? DateTime.Now, TasksJson = JsonSerializer.Serialize(list),
            });
            Count("Task templates");
        }

        db.ActivityLog.Add(new ActivityLogEntry { User = AppDbContext.CurrentUserName, Text = $"Imported old-version backup {Path.GetFileName(jsonPath)}" });
        db.SaveChanges();

        ImportEstimator(r, db, docById);
    }

    /// <summary>The old Manufacturing Time Estimator: custom components, per-system default numbers and saved estimates.</summary>
    private void ImportEstimator(JsonElement r, AppDbContext db, Dictionary<string, Document> docById)
    {
        var systems = db.SystemTypes.ToList();
        SystemType? SystemNamed(string name) =>
            name.Length == 0 ? null : systems.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                                      ?? systems.FirstOrDefault(s => s.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) || name.StartsWith(s.Name, StringComparison.OrdinalIgnoreCase));

        // Components: match by name; add the ones the old program had that aren't here.
        var lib = db.FabricationComponents.ToList();
        var compByOldId = new Dictionary<string, FabricationComponent>();
        foreach (var c in A(r, "estimatorComponents"))
        {
            var name = S(c, "name").Trim();
            if (name.Length == 0) continue;
            var fc = lib.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (fc == null)
            {
                fc = new FabricationComponent
                {
                    Name = name, Group = S(c, "group"), Style = "Other", MinutesPerUnit = N(c, "minEach"), QtyPer = N(c, "qtyPer"),
                    ScalesBy = S(c, "scalesBy") is { Length: > 0 } sb ? sb : "Panels", StructuresOnly = B(c, "structuresOnly"),
                    OversizeOnly = B(c, "overSized"), Notes = S(c, "note"), SystemType = SystemNamed(S(c, "style")),
                };
                db.FabricationComponents.Add(fc);
                lib.Add(fc);
                Count("Estimator components");
            }
            if (S(c, "id") is { Length: > 0 } oid) compByOldId[oid] = fc;
        }
        db.SaveChanges();

        string Excluded(JsonElement e)
        {
            var ex = new List<int>();
            if (P(e, "overrides") is JsonElement ov && ov.ValueKind == JsonValueKind.Object)
                foreach (var kv in ov.EnumerateObject())
                    if (kv.Value.ValueKind == JsonValueKind.False && compByOldId.TryGetValue(kv.Name, out var fc)) ex.Add(fc.Id);
            return EstimatorInputs.FormatIds(ex);
        }
        void Fill(object target, JsonElement e)
        {
            foreach (var (json, prop) in new[] { ("width", "Width"), ("height", "Height"), ("multSingle", "MultSingle"), ("multDouble", "MultDouble"),
                         ("multTriple", "MultTriple"), ("qtySingle", "QtySingle"), ("qtyDouble", "QtyDouble"), ("qtyTriple", "QtyTriple"),
                         ("structures", "Structures"), ("shopHours", "ShopHours"), ("workers", "Workers") })
                if (P(e, json) != null) target.GetType().GetProperty(prop)?.SetValue(target, N(e, json));
        }

        // Saved per-system default numbers.
        if (P(r, "estimatorTemplates") is JsonElement tpl && tpl.ValueKind == JsonValueKind.Object)
            foreach (var kv in tpl.EnumerateObject())
                if (SystemNamed(kv.Name) is SystemType st && kv.Value.ValueKind == JsonValueKind.Object)
                {
                    Fill(st, kv.Value);
                    st.ExcludedComponentIds = Excluded(kv.Value);
                    Count("System default settings");
                }
        db.SaveChanges();

        var co = db.Companies.Find(1);
        void AddEstimate(JsonElement e, string name, Document? doc)
        {
            var te = new TimeEstimate
            {
                Name = name, Date = Dt(e, "date") ?? doc?.Date ?? DateTime.Today,
                UseSystemCalculator = true, SystemType = SystemNamed(S(e, "style")), CrewSize = 1,
                LaborRatePerHour = co?.LaborRate1 ?? 0, AdditionalLaborRatePerHour = co?.LaborRate2 ?? 0,
                DocumentId = doc?.Id, ClientId = doc?.ClientId, ProjectId = doc?.ProjectId,
            };
            Fill(te, e);
            te.ExcludedComponentIds = Excluded(e);
            db.TimeEstimates.Add(te);
            db.SaveChanges();
            var inputs = new EstimatorInputs
            {
                SystemTypeId = te.SystemTypeId, Width = te.Width, Height = te.Height, MultSingle = te.MultSingle, MultDouble = te.MultDouble,
                MultTriple = te.MultTriple, QtySingle = te.QtySingle, QtyDouble = te.QtyDouble, QtyTriple = te.QtyTriple,
                Structures = te.Structures, ShopHours = te.ShopHours, Workers = te.Workers,
                Excluded = EstimatorInputs.ParseIds(te.ExcludedComponentIds),
            };
            te.CalculatedHours = Math.Round(SystemEstimator.Calculate(lib.Where(SystemEstimator.UsesCalculator), inputs).TotalHours, 4);
        }
        foreach (var e in A(r, "estimates"))
        {
            AddEstimate(e, S(e, "name") is { Length: > 0 } n ? n : "Imported estimate", null);
            Count("Time estimates");
        }
        // "Time & Parts Estimate" panels saved inside estimates become time estimates linked to that estimate.
        foreach (var d in A(r, "docs"))
        {
            if (P(d, "estimator") is not JsonElement est || est.ValueKind != JsonValueKind.Object) continue;
            if (!docById.TryGetValue(S(d, "id"), out var doc)) continue;
            AddEstimate(est, $"Estimate #{doc.Number}" + (string.IsNullOrWhiteSpace(doc.Job) ? "" : $" – {doc.Job}"), doc);
            Count("Time estimates (from estimates)");
        }
        db.SaveChanges();
    }
}
