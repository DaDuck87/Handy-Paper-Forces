using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Data;

/// <summary>
/// Start-up checks on the database file: SQLite's own integrity and foreign-key checks, duplicate
/// record numbers, and the "one number per record" indexes (added only when the data has no
/// duplicates, so an older database with a duplicate still opens -- the duplicate is reported).
/// </summary>
public static class DatabaseHealth
{
    private static readonly (string Index, string Table, string Columns, string Label)[] NumberIndexes =
    {
        ("UX_Documents_Type_Number", "Documents", "\"Type\", \"Number\"", "invoice/estimate"),
        ("UX_WorkOrders_Number", "WorkOrders", "\"Number\"", "work order"),
        ("UX_Projects_Number", "Projects", "\"Number\"", "project"),
        ("UX_PurchaseOrders_Number", "PurchaseOrders", "\"Number\"", "purchase order"),
        ("UX_Rfqs_Number", "Rfqs", "\"Number\"", "RFQ"),
        ("UX_Rfis_Number", "Rfis", "\"Number\"", "RFI"),
        ("UX_ChangeOrders_Project_Number", "ChangeOrders", "\"ProjectId\", \"Number\"", "change order"),
    };

    /// <summary>
    /// Puts the database in rollback-journal mode (SQLite's default) instead of WAL. WAL needs shared
    /// memory between the programs using the file, which a network share can't provide, so two PCs
    /// could damage it. Only possible while nobody has the file open; if another PC has it open in
    /// WAL mode right now, it is left alone and switched on a later start.
    /// </summary>
    public static void UseRollbackJournal(string dbPath)
    {
        if (!System.IO.File.Exists(dbPath)) return;
        try
        {
            SqliteConnection.ClearAllPools();
            using var conn = new SqliteConnection($"Data Source={dbPath};Pooling=False;Default Timeout=5");
            conn.Open();
            using var c = conn.CreateCommand();
            c.CommandText = "PRAGMA journal_mode;";
            if (string.Equals(Convert.ToString(c.ExecuteScalar()), "wal", StringComparison.OrdinalIgnoreCase))
            {
                c.CommandText = "PRAGMA journal_mode = DELETE;";
                c.ExecuteScalar();
            }
        }
        catch { }
    }

    /// <summary>Migrations this database has that this copy of the program doesn't know about
    /// (another PC sharing the data folder runs a newer version).</summary>
    public static List<string> UnknownMigrations(AppDbContext db)
    {
        try
        {
            var known = db.Database.GetMigrations().ToHashSet();
            return db.Database.GetAppliedMigrations().Where(m => !known.Contains(m)).ToList();
        }
        catch { return new List<string>(); }
    }

    /// <summary>Runs every check and returns a plain-English list of problems (empty = healthy).</summary>
    public static List<string> Check(string? dbPath = null)
    {
        var problems = new List<string>();
        using var conn = new SqliteConnection($"Data Source={dbPath ?? AppDbContext.DbPath};Default Timeout=30");
        conn.Open();

        string Scalar(string sql) { using var c = conn.CreateCommand(); c.CommandText = sql; return Convert.ToString(c.ExecuteScalar()) ?? ""; }
        List<string[]> Rows(string sql)
        {
            var list = new List<string[]>();
            using var c = conn.CreateCommand(); c.CommandText = sql;
            using var r = c.ExecuteReader();
            while (r.Read())
            {
                var row = new string[r.FieldCount];
                for (int i = 0; i < r.FieldCount; i++) row[i] = r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? "";
                list.Add(row);
            }
            return list;
        }

        // Rollback journal (not WAL): WAL doesn't work on network shares, which this data may live on.
        try { if (!string.Equals(Scalar("PRAGMA journal_mode;"), "delete", StringComparison.OrdinalIgnoreCase)) Scalar("PRAGMA journal_mode = DELETE;"); }
        catch { }

        try
        {
            var qc = Rows("PRAGMA quick_check(20);").Select(r => r[0]).ToList();
            if (!(qc.Count == 1 && qc[0] == "ok"))
                problems.Add("The database file is damaged: " + string.Join("; ", qc.Take(5)) + ". Restore the newest good backup (Settings > Data & backups).");
        }
        catch (Exception ex) { problems.Add("The database integrity check couldn't run: " + ex.Message); }

        try
        {
            var fk = Rows("PRAGMA foreign_key_check;");
            if (fk.Count > 0)
            {
                var byTable = fk.GroupBy(r => r[0]).Select(g => $"{g.Key} ({g.Count()})");
                problems.Add("Some records point to records that no longer exist: " + string.Join(", ", byTable) + ".");
            }
        }
        catch { }

        foreach (var (index, table, cols, label) in NumberIndexes)
        {
            try
            {
                var dups = Rows($"SELECT {cols}, COUNT(*) FROM \"{table}\" GROUP BY {cols} HAVING COUNT(*) > 1 LIMIT 10;");
                if (dups.Count > 0)
                {
                    var nums = dups.Select(d => d[d.Length - 2]).Distinct();
                    problems.Add($"More than one {label} has the same number: {string.Join(", ", nums)}. Open them and give one a new number.");
                    continue;
                }
                Scalar($"CREATE UNIQUE INDEX IF NOT EXISTS \"{index}\" ON \"{table}\" ({cols});");
            }
            catch { }
        }
        return problems;
    }
}
