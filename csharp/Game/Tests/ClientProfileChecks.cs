using Godot;
using Pixlnd.Game.Meta;

namespace Pixlnd.Game.Tests;

internal static class ClientProfileChecks
{
    internal static void Run(Main game, string root)
    {
        var profiles = new ClientProfiles(Path.Combine(root, "profiles"));
        var token = SessionProtocol.NewCredential();
        var one = new ClientProfile("LOCALHOST", 12345, "world-one", SessionProtocol.HeroId(token), "Alice", token);
        profiles.Save(one); profiles.Save(one with { World = "world-two" });
        WorldSceneChecks.Require(profiles.Load().Length == 2, "Same endpoint keeps distinct world-bound capabilities");
        profiles.Save(one with { Name = "Alice Updated" });
        WorldSceneChecks.Require(profiles.Load().Length == 2, "Same endpoint/world/hero updates atomically without duplicates");
        var bytes = Directory.GetFiles(profiles.DirectoryPath, "*.json").ToDictionary(p => p, File.ReadAllBytes);
        void Rejected(Action operation, string description)
        {
            var rejected = false; try { operation(); } catch (Exception ex) when (ex is IOException or ArgumentException) { rejected = true; }
            WorldSceneChecks.Require(rejected, description);
        }
        Rejected(() => ClientProfiles.VerifyWelcome(one, new ServerMessage { Type = "welcome", World = "world-two", Hero = one.Hero }), "Wrong world rejects resume even at the same endpoint");
        Rejected(() => ClientProfiles.VerifyWelcome(one, new ServerMessage { Type = "welcome", World = one.World, Hero = "other" }), "Wrong hero rejects resume");
        Rejected(() => profiles.Save(one with { Credential = SessionProtocol.NewCredential() }), "Credential must derive the resident hero");
        WorldSceneChecks.Require(bytes.All(p => File.ReadAllBytes(p.Key).SequenceEqual(p.Value)), "Rejected bindings preserve original profile bytes");
        foreach (var path in bytes.Keys)
            if (!OperatingSystem.IsWindows()) WorldSceneChecks.Require(File.GetUnixFileMode(path) == (UnixFileMode.UserRead | UnixFileMode.UserWrite), "Credential files are private from creation on Linux");
        var malformed = Path.Combine(root, "malformed"); Directory.CreateDirectory(malformed);
        var original = "{invalid profile"; File.WriteAllText(Path.Combine(malformed, "bad.json"), original);
        var play = new RemotePlay(); game.AddChild(play); play.Setup(game, ["--client-dir=" + malformed]);
        WorldSceneChecks.Require(play.Panel == "error" && play.Message.Contains("Cannot load private reconnect profiles", StringComparison.Ordinal), "Malformed profile produces a visible fail-closed launcher error");
        WorldSceneChecks.Require(File.ReadAllText(Path.Combine(malformed, "bad.json")) == original, "Launcher error preserves malformed original profile bytes");
        play.QueueFree();
        GD.Print("PASS client-profiles: world/endpoint/hero binding, rejection/original protection and private atomic files");
    }
}
