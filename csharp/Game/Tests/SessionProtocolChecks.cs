using System.Text;
using Pixlnd.Game.Meta;

namespace Pixlnd.Game.Tests;

public static class SessionProtocolChecks
{
    public static void Run()
    {
        static void Check(bool ok, string detail) { if (!ok) throw new InvalidOperationException(detail); }
        static void Reject(string json)
        {
            try { SessionProtocol.Read<ClientMessage>(Encoding.UTF8.GetBytes(json)); }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or ArgumentException) { return; }
            throw new InvalidOperationException("Malformed wire input admitted");
        }
        Reject("{\"Type\":\"action\",\"Position\":[0,0,0]}");
        Reject("{\"Type\":\"action\",\"Type\":\"hello\"}");
        Reject("{\"Type\":\"action\",\"X\":1e999}");
        Reject("{\"Type\":\"action\",\"Index\":1.5}");
        Reject("null");
        Reject("{\"Type\":\"action\",\"Hero\":\"another-hero\"}");
        Reject("{\"Type\":\"action\",\"SavePath\":\"remote\"}");
        try { SessionProtocol.Read<ClientMessage>(new byte[SessionProtocol.MaxInputBytes + 1]); throw new InvalidOperationException("Oversize packet admitted"); }
        catch (ArgumentException) { }
        var hello = new ClientMessage { Type = "hello", Protocol = 1, DataHash = new string('a', 64), Race = "human", ClassId = "warrior", Name = "Friend" };
        Check(SessionProtocol.ValidHello(hello) && !SessionProtocol.ValidHello(hello with { Target = "another-hero" }), "Hello field partition");
        var ready = new ClientMessage { Type = "snapshot_ack", Session = "session", Sequence = 0 };
        Check(SessionProtocol.ValidSnapshotAck(ready) && !SessionProtocol.ValidSnapshotAck(ready with { Action = "attack" }), "Transport acknowledgement field partition");
        var action = new ClientMessage { Type = "action", Session = "session", Sequence = 1, Action = "move", X = 1, Z = 0 };
        Check(SessionProtocol.ValidAction(action), "Bounded move admitted");
        Check(!SessionProtocol.ValidAction(action with { X = 2 }), "Overspeed input rejected");
        Check(!SessionProtocol.ValidAction(action with { X = double.NaN }), "Nonfinite input rejected");
        Check(!SessionProtocol.ValidAction(action with { Action = "set_coins" }), "State injection rejected");
        Check(!SessionProtocol.ValidAction(action with { Action = "attack", Target = "other-hero" }), "Attack target injection rejected");
        Check(!SessionProtocol.ValidAction(action with { Action = "move", Slot = "main-hand" }), "Wrong action fields rejected");
        var token = SessionProtocol.NewCredential();
        Check(SessionProtocol.HeroId(token) == SessionProtocol.HeroId(token), "Stable cold reconnect binding");
        Check(SessionProtocol.HeroId(token) != SessionProtocol.HeroId(SessionProtocol.NewCredential()), "Distinct reconnect owners");
        Check(SessionProtocol.Read<ClientMessage>(SessionProtocol.Bytes(action)) == action, "Scalar intent roundtrip");
        Godot.GD.Print("PASS protocol: strict JSON, field partitions, bounds and credential ownership");
    }
}
