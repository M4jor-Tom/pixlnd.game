using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.World;

namespace Pixlnd.Game.Tests;

internal static class CombatSceneChecks
{
    internal static async Task Run(Main game)
    {
        var world = new Expedition(game.Catalog, (long)game.Design.Terrain.SeedDefault);
        var hero = world.CreateHero("native-hero", "goblin", "ranger", "Archer");
        var enemy = world.Enemies.Values.First(e => e.Assignment.Role == SavedRole.Ranged && !e.Assignment.Boss && world.Sites[e.SiteId].Geometry.Family != SavedSiteFamily.Ruins);
        var graph = world.CaptureCheckpoint();
        foreach (var site in graph.World.Sites.Values)
        {
            foreach (var mob in site.Mobs.Values.Where(m => m.Mob != enemy.Id)) { mob.Value.Hp = 0; mob.Value.Dead = true; }
            site.Cleared = site.Mobs.Values.All(m => m.Value.Dead);
        }
        var home = enemy.Position;
        graph.World.Characters[hero.Id].Position = (home + new Position(0, 0, 8)).ToList();
        world = Expedition.FromCheckpoint(game.Catalog, graph); game.Install(world, hero.Id);
        hero = game.Hero!; enemy = world.Enemies[enemy.Id];
        game.Running = false;
        var wall = WorldView.Box(new(8, 6, 0.5f), new(0, 3, 0), new("605b70"), true);
        game.AddChild(wall); wall.Position = game.Coordinates.Native(home + new Position(0, 0, 4));
        await game.Frames(3);
        WorldSceneChecks.Require(world.SightBlocked!(hero.Position, enemy.Position), "real wall blocks authoritative sight");
        var small = world.Capsule(hero.Id); var boss = world.Enemies.Values.First(e => e.Assignment.Boss);
        WorldSceneChecks.Require(world.Capsule(boss.Id).Height > small.Height, "large boss and small race have distinct native capsules");
        foreach (var actor in new[] { hero.Id, boss.Id })
        {
            var from = home + new Position(0, 0, 8);
            var result = game.Physics!.Sweep(actor, from, home);
            WorldSceneChecks.Require(result.Z > home.Z + 4, "small/boss capsule sweep cannot cross solid wall");
        }
        var enemyHp = enemy.Hp; var heroHp = hero.Hp;
        world.Aim(hero.Id, new(0, 0, -1));
        game.Controls!.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
        await game.Frames(1);
        WorldSceneChecks.Require(world.Projectiles.Count > 0, "actual native attack control creates an authoritative arrow");
        var stopped = 0;
        for (var i = 0; i < 360; i++)
        {
            world.Advance(1.0 / 60);
            stopped += world.Projectiles.Count;
            WorldSceneChecks.Require(world.Projectiles.All(p => p.Position.Z > home.Z + 4), "arrow never crosses actual wall");
        }
        WorldSceneChecks.Require(stopped > 0 && enemy.Hp == enemyHp && hero.Hp == heroHp && enemy.Position.Z < home.Z + 4, $"several windup periods behind native wall cause no damage or body crossing (enemy {enemy.Hp}/{enemyHp}, hero {hero.Hp}/{heroHp}, offset {enemy.Position - home})");
        // Direct adapter navigation is exercised separately: every proposal is speed bounded and native-swept.
        var fromNav = home;
        var route = new List<Position>();
        for (var i = 0; i < 600 && (fromNav - hero.Position).HorizontalLength > 1; i++)
        {
            var next = game.Physics!.Navigate(fromNav, hero.Position, 0.1);
            WorldSceneChecks.Require((next - fromNav).Length <= 0.100001, "native detour respects the caller speed budget");
            next = game.Physics.Sweep(enemy.Id, fromNav, next); fromNav = next; route.Add(next);
        }
        WorldSceneChecks.Require((fromNav - hero.Position).HorizontalLength < 1 && route.Any(p => Math.Abs(p.X - home.X) > 4), "capsule detour reaches around the open wall end");
        game.Running = true;
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.D, Pressed = true });
        await game.Frames(65);
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.D, Pressed = false });
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = true });
        await game.Frames(70);
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = false });
        WorldSceneChecks.Require(hero.Position.X > home.X + 4 && hero.Position.Z < home.Z + 4, "ordinary controls walk around wall opening");
        await game.Frames(240);
        WorldSceneChecks.Require(hero.Hp < heroHp, "native enemy projectile damage resumes after opening");
        world.Aim(hero.Id, (enemy.Position - hero.Position + new Position(0, (world.Capsule(enemy.Id).Height - small.Height) / 2, 0)).Normalized);
        for (var i = 0; i < 6 && enemy.Alive; i++) { world.Attack(hero.Id); await game.Frames(45); }
        WorldSceneChecks.Require(enemy.Hp < enemyHp, "real ranged attacks damage native enemy when unobstructed");
        if (DisplayServer.GetName() != "headless")
        {
            var delta = enemy.Position - hero.Position;
            var yawAtEnemy = Math.Atan2(-delta.X, -delta.Z);
            game.Controls.Inject(new InputEventMouseMotion { Relative = new((float)((game.Camera!.Yaw - yawAtEnemy) / game.Design.Camera.Sensitivity), 0) });
            await game.Frames(1);
            game.Controls.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
            game.Controls.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false });
            await game.Frames(6);
            await game.Capture("native-fighting.png");
        }
        var initialXp = hero.Portable.State.Xp;
        var shot = game.Design.Movesets.Entries.Single(e => e.Key == "bow").Value.GetProperty("m1");
        for (var i = 0; i < 35 && enemy.Alive && hero.Alive; i++)
        {
            if (hero.Hp < hero.MaxHp * 0.6) world.UseConsumable(hero.Id, 0);
            var delta = enemy.Position - hero.Position;
            var flight = delta.HorizontalLength / shot.GetProperty("speed").GetDouble();
            world.Aim(hero.Id, (delta + new Position(0, (world.Capsule(enemy.Id).Height - small.Height) / 2 + shot.GetProperty("gravity").GetDouble() * flight * flight / 2, 0)).Normalized);
            game.Controls.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
            game.Controls.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false });
            await game.Frames(30);
        }
        WorldSceneChecks.Require(!enemy.Alive && hero.Alive && hero.Portable.State.Xp > initialXp, "native control arrows finish a real enemy and award XP");
        var reward = world.Drops.Values.OrderBy(d => (d.Position - hero.Position).Length).FirstOrDefault();
        WorldSceneChecks.Require(reward is not null, "actual kill produces a shared ground reward in this seeded fixture");
        var direction = reward!.Position - hero.Position;
        var yaw = Math.Atan2(-direction.X, -direction.Z);
        game.Controls.Inject(new InputEventMouseMotion { Relative = new((float)((game.Camera!.Yaw - yaw) / game.Design.Camera.Sensitivity), 0) });
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = true });
        for (var i = 0; i < 180 && (reward.Position - hero.Position).Length > game.Design.Loot.Ground.PickupRadius; i++) await game.Frames(1);
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = false });
        game.Controls.Inject(new InputEventKey { PhysicalKeycode = Key.E, Pressed = true });
        await game.Frames(2);
        WorldSceneChecks.Require(!world.Drops.ContainsKey(reward.Id), "ordinary movement and contextual control collect one real shared reward");
        game.Hud!.Toggle("skills"); await game.Frames(2);
        var skills = game.Controls.Skills();
        var skillIndex = Enumerable.Range(0, skills.Count).First(i => skills[i].Row.AlphaTree.Value!.Value.GetProperty("needs").GetInt32() == 0);
        var skill = skills[skillIndex].Id; var rank = hero.Points(skill); var bank = hero.Portable.State.Banked;
        var skillList = game.Hud.FindChildren("*", "ItemList", true, false).OfType<ItemList>().Single();
        WorldSceneChecks.Require(Enumerable.Range(0, skillList.ItemCount).All(i => !skillList.GetItemText(i).Contains("../", StringComparison.Ordinal) && !skillList.GetItemText(i).Contains("X%", StringComparison.Ordinal)), "native skill rows do not present historical source prose as runtime effects");
        skillList.Select(skillIndex);
        WorldSceneChecks.Require(hero.Points(skill) == rank, "selecting native skill row never spends");
        var spend = game.Hud.FindChildren("*", "Button", true, false).OfType<Button>().Single(b => b.Text == "Spend one point");
        var click = spend.GlobalPosition + spend.Size / 2;
        game.Controls.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = click, GlobalPosition = click });
        game.Controls.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = click, GlobalPosition = click });
        await game.Frames(2);
        WorldSceneChecks.Require(hero.Points(skill) == rank + 1 && hero.Portable.State.Banked == bank - 1, "explicit native Spend button invests an actually earned point");
        if (DisplayServer.GetName() != "headless") await game.Capture("native-skills.png");
        game.Hud.Close();
        GD.Print("PASS native combat: real wall/LOS/arrows, small and boss sweeps, bounded native detour, ordinary open-end movement, two-way damage, kill XP, shared pickup and explicit earned skill spend");
        if (DisplayServer.GetName() != "headless") await game.Capture("native-fight.png");
        wall.QueueFree();
    }
}
