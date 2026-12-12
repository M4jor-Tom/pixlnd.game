using Godot;

namespace Pixlnd.Game.Tests;

internal static class InputSceneChecks
{
    internal static async Task Run(Main game)
    {
        game.Start((long)game.Design.Terrain.SeedDefault, "human", "mage", "Caster");
        var world = game.World!; var hero = game.Hero!;
        await game.Frames(3);
        WorldSceneChecks.Require(game.Hud!.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains("Caster · human mage", StringComparison.Ordinal)), "replacement-session HUD resets its refresh deadline");
        var input = game.Controls!;
        input.Inject(new InputEventMouseMotion { Relative = new(80, 20) });
        WorldSceneChecks.Require(game.Camera!.Yaw != 0, "native mouse control orbits camera");
        var distance = game.Camera.Distance;
        input.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
        WorldSceneChecks.Require(game.Camera.Distance < distance, "wheel adjusts configured camera distance");
        input.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = true });
        await game.Frames(8);
        var before = hero.Position;
        input.Inject(new InputEventKey { PhysicalKeycode = Key.B, Pressed = true });
        var elapsed = world.Elapsed;
        await game.Frames(15);
        WorldSceneChecks.Require(game.Hud!.Panel == "inventory" && (hero.Position - before).HorizontalLength < 0.01 && world.Elapsed > elapsed, "inventory clears movement without pausing authority");
        var coins = hero.Portable.State.Coins; var bag = hero.Portable.State.Bag.Sum(i => (int)i.Count);
        game.Hud.FindChildren("*", "ItemList", true, false).OfType<ItemList>().Single().Select(0);
        var slot = game.Hud.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().Single();
        WorldSceneChecks.Require(slot.GetItemText(slot.Selected) == "main-hand" && Enumerable.Range(0, slot.ItemCount).All(i => slot.GetItemText(i) != "unknown-0"), "inventory offers usable admitted slots, not the empty historical slot");
        WorldSceneChecks.Require(hero.Portable.State.Coins == coins && hero.Portable.State.Bag.Sum(i => (int)i.Count) == bag, "opening/selection does not transact inventory");
        if (DisplayServer.GetName() != "headless") await game.Capture("native-inventory.png");
        input.Inject(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
        WorldSceneChecks.Require(!game.Hud.Modal, "Escape closes active panel without opening menu");
        await game.Frames(10);
        WorldSceneChecks.Require((hero.Position - before).HorizontalLength < 0.01, "closing requires fresh movement input");
        input.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = false });
        input.Inject(new InputEventKey { PhysicalKeycode = Key.W, Pressed = true });
        await game.Frames(10);
        before = hero.Position;
        input.Inject(new InputEventKey { PhysicalKeycode = Key.M, Pressed = true });
        await game.Frames(10);
        WorldSceneChecks.Require(game.Hud.Panel == "map" && (hero.Position - before).HorizontalLength > 0.25, "map preserves already committed movement");
        var yaw = game.Camera.Yaw;
        input.Inject(new InputEventMouseMotion { Relative = new(150, 100) });
        WorldSceneChecks.Require(game.Camera.Yaw == yaw, "map blocks new look");
        input.Inject(new InputEventKey { PhysicalKeycode = Key.M, Pressed = true });
        input.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });
        var mp = hero.Mp;
        await game.Frames(15);
        game._Notification((int)Node.NotificationApplicationFocusOut);
        WorldSceneChecks.Require(!input.SpecialHeld, "focus loss clears unfinished charge without release-to-fire");
        input.Inject(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false });
        game._Notification((int)Node.NotificationApplicationFocusIn);
        input.Clear();
        WorldSceneChecks.Require(hero.Mp >= mp && !world.Attack(hero.Id, true), "cancelled native charge cannot fire or spend MP");
        input.Inject(new InputEventKey { PhysicalKeycode = Key.F3, Pressed = true });
        input.Inject(new InputEventKey { PhysicalKeycode = Key.F3, Pressed = true });
        await game.Frames(8);
        WorldSceneChecks.Require(game.Hud.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains("logical (", StringComparison.Ordinal)), "full native profiling prints scalar position without recursion");
        GD.Print("PASS native input: camera/zoom, live modal, no implicit transaction, fresh-input close, map momentum/gating, focus cancellation and full F3 overlay");
    }
}
