using Godot;
using Pixlnd.Domain.Simulation;

namespace Pixlnd.Game.Tests;

internal static class GeographySceneChecks
{
    internal static async Task Run(Main game)
    {
        var world = new Expedition(game.Catalog, (long)game.Design.Terrain.SeedDefault);
        var hero = world.CreateHero("native-hero", "orc", "warrior", "Ocean");
        var village = world.EnsureLand(-64, -23).Plan.Village;
        var graph = world.CaptureCheckpoint();
        graph.World.Characters[hero.Id].Position = [village.Centre[0] + 0.5, village.Height, village.Centre[1] + 0.5];
        world = Expedition.FromCheckpoint(game.Catalog, graph); game.Install(world, hero.Id);
        await game.Frames(3);
        hero = game.Hero!;
        WorldSceneChecks.Require(world.Generator.LandscapeAt(-64, -23) == "oceans" && village.Hub, "native negative-coordinate ocean fallback witness");
        WorldSceneChecks.Require(game.Coordinates.Native(hero.Position).Length() < 300, "million-block logical coordinates render origin-relative");
        var y = world.HeightAt(hero.Position.X, hero.Position.Z);
        var ray = game.Physics!.Ray(hero.Position + new Position(0, 10, 0), hero.Position - new Position(0, 10, 0));
        WorldSceneChecks.Require(ray is { } hit && Math.Abs(hit.Y - y) < 0.002 && y > world.Generator.SeaLevel, "native ocean hub is dry and managed/native surface agrees");
        using var collision = new KinematicCollision3D();
        var hits = game.Physics.Bodies[hero.Id].TestMove(new Transform3D(Basis.Identity, game.Coordinates.Native(hero.Position + new Position(0, 4, 0))), Vector3.Down * 8, collision, safeMargin: 0.001f);
        WorldSceneChecks.Require(hits && collision.GetNormal().Y > 0.99 && Math.Abs(game.Coordinates.Logical(collision.GetPosition()).Y - y) < 0.002, "8m native query reports the intended floor contact, not a no-op");
        var landed = game.Physics.Sweep(hero.Id, hero.Position + new Position(0, 4, 0), hero.Position - new Position(0, 4, 0));
        WorldSceneChecks.Require(landed.Y >= y - 0.003 && landed.Y < y + 3.9, $"8m sweep hits intended floor without crossing or becoming a no-op (landed {landed}, top {y})");
        GD.Print($"OBSERVATION long 8m sweep stops {landed.Y - y:R} above top; no cause inferred");
        var nativeSweep = world.SweepBody!;
        var nativeFeet = hero.Position; var descended = false;
        world.SweepBody = (actor, from, to) =>
        {
            var result = nativeSweep(actor, from, to);
            if (actor == hero.Id)
            {
                nativeFeet = game.Coordinates.Logical(game.Physics.Bodies[actor].GlobalPosition);
                descended |= to.Y < from.Y;
                WorldSceneChecks.Require(Math.Abs(nativeFeet.Y - result.Y) < 0.00001 && nativeFeet.Y >= y - 0.003, "native body observed immediately after motion, before managed synchronization");
            }
            return result;
        };
        game.Controls!.Inject(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        await game.Frames(12);
        WorldSceneChecks.Require(hero.Position.Y > y + 0.3, "ordinary native orc jump actually leaves ocean island ground");
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = false });
        await game.Frames(100);
        WorldSceneChecks.Require(descended && nativeFeet.Y >= y - 0.003 && nativeFeet.Y < y + 0.01, $"ordinary physics-tick descent lands and settles at native contact (feet {nativeFeet}, ground {y})");
        world.SweepBody = nativeSweep;
        GD.Print("PASS native geography: negative million-block origin-relative ocean fallback, dry voxel top, native ray, long-sweep non-crossing and actual large-race jump/descent/native contact");
    }
}
