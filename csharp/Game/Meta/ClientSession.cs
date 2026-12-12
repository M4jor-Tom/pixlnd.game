using Godot;
using Pixlnd.Domain;

namespace Pixlnd.Game.Meta;

// UI/view code consumes these detached snapshots; it never receives an Expedition to mutate.
public partial class ClientSession : Node
{
    private ENetMultiplayerPeer? transport;
    private ClientMessage hello = null!;
    private bool sentHello;
    private ulong connectingAt;
    private long sequence, leaveSequence;
    public ServerMessage? Welcome { get; private set; }
    public RuntimeSnapshot? Latest { get; private set; }
    public string? Diagnostic { get; private set; }
    public string SaveStatus { get; private set; } = "not connected";
    public long SaveRevision { get; private set; }
    public Dictionary<long, ServerMessage> Acknowledgements { get; } = [];
    public event Action<ServerMessage>? Received;
    internal event Action<ClientMessage>? Requested;
    public string Lifecycle => $"transport={transport?.GetConnectionStatus().ToString() ?? "closed"}, hello={sentHello}, welcome={Welcome is not null}, snapshot={Latest is not null}, diagnostic={Diagnostic ?? "none"}";
    public bool Connected => Welcome is not null && transport?.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected && Diagnostic is null;

    public void Connect(string host, int port, Catalog catalog, string? credential = null, string race = "human", string classId = "warrior", string name = "Friend") =>
        Connect(host, port, new ClientMessage
        {
            Type = "hello",
            Protocol = SessionProtocol.Version,
            DataHash = catalog.DataHash,
            Credential = credential,
            Race = credential is null ? race : null,
            ClassId = credential is null ? classId : null,
            Name = credential is null ? name : null
        });
    public void Connect(string host, int port, ClientMessage greeting)
    {
        if (transport is not null || string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535) throw new ArgumentException("Invalid or already connected endpoint");
        hello = greeting; sentHello = false; sequence = leaveSequence = 0;
        Welcome = null; Latest = null; Diagnostic = null; SaveStatus = "connecting"; SaveRevision = 0; Acknowledgements.Clear();
        transport = new ENetMultiplayerPeer();
        var error = transport.CreateClient(host, port, 2);
        if (error != Error.Ok) { transport.Dispose(); transport = null; throw new IOException("ENet connect failed: " + error); }
        connectingAt = Time.GetTicksMsec();
        GD.Print($"CLIENT {DateTimeOffset.UtcNow:O} connect started");
    }
    public override void _Process(double delta)
    {
        if (transport is null) return;
        try
        {
            transport.Poll();
            var status = transport.GetConnectionStatus();
            if (status == MultiplayerPeer.ConnectionStatus.Connected && !sentHello) { Send(hello); sentHello = true; GD.Print($"CLIENT {DateTimeOffset.UtcNow:O} hello sent"); }
            for (var n = 0; n < 128 && transport is not null && transport.GetAvailablePacketCount() > 0; n++)
            {
                var peer = transport.GetPacketPeer(); var bytes = transport.GetPacket();
                if (peer != 1) throw new IOException("Packet from a non-server peer rejected");
                var message = SessionProtocol.Read<ServerMessage>(bytes);
                if (message.Type == "error") { Diagnostic = message.Diagnostic ?? "Server rejected session"; SaveStatus = message.SaveStatus ?? "not connected"; }
                else if (message.Type == "welcome")
                {
                    if (Welcome is not null || message.Session is not { Length: > 0 } || message.Hero is null || message.World is null || message.DataHash != hello.DataHash)
                        throw new IOException("Invalid server welcome");
                    Welcome = message; SaveStatus = message.SaveStatus ?? "unknown"; SaveRevision = message.SaveRevision;
                    Send(new ClientMessage { Type = "snapshot_ack", Session = Welcome.Session, Sequence = 0 });
                }
                else if (message.Session == Welcome?.Session && Welcome is not null)
                {
                    if (message.Type == "snapshot" && message.World == Welcome.World && message.Snapshot is { } snapshot && (Latest is null || snapshot.Elapsed >= Latest.Elapsed))
                    {
                        Latest = snapshot; SaveStatus = message.SaveStatus ?? "unknown"; SaveRevision = message.SaveRevision;
                        Send(new ClientMessage { Type = "snapshot_ack", Session = Welcome.Session, Sequence = message.SnapshotSequence });
                    }
                    else if (message.Type == "ack")
                    {
                        Acknowledgements[message.Sequence] = message;
                        // Bound UI history; callers needing receipts retain the Received event themselves.
                        if (Acknowledgements.Count > 128) Acknowledgements.Remove(Acknowledgements.Keys.Min());
                        SaveStatus = message.SaveStatus ?? "unknown"; SaveRevision = message.SaveRevision;
                        if (message.Accepted && message.Sequence == leaveSequence) Close();
                    }
                }
                Received?.Invoke(message);
            }
            if (transport is null) return;
            if (status == MultiplayerPeer.ConnectionStatus.Disconnected)
            {
                if (Diagnostic is null) { Diagnostic = sentHello ? "Disconnected from server" : "Could not connect to server"; SaveStatus = "disconnected"; }
                Close();
            }
            else if (!sentHello && Time.GetTicksMsec() - connectingAt > 10000) throw new IOException("Connection timed out");
            else if (Welcome is null && Diagnostic is null && Time.GetTicksMsec() - connectingAt > 30000) throw new IOException("Server admission timed out");
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or System.Text.Json.JsonException)
        { Diagnostic = ex.Message; GD.Print($"CLIENT {DateTimeOffset.UtcNow:O} {Lifecycle}"); SaveStatus = "failed"; Close(); }
    }
    public long Request(ClientMessage intention)
    {
        if (!Connected) throw new InvalidOperationException("No admitted server session");
        var message = intention with { Type = "action", Session = Welcome!.Session, Sequence = ++sequence };
        if (!SessionProtocol.ValidAction(message)) { sequence--; throw new ArgumentException("Invalid client intention"); }
        if (message.Action == "leave") leaveSequence = sequence;
        Send(message); Requested?.Invoke(message); return sequence;
    }
    internal void Send(ClientMessage message)
    {
        var bytes = SessionProtocol.Bytes(message);
        if (bytes.Length > SessionProtocol.MaxInputBytes) throw new ArgumentException("Oversize client intention");
        transport!.SetTargetPeer(1); transport.TransferChannel = 0; transport.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
        var error = transport.PutPacket(bytes);
        if (error != Error.Ok) throw new IOException("ENet client send failed: " + error);
    }
    public void Close() { transport?.Close(); transport?.Dispose(); transport = null; }
    public override void _ExitTree() => Close();
}
