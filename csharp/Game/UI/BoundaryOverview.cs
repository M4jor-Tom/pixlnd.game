using Godot;

namespace Pixlnd.Game.UI;

public partial class BoundaryOverview : Control
{
    public Main Game { get; set; } = null!;
    public RemotePlay? Remote { get; set; }
    public override void _Process(double delta) => QueueRedraw();
    public override void _Draw()
    {
        var state = Remote?.MapState;
        if (state is null && Game?.World is { } world && Game.Hero is { } hero) state = (world.Generator.Minimum, world.Generator.Maximum, hero.Position);
        if (state is not { } map) return;
        var rect = new Rect2(new(10, 10), Size - new Vector2(20, 20));
        DrawRect(rect, new("101d2d")); DrawRect(rect, new("9ab7c7"), false, 2);
        var scale = map.Maximum - map.Minimum;
        var at = new Vector2((float)((map.Position.X - map.Minimum) / scale), (float)((map.Position.Z - map.Minimum) / scale));
        DrawCircle(rect.Position + rect.Size * at, 5, new("ffd86b"));
    }
}
