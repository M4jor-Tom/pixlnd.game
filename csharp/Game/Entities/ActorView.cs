using Godot;
using Pixlnd.Domain.Simulation;
using Pixlnd.Domain.Generated;
using Pixlnd.Game.World;

namespace Pixlnd.Game.Entities;

public partial class ActorView : Node3D
{
    private Node3D rig = null!;
    private GeneratorDesignFeel feel = null!;
    private Node3D leftLeg = null!, rightLeg = null!, rightArm = null!;
    private Label3D caption = null!;
    private double lastHp;
    private double swingUntil;
    private double flashUntil;
    private Vector3 previous;
    private float yaw = float.NaN;
    private bool wasMoving, wasSwinging;
    private string lastCaption = "";
    private Color lastCaptionColor;
    private Node3D? weaponView;
    private string equipped = "";
    private readonly List<(Label3D Label, double End, Vector3 At)> numbers = [];

    public void Build(double height, Color skin, Color coat, string weapon, string title, GeneratorDesignFeel feedback, Color? hair = null)
    {
        feel = feedback;
        rig = new Node3D(); AddChild(rig);
        rig.Scale = Vector3.One * (float)height;
        rig.AddChild(WorldView.Box(new(0.35f, 0.3f, 0.28f), new(0, 0.8f, 0), skin, false));
        if (hair is { } tint) rig.AddChild(WorldView.Box(new(0.36f, 0.1f, 0.29f), new(0, 0.98f, 0), tint, false));
        rig.AddChild(WorldView.Box(new(0.34f, 0.34f, 0.23f), new(0, 0.48f, 0), coat, false));
        foreach (var x in new[] { -0.1f, 0.1f })
            rig.AddChild(WorldView.Box(new(0.05f, 0.045f, 0.03f), new(x, 0.84f, -0.15f), new("202533"), false));
        leftLeg = WorldView.Box(new(0.12f, 0.3f, 0.16f), new(0, -0.13f, 0), coat.Darkened(0.25f), false);
        leftLeg.Position = new(-0.1f, 0.3f, 0); rig.AddChild(leftLeg);
        rightLeg = WorldView.Box(new(0.12f, 0.3f, 0.16f), new(0, -0.13f, 0), coat.Darkened(0.25f), false);
        rightLeg.Position = new(0.1f, 0.3f, 0); rig.AddChild(rightLeg);
        var arm = WorldView.Box(new(0.12f, 0.3f, 0.13f), new(0, -0.12f, 0), skin, false);
        arm.Position = new(-0.25f, 0.58f, 0); rig.AddChild(arm);
        rightArm = WorldView.Box(new(0.12f, 0.3f, 0.13f), new(0, -0.12f, 0), skin, false);
        rightArm.Position = new(0.25f, 0.58f, 0); rig.AddChild(rightArm);
        Equip(weapon);
        caption = WorldView.Sign(title, (float)height + 0.45f, Colors.White); AddChild(caption);
    }

    public override void _ExitTree()
    {
        foreach (var item in numbers)
            if (GodotObject.IsInstanceValid(item.Label) && !item.Label.IsQueuedForDeletion()) item.Label.QueueFree();
    }

    public void Equip(string weapon)
    {
        if (equipped == weapon) return;
        equipped = weapon;
        weaponView?.QueueFree(); weaponView = null;
        if (weapon.Length == 0) return;
        var ranged = weapon is "bow" or "crossbow" or "boomerang";
        weaponView = WorldView.Box(new(ranged ? 0.5f : 0.07f, ranged ? 0.07f : 0.5f, 0.07f), new(0, -0.15f, -0.15f), ranged ? new("a87944") : new("bfd3e6"), false);
        rightArm.AddChild(weaponView);
    }

    public void Swing(double now) => swingUntil = now + 0.25;

    public void UpdateActor(Vector3 position, Position facing, double hp, double maxHp, string title, string? warning, double now, bool alive)
    {
        if (position != previous) Position = position;
        if (Visible != alive) Visible = alive;
        var moving = position.DistanceTo(previous) > 0.001f; previous = position;
        if (facing.HorizontalLength > 0)
        {
            var nextYaw = (float)Math.Atan2(-facing.X, -facing.Z);
            if (nextYaw != yaw) { yaw = nextYaw; rig.Rotation = new(0, yaw, 0); }
        }
        var swinging = now < swingUntil;
        if (moving || wasMoving || swinging || wasSwinging)
        {
            var stride = moving ? (float)Math.Sin(now * 12) * 0.45f : 0;
            leftLeg.Rotation = new(stride, 0, 0); rightLeg.Rotation = new(-stride, 0, 0);
            rightArm.Rotation = new(swinging ? -1.5f : stride * 0.5f, 0, 0);
        }
        wasMoving = moving; wasSwinging = swinging;
        if (lastHp > 0 && hp != lastHp)
        {
            var delta = hp - lastHp;
            var rgb = feel.Numbers.Colours.Entries.Single(e => e.Key == (delta > 0 ? "heal" : "hurt")).Value;
            var number = WorldView.Sign($"{(delta > 0 ? "+" : "")}{delta:0}", 0, new((float)rgb[0], (float)rgb[1], (float)rgb[2]));
            number.FontSize = feel.Numbers.FontSize.GetInt32();
            GetParent().AddChild(number);
            numbers.Add((number, now + feel.Numbers.LifeS.GetDouble(), position + Vector3.Up * 2.5f));
            if (delta < 0) flashUntil = now + feel.Impact.ImpactS.GetDouble();
        }
        lastHp = hp;
        var text = $"{title}\n{hp:0}/{maxHp:0}{(warning is null ? "" : "\n! " + warning.ToUpperInvariant())}";
        if (text != lastCaption) { caption.Text = text; lastCaption = text; }
        var color = now < flashUntil ? Colors.Red : warning is null ? Colors.White : new("ffb74c");
        if (color != lastCaptionColor) { caption.Modulate = color; lastCaptionColor = color; }
        foreach (var item in numbers.ToArray())
        {
            if (now >= item.End) { item.Label.QueueFree(); numbers.Remove(item); }
            else { item.Label.Position = item.At + Vector3.Up * (float)((feel.Numbers.LifeS.GetDouble() - item.End + now) / feel.Numbers.LifeS.GetDouble() * feel.Numbers.RiseBlocks.GetDouble()); }
        }
    }
}
