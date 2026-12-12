using Pixlnd.Domain;
using Pixlnd.Domain.Simulation;

internal static class MovementChecks
{
    internal static void Run(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879); var h = world.CreateHero("movement", "human", "warrior", "Hero");
        var start = h.Position;
        Check.Require(world.Move(h.Id, new(1, 0)), "Move intention"); world.Advance(0.1);
        Check.Require(Math.Abs(h.Position.X - start.X - 0.6) < 1e-8, "Configured walk speed");
        world.ProbeWall = (_, _, _, _) => new WallContact(new(1, 0, 0), 0.75);
        world.Move(h.Id, new(0, 0, SwimVertical: 1));
        foreach (var points in new[] { 0, 5, 20 })
        {
            h.Stamina = 100; h.Data.State.Points["climbing"] = new() { Ability = "climbing", Points = points };
            Check.Require(world.Climb(h.Id, true), "Ungated valid wall grab"); var y = h.Position.Y; world.Advance(0.25);
            Check.Require(Math.Abs(h.Stamina - (100 - 5 / (1 + 0.05 * points))) < 1e-8 && Math.Abs(h.Position.Y - y - 0.75) < 1e-8, "Climb speed/drain with points");
            world.Climb(h.Id, false);
        }
        h.Data.KeyItems.Add("spikes"); h.Stamina = 100; world.Climb(h.Id, true); world.Advance(0.25);
        Check.Require(Math.Abs(h.Stamina - 99.375) < 1e-8, "Spikes applies after point reduction");
        h.Stamina = 0.01; world.Advance(0.1); Check.Require(h.Stamina == 0 && !h.Climbing, "Affordable drain and synchronous exhaustion");
        h.Stamina = 100; world.ProbeWall = (_, _, _, _) => new WallContact(new(0, 1, 0), 0.1);
        Check.Require(!world.Climb(h.Id, true), "Nonvertical face rejects");
        world.ProbeWall = (_, _, _, _) => new WallContact(new(1, 0, 0), 0.751);
        Check.Require(!world.Climb(h.Id, true), "Beyond capsule reach rejects");
        world.ProbeWall = (_, _, _, _) => new WallContact(new(1, 0, 0), 0.5); world.Climb(h.Id, true);
        var beforeJump = h.Position; world.Move(h.Id, new(0, 0, Jump: true, JumpHeld: true)); world.Advance(0.1);
        Check.Require(!h.Climbing && h.Position.Y > beforeJump.Y && h.Position.X == beforeJump.X && h.Position.Z == beforeJump.Z, "Jump detach has no wall-flip impulse");
        h.Blocking = true; h.Climbing = true; h.StunUntil = world.Elapsed + 10;
        world.SetConnected(h.Id, false); world.SetConnected(h.Id, true);
        Check.Require(!h.Blocking && !h.Climbing, "Reconnect clears held defences even while stunned");
        Console.WriteLine("Movement: walk, ungated wall qualification, point/Spikes drain, exhaustion and ordinary jump detach passed (injected wall unit check, not native collision).");
    }
}
