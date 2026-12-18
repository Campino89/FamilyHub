using System.Text.Json;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Families;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FamilyHub.Import;

/// <summary>Local, offline maintenance command. Never exposed as an HTTP endpoint.</summary>
internal static class LegacyFamilyOwnershipCommand
{
    internal static async Task<int> RunAsync(string[] args)
    {
        var preview = args.Length == 1 && args[0] == "--preview";
        var apply = args.Length == 2 && args[0] == "--assign";
        if (!preview && !apply)
        {
            Console.Error.WriteLine("Verwendung: --legacy-family-ownership --preview");
            Console.Error.WriteLine("       oder --legacy-family-ownership --assign <PostgreSQL-Sicherungsdatei>");
            return 2;
        }

        try
        {
            if (apply && (Console.IsInputRedirected || !IsCustomPgDump(args[1])))
            {
                Console.Error.WriteLine("Abbruch: interaktive Konsole und lokale pg_dump-Sicherung im Custom-Format erforderlich.");
                return 2;
            }

            // This command is intentionally not an automatic migration or a
            // production administration endpoint. Read the local base config.
            const string configPath = "src/FamilyHub.Api/appsettings.json";
            if (!File.Exists(configPath))
            {
                Console.Error.WriteLine("Bitte im Git-Stammverzeichnis FamilyHub ausführen.");
                return 2;
            }

            using var config = JsonDocument.Parse(await File.ReadAllTextAsync(configPath));
            var configured = config.RootElement.GetProperty("ConnectionStrings")
                .GetProperty("DefaultConnection").GetString();
            if (string.IsNullOrWhiteSpace(configured))
                throw new InvalidOperationException("Die lokale DB-Verbindung fehlt.");

            var connection = new NpgsqlConnectionStringBuilder(configured);
            if (connection.Host is not ("localhost" or "127.0.0.1" or "::1") ||
                connection.Database != "familyhub")
            {
                Console.Error.WriteLine("Abbruch: nur die lokale Entwicklungsdatenbank familyhub ist zugelassen.");
                return 2;
            }

            var options = new DbContextOptionsBuilder<FamilyHubDbContext>()
                .UseNpgsql(connection.ConnectionString).Options;
            await using var db = new FamilyHubDbContext(options);
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            if (pending.Length != 0)
            {
                Console.Error.WriteLine("Abbruch: offene Datenbankmigrationen. Zuerst dotnet ef database update ausführen.");
                return 2;
            }

            var families = await db.Families.AsNoTracking().OrderBy(x => x.Name)
                .ThenBy(x => x.Id).Select(x => new { x.Id, x.Name }).ToListAsync();
            var helper = new LegacyFamilyDataBackfill(db);
            var counts = await helper.InspectAsync();

            Console.WriteLine($"Datenbank: {connection.Host}:{connection.Port}/{connection.Database}");
            Console.WriteLine("Vorhandene Familien:");
            foreach (var family in families)
                Console.WriteLine($"  {family.Id:D}  {family.Name}");

            PrintCounts("Noch nicht zugeordnete Datensätze", counts);

            if (preview)
            {
                Console.WriteLine("Vorschau beendet. Keine Daten geändert.");
                return 0;
            }

            if (families.Count == 0)
            {
                Console.Error.WriteLine("Abbruch: zuerst eine Familie anlegen.");
                return 2;
            }
            if (counts == new LegacyFamilyDataCounts(0, 0, 0, 0, 0))
            {
                Console.WriteLine("Keine Altdaten mehr vorhanden. Keine Daten geändert.");
                return 0;
            }

            Console.WriteLine("API, Web und alle anderen Schreibprozesse müssen beendet sein.");
            Console.WriteLine("Nur fortfahren, wenn ALLE unzugeordneten Altdaten zu derselben Familie gehören.");
            Console.Write("ID der Zielfamilie eingeben: ");
            if (!Guid.TryParseExact(Console.ReadLine()?.Trim(), "D", out var target))
            {
                Console.Error.WriteLine("Ungültige Familien-ID. Keine Daten geändert.");
                return 2;
            }

            var selected = families.SingleOrDefault(x => x.Id == target);
            if (selected is null)
            {
                Console.Error.WriteLine("Familie nicht gefunden. Keine Daten geändert.");
                return 2;
            }

            Console.WriteLine($"Ziel: {selected.Name} ({selected.Id:D})");
            Console.WriteLine("Die Sicherungsdatei wurde nur auf Format geprüft; sie muss zuvor mit pg_restore -l geprüft worden sein.");
            Console.Write("Wenn Sicherung geprüft, alle Schreibprozesse beendet und Ziel bestätigt: ZUORDNEN eingeben: ");
            if (!string.Equals(Console.ReadLine()?.Trim(), "ZUORDNEN", StringComparison.Ordinal))
            {
                Console.WriteLine("Abgebrochen. Keine Daten geändert.");
                return 0;
            }

            // Fresh context: inspection was read-only, then backfill applies
            // all assignments inside one transaction with a foreign-owner guard.
            var result = await helper.AssignAsync(selected.Id);
            PrintCounts("Zugeordnete Datensätze", result);
            PrintCounts("Verbleibende unzugeordnete Datensätze", await helper.InspectAsync());
            Console.WriteLine("Zuordnung abgeschlossen. Die fachliche API ist noch nicht familienbezogen abgesichert.");
            return 0;
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("Data is already assigned", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Abbruch: Daten gehören bereits einer anderen Familie. Keine Zuordnung vorgenommen.");
            return 1;
        }
        catch (Exception ex)
        {
            // Do not print connection strings or provider SQL.
            Console.Error.WriteLine($"Vorgang fehlgeschlagen: {ex.GetType().Name}. Bitte DB-Status prüfen; nicht blind erneut ausführen.");
            return 1;
        }
    }

    private static bool IsCustomPgDump(string path)
    {
        if (!File.Exists(path))
            return false;

        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[5];
        return stream.Read(header) == header.Length && header.SequenceEqual("PGDMP"u8);
    }

    private static void PrintCounts(string heading, LegacyFamilyDataCounts counts)
    {
        Console.WriteLine(heading + ":");
        Console.WriteLine($"  Gerichte:       {counts.Meals}");
        Console.WriteLine($"  Zutaten:        {counts.MealComponents}");
        Console.WriteLine($"  Beilagen:       {counts.SideDishes}");
        Console.WriteLine($"  Wochenpläne:    {counts.WeeklyMealPlans}");
        Console.WriteLine($"  Einkaufslisten: {counts.ShoppingLists}");
    }
}
