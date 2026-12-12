using System.Text.Json;
using Pixlnd.Domain;

try
{
    var group = args.Length > 0 ? args[0] : "domain";
    var root = args.Length > 1 ? Path.GetFullPath(args[1]) : Directory.GetCurrentDirectory();
    var sources = Directory.GetFiles(Path.Combine(root, "ontology/instances"), "*.json")
        .ToDictionary(p => Path.GetFileNameWithoutExtension(p), File.ReadAllText, StringComparer.Ordinal);
    var catalog = Catalog.LoadSources(sources);
    if (group == "domain") DomainChecks.Run(catalog, sources, args.Length > 2 ? args[2] : null);
    else if (group == "saves") SaveChecks.Run(catalog);
    else if (group == "store") StoreChecks.Run(catalog, root, args[2]);
    else if (group == "store-child") StoreChecks.ChildRun(catalog, args[2], args[3], args[4]);
    else if (group == "world") WorldChecks.Run(catalog);
    else if (group == "progression") ProgressionChecks.Run(catalog);
    else if (group == "combat") CombatChecks.Run(catalog);
    else if (group == "encounters") EncounterChecks.Run(catalog);
    else if (group == "movement") MovementChecks.Run(catalog);
    else if (group == "ambient") AmbientChecks.Run(catalog);
    else if (group == "consumables") ConsumableChecks.Run(catalog);
    else if (group == "simulation")
    {
        WorldChecks.Run(catalog);
        MovementChecks.Run(catalog);
        ProgressionChecks.Run(catalog);
        CombatChecks.Run(catalog);
        EncounterChecks.Run(catalog);
        AmbientChecks.Run(catalog);
        ConsumableChecks.Run(catalog);
    }
    else throw new ArgumentException("Expected domain, saves, store, world, movement, progression, combat, encounters, ambient, consumables or simulation");
    Console.WriteLine($"PASS {group}: {catalog.SourceNames.Count} real source roots admitted; no legacy save access.");
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}
return 0;

internal static class Check
{
    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static void Reject(Action action, string message, string? location = null)
    {
        try { action(); }
        catch (DomainAdmissionException error)
        {
            Require(location is null || error.Errors.Any(e => e.Contains(location, StringComparison.Ordinal)),
                $"Wrong rejection for {message}: {error.Message}");
            return;
        }
        catch (JsonException) when (location is null) { return; }
        throw new InvalidOperationException($"Accepted invalid {message}");
    }
}
