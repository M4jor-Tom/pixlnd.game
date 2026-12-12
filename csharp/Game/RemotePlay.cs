using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Entities;
using Pixlnd.Game.Meta;
using Pixlnd.Game.World;

namespace Pixlnd.Game;

// Normal play has no local hero or ticking Expedition. Only the dedicated server owns gameplay.
public partial class RemotePlay : Node3D
{
    public Main Game { get; private set; } = null!;
    public ClientSession Client { get; private set; } = null!;
    public RuntimeSnapshot? Snapshot => Client.Latest;
    public ActorState? Own => Snapshot?.Actors.SingleOrDefault(a => a.Id == Client.Welcome?.Hero);
    public OrbitCamera? Camera { get; private set; }
    public WorldView? Terrain { get; private set; }
    public string Panel { get; private set; } = "launch";
    public string Lifecycle => $"panel={Panel}, initialized={initialized}, joining={joining}, leaving={leaving}, failed={failed}, focused={focused}, nativeFocus={DisplayServer.WindowIsFocused()}, {Client.Lifecycle}";
    public string Message { get; private set; } = "Trusted LAN or secure tunnel only. ENet credentials are not encrypted.";
    public ClientProfiles Profiles { get; private set; } = null!;
    public DedicatedChild? Child { get; private set; }
    public string Host { get; private set; } = "127.0.0.1";
    public int Port { get; private set; } = 12345;
    public string WorldRoot { get; private set; } = "";
    private ClientProfile? expected, pendingProfile;
    private ClientMessage greeting = null!;
    private readonly Coordinates coordinates = new();
    private Expedition? geography;
    private RuntimeSnapshot? displayed;
    private bool joining, leaving, quitting, failed, profileStored, initialized, focused = true;
    private ulong phaseAt, inputAt;
    private long leaveSequence;
    private readonly Dictionary<long, string> operations = [];
    private string profileRoot = "", appRoot = "";

    public void Setup(Main game, string[] args)
    {
        Game = game;
        focused = DisplayServer.WindowIsFocused();
        appRoot = ProjectSettings.GlobalizePath("user://");
        profileRoot = args.FirstOrDefault(a => a.StartsWith("--client-dir=", StringComparison.Ordinal))?[13..] ?? Path.Combine(appRoot, "profiles");
        if (args.Any(a => a.StartsWith("--client-dir=", StringComparison.Ordinal))) appRoot = Path.Combine(profileRoot, "local");
        Client = new(); AddChild(Client); Client.Received += Receive;
        bindings = game.Catalog.Get<KeybindsSource>("keybinds").Entries.Single(e => e.Key == "hybrid").Value.Entries.ToDictionary(e => e.Key, e => e.Value);
        BuildUi(); ShowLauncher();
        GetTree().AutoAcceptQuit = false;
    }

    public void Connect(string host, int port, ClientMessage creation, ClientProfile? resume = null)
    {
        if (Client.Connected || joining || leaving) throw new InvalidOperationException("Leave the current session first");
        if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535) throw new ArgumentException("Enter a hostname/IP and port 1–65535");
        Host = host.Trim(); Port = port; expected = resume; pendingProfile = null; profileStored = false; failed = false;
        if (resume is not null && ClientProfiles.Endpoint(Host, Port) != ClientProfiles.Endpoint(resume.Host, resume.Port))
            throw new ArgumentException("Resume uses the saved endpoint; select New hero explicitly for another address.");
        Client.Close(); operations.Clear(); ClearView();
        if (Child is null) WorldRoot = "";
        greeting = resume is null ? creation : new ClientMessage { Type = "hello", Protocol = SessionProtocol.Version, DataHash = Game.Catalog.DataHash, Credential = resume.Credential };
        joining = true; phaseAt = Time.GetTicksMsec();
        Client.Connect(Host, Port, greeting); Panel = "connecting"; ShowPanel();
    }

    public void Launch(bool host, string worldName, string listen, int port, long seed, ClientMessage creation, ClientProfile? resume = null)
    {
        if (Child is not null || joining || Client.Connected) throw new InvalidOperationException("A session/child is already active");
        if (worldName.Length is < 1 or > 48 || worldName.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new ArgumentException("Local world name: 1–48 letters, digits, - or _");
        if (port is < 1 or > 65535 || string.IsNullOrWhiteSpace(listen)) throw new ArgumentException("Invalid listen address/port");
        listen = listen.Trim();
        var address = host && listen is not ("*" or "0.0.0.0" or "::") ? listen.Trim() : "127.0.0.1";
        if (resume is not null && ClientProfiles.Endpoint(address, port) != ClientProfiles.Endpoint(resume.Host, resume.Port))
            throw new ArgumentException("Set Host bind address to the selected saved endpoint before local resume.");
        WorldRoot = Path.Combine(appRoot, "worlds", worldName); Directory.CreateDirectory(Path.GetDirectoryName(WorldRoot)!);
        Child = new(); Host = address; Port = port; expected = resume; greeting = creation;
        Child.Start(WorldRoot, host ? listen : "127.0.0.1", port, seed, Path.Combine(profileRoot, "server-logs"));
        joining = true; phaseAt = Time.GetTicksMsec(); Panel = "starting"; ShowPanel();
    }

    private void Receive(ServerMessage message)
    {
        try
        {
            if (message.Type == "welcome")
            {
                if (expected is not null) ClientProfiles.VerifyWelcome(expected, message);
                pendingProfile = expected ?? new(Host, Port, message.World!, message.Hero!, greeting.Name!, message.Credential!);
                Profiles.Save(pendingProfile); profileStored = true;
            }
            if (message.Type == "ack")
            {
                if (operations.Remove(message.Sequence, out var operation))
                    Message = message.Accepted ? operation + ": accepted · " + Client.SaveStatus + " · revision " + Client.SaveRevision : operation + ": " + (message.Diagnostic ?? "Unavailable: check range, resources and prerequisites");
                if (message.Accepted && operation is "buy" or "sell") Send(new ClientMessage { Type = "action", Action = "shop", Service = service });
                if (message.Offers is { } offers) { shopOffers = offers; if (Panel == "shop") ShowPanel(); }
                if (leaving && message.Sequence == leaveSequence && message.Accepted) FinishLeave();
            }
        }
        catch (Exception ex) { Error("Reconnect profile not secured: " + ex.Message); }
    }
    public long Send(ClientMessage intention)
    {
        if (failed || leaving || !profileStored) return 0;
        try
        {
            var sequence = Client.Request(intention);
            if (intention.Action is not ("move" or "aim" or "block" or "charge" or "shop")) operations[sequence] = intention.Action!;
            return sequence;
        }
        catch (Exception ex) { Error(ex.Message); return 0; }
    }
    public long Act(string action, string? target = null) => Send(new ClientMessage { Type = "action", Action = action, Target = target });
    public void Leave(bool quit = false)
    {
        quitting |= quit;
        if (leaving) return;
        ClearInput(); leaving = true; phaseAt = Time.GetTicksMsec(); Panel = "leaving"; ShowPanel();
        if (Client.Connected) leaveSequence = Client.Request(new ClientMessage { Type = "action", Action = "leave" });
        else FinishLeave();
    }
    private void FinishLeave()
    {
        Client.Close(); joining = false; Child?.Stop();
        if (Child is null) EndLeave();
    }
    private void EndLeave()
    {
        Child?.Dispose(); Child = null; leaving = false; ClearView();
        if (quitting) GetTree().Quit(); else { Message = "Left session. Durable progress is on the server; reconnect profile retained."; ShowLauncher(); }
    }
    private void Error(string text)
    {
        failed = true; joining = false; Message = text; ClearInput(); Client.Close(); Panel = "error"; ShowPanel();
    }
    public override void _Process(double delta)
    {
        try
        {
            goalsButton.Visible = initialized;
            Child?.Poll();
            if (Child is { Running: false })
            {
                var exit = Child.ExitCode; var logs = Child.LogDirectory;
                if (leaving && exit == 0) { EndLeave(); return; }
                Child.Dispose(); Child = null; Error($"Dedicated server exited ({exit}). Inspect {logs}. Saved originals were not reset."); return;
            }
            if (joining && Child is { Ready: true } && Panel == "starting")
            {
                joining = false; Connect(Host, Port, greeting, expected);
            }
            if (joining && Client.Latest is not null && profileStored)
            {
                joining = false; InitializeView(); ClosePanel(); Message = "Connected · E services / loot · F1 help · Escape save / leave";
            }
            if (!failed && !leaving && Client.Diagnostic is { } diagnostic) { Error(diagnostic + ". Use Resume; do not create a replacement hero."); return; }
            if (joining && Time.GetTicksMsec() - phaseAt > 45000) { Error("Server startup/admission timed out. Inspect the owned server logs before retrying."); return; }
            if (leaving && Time.GetTicksMsec() - phaseAt > 15000)
            {
                Client.Close(); Child?.Stop();
                if (Child is null) { Message = "Leave acknowledgement missing. Reconnect to verify the server's last checkpoint."; leaving = false; ShowLauncher(); }
                else { Message = "Waiting for dedicated server save/shutdown; do not terminate during checkpoint publication."; status.Text = Message; }
            }
            if (!initialized || failed || leaving || Own is not { } own) return;
            if (focused && Time.GetTicksMsec() >= inputAt) { TickInput(); inputAt = Time.GetTicksMsec() + 50; }
            var at = Pixlnd.Domain.Simulation.Position.From(own.Position); EnsureGeography(at);
            if ((at - coordinates.Origin).HorizontalLength > 1024) coordinates.Origin = new(Math.Floor(at.X / Terrain!.ZoneSize) * Terrain.ZoneSize, 0, Math.Floor(at.Z / Terrain.ZoneSize) * Terrain.ZoneSize);
            Terrain!.Stream(at);
            UpdateView(); Camera!.Follow(at, own.Height, Ray);
            UpdateHud();
            if (!ReferenceEquals(displayed, Snapshot)) { displayed = Snapshot; RefreshLivePanel(); }
        }
        catch (Exception ex) { Error(ex.Message); }
    }
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Leave(true);
        else if (what == NotificationApplicationFocusOut) { focused = false; ClearInput(); Input.MouseMode = Input.MouseModeEnum.Visible; }
        else if (what == NotificationApplicationFocusIn) { focused = DisplayServer.WindowIsFocused(); if (focused && Panel.Length == 0) Input.MouseMode = Input.MouseModeEnum.Captured; }
    }
}
