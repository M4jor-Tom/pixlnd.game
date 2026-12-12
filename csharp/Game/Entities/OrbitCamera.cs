using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.World;

namespace Pixlnd.Game.Entities;

public partial class OrbitCamera : Camera3D
{
    private GeneratorDesignCamera design = null!;
    private Coordinates coordinates = null!;
    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = -0.3f;
    public double Distance { get; private set; }
    public Position Forward => new(-Math.Sin(Yaw), 0, -Math.Cos(Yaw));
    public Position Right => new(Math.Cos(Yaw), 0, -Math.Sin(Yaw));
    public Position Aim => new(-Math.Sin(Yaw) * Math.Cos(Pitch), Math.Sin(Pitch), -Math.Cos(Yaw) * Math.Cos(Pitch));

    public void Setup(GeneratorDesignCamera config, Coordinates space)
    {
        design = config; coordinates = space; Distance = design.Distance.Default; Current = true; Far = 1200;
    }
    public void Look(Vector2 delta)
    {
        Yaw -= delta.X * (float)design.Sensitivity;
        Pitch = Mathf.Clamp(Pitch - delta.Y * (float)design.Sensitivity, Mathf.DegToRad((float)design.PitchDeg[0]), Mathf.DegToRad((float)design.PitchDeg[1]));
    }
    public void Zoom(int direction) => Distance = Math.Clamp(Distance + direction * design.Distance.Step, design.Distance.Min, design.Distance.Max);

    public void Follow(Hero hero, double height, NativePhysics physics) => Follow(hero.Position, height, physics.Ray);

    public void Follow(Position feet, double height, Func<Position, Position, Position?> ray)
    {
        var eye = feet + new Position(0, height * design.EyeHeightFactor, 0);
        var desired = eye - Aim * Distance + Right * design.ShoulderOffset;
        var hit = ray(eye, desired);
        if (hit is { } wall) desired = wall + (eye - wall).Normalized * 0.15;
        var position = coordinates.Native(desired); var rotation = new Vector3(Pitch, Yaw, 0);
        if (GlobalPosition != position) GlobalPosition = position;
        if (Rotation != rotation) Rotation = rotation;
    }
}
