using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Pixlnd.Game.Meta;

public sealed record ClientProfile(string Host, int Port, string World, string Hero, string Name, string Credential);

// Capabilities belong to one endpoint AND world, never to a seed or a display name.
public sealed class ClientProfiles
{
    public string DirectoryPath { get; }
    public ClientProfiles(string directory)
    {
        if (!Path.IsPathFullyQualified(directory)) throw new ArgumentException("Client profile directory must be absolute");
        DirectoryPath = directory;
        Directory.CreateDirectory(directory);
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new IOException("Profile directory cannot be a link");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
    public static string Endpoint(string host, int port) => host.Trim().ToLowerInvariant() + ":" + port;
    public ClientProfile[] Load() => Directory.EnumerateFiles(DirectoryPath, "*.json").Select(path =>
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Profile cannot be a link");
        var profile = JsonSerializer.Deserialize<ClientProfile>(File.ReadAllText(path)) ?? throw new IOException("Invalid client profile");
        Validate(profile); return profile;
    }).OrderBy(p => p.Name, StringComparer.Ordinal).ToArray();
    private static void Validate(ClientProfile p)
    {
        if (string.IsNullOrWhiteSpace(p.Host) || p.Port is < 1 or > 65535 || string.IsNullOrEmpty(p.World) || SessionProtocol.HeroId(p.Credential) != p.Hero)
            throw new IOException("Invalid reconnect profile");
    }
    public static void VerifyWelcome(ClientProfile expected, ServerMessage welcome)
    {
        if (expected.World != welcome.World || expected.Hero != welcome.Hero)
            throw new IOException("Different world/hero at this address. Profile retained; do not create a replacement to resume.");
    }
    public void Save(ClientProfile profile)
    {
        Validate(profile);
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Endpoint(profile.Host, profile.Port) + "\n" + profile.World + "\n" + profile.Hero)));
        var path = Path.Combine(DirectoryPath, key + ".json");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.WriteThrough };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            using (var file = new FileStream(temp, options)) { file.Write(JsonSerializer.SerializeToUtf8Bytes(profile)); file.Flush(true); }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
