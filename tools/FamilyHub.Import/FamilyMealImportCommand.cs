using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace FamilyHub.Import;

internal static class FamilyMealImportCommand
{
    internal static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 1 || !File.Exists(args[0]) || Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            Console.Error.WriteLine("Verwendung in einer interaktiven Konsole:");
            Console.Error.WriteLine("dotnet run --project tools/FamilyHub.Import -- <CSV-Datei>");
            return 2;
        }

        try
        {
            var lines = await File.ReadAllLinesAsync(args[0]);
            var names = lines.Select(x => x.Trim()).Where(x => x.Length != 0).ToList();
            // The original gerichte.csv has no header. Only skip an explicit one.
            if (names.Count > 0 && (names[0].Equals("Name", StringComparison.OrdinalIgnoreCase) ||
                names[0].Equals("Gericht", StringComparison.OrdinalIgnoreCase)))
                names.RemoveAt(0);

            if (names.Count == 0)
            {
                Console.WriteLine("Die Datei enthält keine Gerichte.");
                return 0;
            }

            using var client = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false
            }) { BaseAddress = new Uri("https://localhost:7089") };

            Console.Write("E-Mail: ");
            var email = Console.ReadLine()?.Trim();
            Console.Write("Passwort (verdeckt): ");
            var password = ReadPassword();

            using var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=false",
                new { email, password });
            if (!login.IsSuccessStatusCode)
            {
                Console.Error.WriteLine("Anmeldung fehlgeschlagen.");
                return 1;
            }

            using var tokens = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            var accessToken = tokens.RootElement.GetProperty("accessToken").GetString();
            if (string.IsNullOrWhiteSpace(accessToken))
                return 1;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            var families = await client.GetFromJsonAsync<FamilyInfo[]>("/api/families") ?? [];
            if (families.Length == 0)
            {
                Console.WriteLine("Keine Familienzugehörigkeit gefunden.");
                return 2;
            }

            foreach (var family in families)
                Console.WriteLine($"{family.Id:D}  {family.Name} ({family.Role})");
            Console.Write("ID der Zielfamilie: ");
            if (!Guid.TryParseExact(Console.ReadLine()?.Trim(), "D", out var selected) ||
                !families.Any(x => x.Id == selected))
            {
                Console.Error.WriteLine("Ungültige Familienauswahl.");
                return 2;
            }

            client.DefaultRequestHeaders.Add("X-Family-Id", selected.ToString("D"));
            var verified = await client.GetFromJsonAsync<FamilyInfo>("/api/families/current");
            if (verified is null || verified.Id != selected)
                return 1;

            var existing = await client.GetFromJsonAsync<MealInfo[]>("/api/meals") ?? [];
            var existingNames = existing.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var candidates = names.Where(x => !existingNames.Contains(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            Console.WriteLine($"Zielfamilie: {verified.Name} ({verified.Id:D})");
            Console.WriteLine($"Vorhandene Gerichte: {existing.Length}; mögliche neue Gerichte: {candidates}.");
            Console.Write("Zum Importieren IMPORTIEREN eingeben: ");
            if (Console.ReadLine()?.Trim() != "IMPORTIEREN")
            {
                Console.WriteLine("Abgebrochen. Keine Gerichte geändert.");
                return 0;
            }

            var imported = 0;
            var skipped = 0;
            var failed = 0;
            foreach (var name in names)
            {
                if (existingNames.Contains(name))
                {
                    skipped++;
                    continue;
                }

                if (name.Length > 200)
                {
                    Console.Error.WriteLine("Ein Gerichtsname ist länger als 200 Zeichen.");
                    failed++;
                    continue;
                }

                using var response = await client.PostAsJsonAsync("/api/meals", new { name });
                if (response.IsSuccessStatusCode)
                {
                    imported++;
                    existingNames.Add(name);
                }
                else if (response.StatusCode == HttpStatusCode.Conflict)
                {
                    skipped++;
                    existingNames.Add(name);
                }
                else
                {
                    failed++;
                    Console.Error.WriteLine($"Import fehlgeschlagen (HTTP {(int)response.StatusCode}).");
                    if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                        break;
                }
            }

            Console.WriteLine($"Importiert: {imported}; übersprungen: {skipped}; Fehler: {failed}.");
            return failed == 0 ? 0 : 1;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or InvalidOperationException or TaskCanceledException)
        {
            // Avoid printing credentials, token values or raw API responses.
            Console.Error.WriteLine($"Import fehlgeschlagen: {ex.GetType().Name}. Bereits importierte Gerichte bleiben erhalten.");
            return 1;
        }
    }

    private static string ReadPassword()
    {
        var buffer = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
                break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0) buffer.Length--;
            }
            else if (!char.IsControl(key.KeyChar) && buffer.Length < 256)
            {
                buffer.Append(key.KeyChar);
            }
        }
        Console.WriteLine();
        return buffer.ToString();
    }

    private sealed record FamilyInfo(Guid Id, string Name, string Role);
    private sealed record MealInfo(Guid Id, string Name);
}
