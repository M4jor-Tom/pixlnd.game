using Godot;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Meta;

namespace Pixlnd.Game.Tests;

internal static class ServerPhysicsSceneChecks
{
    internal static async Task Run(Main game)
    {
        try
        {
            var world = new Expedition(game.Catalog, (long)game.Design.Terrain.SeedDefault);
            var first = world.CreateHero("first", "human", "warrior", "First");
            var second = world.CreateHero("second", "orc", "mage", "Second");
            var village = world.EnsureLand(-64, -23).Plan.Village;
            var graph = world.CaptureCheckpoint();
            graph.World.Characters[second.Id].Position = [village.Centre[0] + 0.5, village.Height, village.Centre[1] + 0.5];
            world = Expedition.FromCheckpoint(game.Catalog, graph);
            world.SetConnected(first.Id, true); world.SetConnected(second.Id, true);
            first = world.Heroes[first.Id]; second = world.Heroes[second.Id];
            var native = new ServerPhysics(); game.AddChild(native); native.Setup(world, game.Design); native.Synchronize();
            await game.Frames(3);
            WorldSceneChecks.Require(native.RegionCount == 2, "two separated peers retain independent native physics regions");
            foreach (var hero in new[] { first, second })
            {
                var hit = world.Raycast!(hero.Position + new Position(0, 5, 0), hero.Position - new Position(0, 5, 0));
                WorldSceneChecks.Require(hit is { } p && Math.Abs(p.Y - world.HeightAt(hero.Position.X, hero.Position.Z)) < 0.002, "server region ray hits precise native terrain at " + hero.Id);
                var swept = world.SweepBody!(hero.Id, hero.Position + new Position(0, 2, 0), hero.Position - new Position(0, 2, 0));
                WorldSceneChecks.Require(swept.Y >= hero.Position.Y - 0.003 && swept.Y < hero.Position.Y + 1.99, "server region capsule sweep cannot cross terrain at " + hero.Id);
            }
            var x1 = first.Position.X; var x2 = second.Position.X;
            world.Move(first.Id, new(1, 0)); world.Move(second.Id, new(-1, 0));
            for (var tick = 0; tick < 30; tick++) { native.Synchronize(); world.Advance(1.0 / 60); await game.Frames(1); }
            WorldSceneChecks.Require(first.Position.X > x1 + 1 && second.Position.X < x2 - 1, "both far-apart regions advance authoritative native movement");
            world.SetConnected(first.Id, false); native.Synchronize(); await game.Frames(2);
            WorldSceneChecks.Require(native.RegionCount == 1, "departed peer region retires without removing the other peer geometry");
            var remaining = world.Raycast!(second.Position + new Position(0, 5, 0), second.Position - new Position(0, 5, 0));
            WorldSceneChecks.Require(remaining is not null, "remaining peer keeps native floor");
            native.Clear(); await game.Frames(2);
            WorldSceneChecks.Require(native.RegionCount == 0, "shutdown releases every peer region");
            using var port = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
            port.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
            var endpoint = ((System.Net.IPEndPoint)port.LocalEndPoint!).Port; port.Close();
            var root = Path.Combine(game.EvidenceDirectory, "empty-server");
            var empty = new ServerSession(); game.AddChild(empty);
            empty.Start(game.Catalog, ["--save-dir=" + root, "--listen=127.0.0.1", "--port=" + endpoint]);
            empty.Stop();
            WorldSceneChecks.Require(empty.World.Heroes.Count == 0 && !File.Exists(Path.Combine(root, "checkpoint.json")), "empty server does not claim a checkpoint before first resident enrollment");
            GD.Print("PASS server physics: ARRANGED dual-region fixture; native rays, capsules, million-block coordinates, movement and retirement");
            game.GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.GetTree().Quit(1); }
    }
}
