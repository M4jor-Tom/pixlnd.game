using Godot;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.World;

namespace Pixlnd.Game.Tests;

internal static class WorldSceneChecks
{
    internal static async Task Run(Main game)
    {
        Require(Engine.PhysicsTicksPerSecond == (int)game.Design.FrameBudget.PhysicsHz && Engine.MaxPhysicsStepsPerFrame == (int)game.Design.FrameBudget.MaxCatchUpSteps, "native clock and catch-up ceiling consume admitted frame budget");
        using var pair = VoxelMesher.Columns(0, 0, 2, 1, 0, (x, z) => x >= 0 && x < 2 && z == 0 ? 1 : 0, (_, _) => "#ffffff");
        Require(pair.GetFaces().Length / 6 == 10, "actual mesher emits ten faces for two adjacent voxels");
        var world = game.World!;
        var h = game.Hero!;
        var size = game.Terrain!.ZoneSize;
        var seam = Math.Floor(h.Position.X / size) * size;
        game.Terrain.BuildZone((int)Math.Floor(seam / size) - 1, (int)Math.Floor(h.Position.Z / size));
        game.Terrain.BuildZone((int)Math.Floor(seam / size), (int)Math.Floor(h.Position.Z / size));
        await game.Frames(3);
        foreach (var x in new[] { seam - 0.75, seam - 0.01, seam + 0.01, seam + 0.75, h.Position.X + 0.25 })
        {
            var z = Math.Floor(h.Position.Z) + 0.5;
            var y = world.HeightAt(x, z);
            var hit = game.Physics!.Ray(new(x, y + 10, z), new(x, y - 10, z));
            Require(hit is not null && Math.Abs(hit.Value.Y - y) < 0.002, "native mesh ray agrees with managed column across zone seam");
        }
        var from = h.Position;
        game.Controls!.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = true });
        await game.Frames(30);
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = false });
        Require((h.Position - from).HorizontalLength > 1, "native movement consumes a held control");
        Require(game.Physics!.Bodies[h.Id].IsInsideTree(), "real native capsule exists");
        var top = h.Position.Y;
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        await game.Frames(12);
        Require(h.Position.Y > top + 0.25, "fresh grounded control jumps");
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = false });
        await game.Frames(80);
        Require(Math.Abs(h.Position.Y - world.HeightAt(h.Position.X, h.Position.Z)) < 0.01, "jump returns to native terrain");
        var climbWall = WorldView.Box(new(6, 6, 0.3f), new(0, 3, 0), new("605b70"), true);
        game.AddChild(climbWall); climbWall.Position = game.Coordinates.Native(h.Position + new Position(0, 0, -(world.Capsule(h.Id).Radius + game.Design.Movement.Climb.Reach / 2 + 0.15)));
        await game.Frames(3);
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.E, Pressed = true });
        Require(h.Climbing, "contextual E grabs a real qualifying native face without training");
        var climbY = h.Position.Y; var stamina = h.Stamina;
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = true });
        await game.Frames(12);
        Require(h.Position.Y > climbY + 0.3 && h.Stamina < stamina, "native climb consumes configured stamina while moving upward");
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = false });
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.E, Pressed = true });
        Require(!h.Climbing, "a second E detaches without a wall flip");
        climbWall.QueueFree(); await game.Frames(50);
        var wall = WorldView.Box(new(8, 6, 0.3f), new(0, 3, 0), new("605b70"), true);
        game.AddChild(wall); wall.Position = game.Coordinates.Native(h.Position + new Position(0, 0, 2));
        await game.Frames(3);
        var eye = h.Position + new Position(0, world.Capsule(h.Id).Height * game.Design.Camera.EyeHeightFactor, 0);
        WorldSceneChecks.Require((game.Coordinates.Logical(game.Camera!.GlobalPosition) - eye).Length < game.Camera.Distance - 1, "native camera retracts before a real collision wall");
        wall.QueueFree();
        GD.Print("PASS native world: ten faces, seamless managed/native surface, capsule movement, fresh jump, real climb/drain/detach and camera wall collision");
    }

    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
