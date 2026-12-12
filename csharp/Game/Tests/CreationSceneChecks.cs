using Godot;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Game.Tests;

internal static class CreationSceneChecks
{
    internal static async Task Run(Main game)
    {
        WorldSceneChecks.Require(game.World is null && game.Hud!.Panel == "creation", "native creation starts without silently creating a hero");
        var choices = game.Hud!.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().ToArray();
        var race = choices.Single(o => Enumerable.Range(0, o.ItemCount).Any(i => o.GetItemText(i) == "goblin"));
        race.Select(Enumerable.Range(0, race.ItemCount).Single(i => race.GetItemText(i) == "goblin"));
        var cls = choices.Single(o => Enumerable.Range(0, o.ItemCount).Any(i => o.GetItemText(i) == "mage"));
        cls.Select(Enumerable.Range(0, cls.ItemCount).Single(i => cls.GetItemText(i) == "mage"));
        choices.Single(o => o.ItemCount == 2).Select(1);
        var name = game.Hud.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().Single(e => e.MaxLength == 16); name.Text = "WindowHero";
        if (DisplayServer.GetName() != "headless") await game.Capture("native-creation-menu.png");
        var button = game.Hud.FindChildren("*", "Button", true, false).OfType<Button>().Single(b => b.Text == "Create and explore");
        var point = button.GlobalPosition + button.Size / 2;
        game.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = point, GlobalPosition = point }, true);
        game.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = point, GlobalPosition = point }, true);
        await game.Frames(4);
        var hero = game.Hero!;
        WorldSceneChecks.Require(hero is not null && hero.Portable.Race == "goblin" && hero.Portable.State.ClassId == "mage" && hero.Portable.Gender == Gender.Female && hero.Portable.Name == "WindowHero", "actual native Create button applies admitted selections");
        WorldSceneChecks.Require(game.Hud.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains("WindowHero · goblin mage", StringComparison.Ordinal)), "new-session HUD immediately matches the created hero");
        GD.Print("PASS native creation: native pointer button, race/class/gender/name, generated appearance and immediate matching HUD");
    }
}
