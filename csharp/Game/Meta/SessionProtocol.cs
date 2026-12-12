using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;

namespace Pixlnd.Game.Meta;

// Transport envelopes contain intentions/scalar presentation only, never CLR/Godot object variants.
public sealed record ClientMessage
{
    public required string Type { get; init; }
    public int? Protocol { get; init; }
    public string? DataHash { get; init; }
    public string? Credential { get; init; }
    public string? Race { get; init; }
    public string? ClassId { get; init; }
    public string? Name { get; init; }
    public Gender? Gender { get; init; }
    public int[]? HairRgb { get; init; }
    public string? Session { get; init; }
    public long? Sequence { get; init; }
    public string? Action { get; init; }
    public string? Target { get; init; }
    public string? Slot { get; init; }
    public string? Service { get; init; }
    public int? Index { get; init; }
    public double? X { get; init; }
    public double? Y { get; init; }
    public double? Z { get; init; }
    public double? Vertical { get; init; }
    public bool? Pressed { get; init; }
    public bool? Sprint { get; init; }
    public bool? Jump { get; init; }
    public bool? JumpHeld { get; init; }
}

public sealed record ServerMessage
{
    public required string Type { get; init; }
    public string? Diagnostic { get; init; }
    public string? Session { get; init; }
    public string? Hero { get; init; }
    public string? Credential { get; init; }
    public string? World { get; init; }
    public string? DataHash { get; init; }
    public long Seed { get; init; }
    public int Capacity { get; init; }
    public long Sequence { get; init; }
    public long SnapshotSequence { get; init; }
    public bool Accepted { get; init; }
    public string? SaveStatus { get; init; }
    public long SaveRevision { get; init; }
    public RuntimeSnapshot? Snapshot { get; init; }
    public ShopOffer[]? Offers { get; init; }
}

public sealed record ActorState(string Id, double[] Position, double[] Facing, double Hp, double MaxHp, double Mp, double Stamina,
    bool Connected, bool Dead, string Kind, string Role, int Level, string? Target, string? Warning, double WarningUntil,
    string Label, Appearance? Appearance, string MainHand, string OffHand, double Radius, double Height, bool Boss, string Hostility);
public sealed record DropState(string Id, double[] Position, long Coins, SavedItem? Item);
public sealed record SiteState(string Id, bool Cleared, bool Completed, int Cycle, SavedSiteLayout Geometry, SavedContents Contents);
public sealed record ShotState(string Id, double[] Position, string Source, bool Magical);
public sealed record RuntimeSnapshot(double Elapsed, double Clock, long Day, ActorState[] Actors, PortableCharacterSave OwnHero,
    SiteState[] Sites, DropState[] Drops, ShotState[] Shots, ServiceNpcState[] Services, SleepProposal? InnProposal,
    bool Blocking, bool Climbing, double BlockPower, double Stealth, Dictionary<string, double> Cooldowns);
public sealed record ServiceNpcState(string Id, string Service, double[] Position);

public static class SessionProtocol
{
    public const int Version = 1;
    public const int MaxInputBytes = 4096;
    public const int MaxOutputBytes = 8 * 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonSerializerOptions Options = MakeOptions();
    private static JsonSerializerOptions MakeOptions()
    {
        var options = DomainJson.CreateOptions();
        options.MaxDepth = 32;
        return options;
    }
    public static byte[] Bytes<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, Options);
    public static T Read<T>(byte[] bytes)
    {
        if (bytes.Length == 0 || bytes.Length > (typeof(T) == typeof(ClientMessage) ? MaxInputBytes : MaxOutputBytes)) throw new ArgumentException("Packet size rejected");
        var json = Utf8.GetString(bytes);
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        DomainJson.ParseObject(json); // Reject duplicate keys as well as unknown CLR fields.
        var model = JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("Null packet");
        if (model is ClientMessage m && new[] { m.X, m.Y, m.Z, m.Vertical }.Any(v => v is { } n && !double.IsFinite(n))) throw new JsonException("Nonfinite intention");
        return model;
    }
    public static string NewCredential() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    public static string HeroId(string credential)
    {
        if (credential.Length != 64 || credential.Any(c => !char.IsAsciiHexDigit(c) || char.IsUpper(c))) throw new ArgumentException("Invalid reconnect credential");
        return "hero-" + Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(credential))).ToLowerInvariant();
    }
    private static bool Fields(ClientMessage m, string allowed) => JsonSerializer.SerializeToElement(m, Options).EnumerateObject()
        .All(p => p.Value.ValueKind == JsonValueKind.Null || (" Type Session Sequence " + allowed + " ").Contains(" " + p.Name + " ", StringComparison.Ordinal));
    public static bool ValidHello(ClientMessage m) => m.Type == "hello" && m.Protocol is not null && m.DataHash is { Length: 64 }
        && m.Session is null && m.Sequence is null && Fields(m, "Protocol DataHash Credential Race ClassId Name Gender HairRgb")
        && (m.Credential is not null
            ? m.Race is null && m.ClassId is null && m.Name is null && m.Gender is null && m.HairRgb is null
            : m.Race is { Length: > 0 and <= 32 } && m.ClassId is { Length: > 0 and <= 32 } && m.Name is { Length: > 0 and <= 32 }
                && (m.HairRgb is null || m.HairRgb.Length == 3 && m.HairRgb.All(v => v is >= 0 and <= 255)));
    public static bool ValidSnapshotAck(ClientMessage m) => m.Type == "snapshot_ack" && m.Session is { Length: > 0 and <= 64 } && m.Sequence >= 0 && Fields(m, "");
    public static bool ValidAction(ClientMessage m)
    {
        if (m.Type != "action" || m.Session is not { Length: > 0 and <= 64 } || m.Sequence is not > 0) return false;
        if (new[] { m.X, m.Y, m.Z, m.Vertical }.Any(v => v is { } n && (!double.IsFinite(n) || Math.Abs(n) > 1))) return false;
        if (new[] { m.Target, m.Slot, m.Service }.Any(v => v?.Length > 256)) return false;
        return m.Action switch
        {
            "move" => Fields(m, "Action X Z Vertical Sprint Jump JumpHeld") && m.X is not null && m.Z is not null && m.X * m.X + m.Z * m.Z <= 1.000001,
            "aim" => Fields(m, "Action X Y Z") && m.X is not null && m.Y is not null && m.Z is not null && m.X * m.X + m.Y * m.Y + m.Z * m.Z > 0,
            "dodge" => Fields(m, "Action X Z") && m.X is not null && m.Z is not null,
            "block" or "charge" or "climb" => Fields(m, "Action Pressed") && m.Pressed is not null,
            "attack" or "special_attack" or "recover" or "respec" or "inn_propose" or "cancel_consumable" or "save" or "leave" => Fields(m, "Action"),
            "pick_up" or "free_captive" or "spend_skill" or "ability" or "inn_accept" or "inn_refuse" or "inn_cancel" => Fields(m, "Action Target") && !string.IsNullOrEmpty(m.Target),
            "equip" => Fields(m, "Action Index Slot") && m.Index >= 0 && !string.IsNullOrEmpty(m.Slot),
            "unequip" => Fields(m, "Action Slot") && !string.IsNullOrEmpty(m.Slot),
            "consume" => Fields(m, "Action Index") && m.Index >= 0,
            "shop" => Fields(m, "Action Service") && ValidService(m.Service),
            "buy" => Fields(m, "Action Service Target") && ValidService(m.Service) && !string.IsNullOrEmpty(m.Target),
            "sell" => Fields(m, "Action Service Index") && ValidService(m.Service) && m.Index >= 0,
            _ => false
        };
    }
    private static bool ValidService(string? service) => service is "weapon-shop" or "armor-shop" or "item-shop";
}
