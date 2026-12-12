using Godot;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.World;

namespace Pixlnd.Game.Entities;

public partial class NativePhysics : Node3D
{
    private Expedition world = null!;
    private Coordinates coordinates = null!;
    private double stepUp, simulationRadius;
    public Dictionary<string, CharacterBody3D> Bodies { get; } = [];
    private readonly Dictionary<string, (Position Goal, Queue<Position> Path)> routes = [];

    public void Setup(Expedition simulation, Coordinates space, double maximumStep, double radius)
    {
        world = simulation; coordinates = space; stepUp = maximumStep; simulationRadius = radius;
        world.SweepBody = Sweep;
        world.Raycast = Ray;
        world.SightBlocked = (from, to) => (to - from).Length > 0.00001 && Ray(from, to) is not null;
        world.ProbeWall = Probe;
        world.Navigate = Navigate;
    }

    public CharacterBody3D Body(string actor)
    {
        if (Bodies.TryGetValue(actor, out var existing)) return existing;
        var size = world.Capsule(actor);
        var body = new CharacterBody3D { CollisionLayer = 2, CollisionMask = 1, SafeMargin = 0.001f };
        body.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = (float)size.Radius, Height = (float)size.Height }, Position = new(0, (float)size.Height / 2, 0) });
        AddChild(body); Bodies.Add(actor, body); return body;
    }

    public Position Sweep(string actor, Position from, Position to)
    {
        var body = Body(actor); var start = coordinates.Native(from);
        if (body.Position != start) body.Position = start;
        var motion = coordinates.Native(to) - body.Position;
        for (var i = 0; i < 3 && motion.LengthSquared() > 0.00000001f; i++)
        {
            var collision = body.MoveAndCollide(motion, safeMargin: 0.001f);
            if (collision is null) break;
            motion = collision.GetRemainder().Slide(collision.GetNormal());
        }
        return coordinates.Logical(body.Position);
    }

    public void Synchronize(Position? focus = null)
    {
        var heroes = world.Heroes.Values.Where(h => focus is null || h.Connected && (h.Position - focus.Value).HorizontalLength <= simulationRadius).ToArray();
        foreach (var hero in heroes) Place(hero.Id, hero.Position);
        var nearby = world.Enemies.Values.Where(e => e.Alive && heroes.Any(h => h.Connected && (e.Position - h.Position).HorizontalLength <= simulationRadius) && (focus is null || (e.Position - focus.Value).HorizontalLength <= simulationRadius)).ToArray();
        foreach (var enemy in nearby) Place(enemy.Id, enemy.Position);
        var active = nearby.Select(e => e.Id).Concat(heroes.Select(h => h.Id)).ToHashSet();
        foreach (var id in Bodies.Keys.Where(id => !active.Contains(id)).ToArray())
        {
            ReleaseRuntimeShapes(Bodies[id]); Bodies[id].QueueFree(); Bodies.Remove(id);
        }
    }

    // Native nodes retain their own references until freed; release the C# owners before physics-server shutdown.
    public static void ReleaseRuntimeShapes(Node root)
    {
        if (root is CollisionShape3D collision) collision.Shape?.Dispose();
        foreach (var child in root.GetChildren()) ReleaseRuntimeShapes(child);
    }

    private void Place(string actor, Position at)
    {
        var body = Body(actor); var position = coordinates.Native(at);
        if (body.Position != position) body.Position = position;
    }

    public Position? Ray(Position from, Position to)
    {
        if ((to - from).Length < 0.000001) return null;
        var query = PhysicsRayQueryParameters3D.Create(coordinates.Native(from), coordinates.Native(to), 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? null : coordinates.Logical(hit["position"].AsVector3());
    }

    private bool ClearSegment(string actor, Position from, Position to)
    {
        var body = Body(actor);
        return !body.TestMove(new Transform3D(Basis.Identity, coordinates.Native(from)), coordinates.Native(to) - coordinates.Native(from), safeMargin: 0.001f);
    }

    public Position Navigate(Position from, Position target, double budget)
    {
        var actor = world.Enemies.Values.Where(e => e.Alive).MinBy(e => (e.Position - from).Length)!;
        if (ClearSegment(actor.Id, from, target)) return Step(from, target, budget);
        if (!routes.TryGetValue(actor.Id, out var route) || (route.Goal - target).HorizontalLength > 1 || route.Path.Count == 0)
        {
            route = (target, FindPath(actor.Id, from, target)); routes[actor.Id] = route;
        }
        while (route.Path.Count > 0 && (route.Path.Peek() - from).HorizontalLength < 0.15) route.Path.Dequeue();
        return route.Path.Count == 0 ? from : Step(from, route.Path.Peek(), budget);
    }

    private static Position Step(Position from, Position to, double budget) => from + (to - from).Horizontal.Normalized * Math.Min(budget, (to - from).HorizontalLength);

    private Queue<Position> FindPath(string actor, Position from, Position target)
    {
        var start = ((int)Math.Floor(from.X), (int)Math.Floor(from.Z));
        var goal = ((int)Math.Floor(target.X), (int)Math.Floor(target.Z));
        var open = new PriorityQueue<(int X, int Z), double>(); open.Enqueue(start, 0);
        var previous = new Dictionary<(int X, int Z), (int X, int Z)>();
        var cost = new Dictionary<(int X, int Z), double> { [start] = 0 };
        Position At((int X, int Z) cell) => cell == start ? from : new(cell.X + 0.5, world.HeightAt(cell.X, cell.Z), cell.Z + 0.5);
        // ponytail: 1024-node local search; a streamed navigation mesh is the upgrade for long labyrinth routes.
        for (var visited = 0; open.Count > 0 && visited < 1024; visited++)
        {
            var cell = open.Dequeue();
            if (cell == goal)
            {
                var path = new List<Position>();
                while (cell != start) { path.Add(At(cell)); cell = previous[cell]; }
                path.Reverse(); return new(path);
            }
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var next = (X: cell.X + dx, Z: cell.Z + dz);
                var candidate = At(next);
                if (!world.Generator.InBounds(candidate) || Math.Abs(candidate.Y - At(cell).Y) > stepUp || !ClearSegment(actor, At(cell), candidate)) continue;
                var score = cost[cell] + 1;
                if (cost.TryGetValue(next, out var old) && old <= score) continue;
                cost[next] = score; previous[next] = cell;
                open.Enqueue(next, score + Math.Abs(next.X - goal.Item1) + Math.Abs(next.Z - goal.Item2));
            }
        }
        return [];
    }

    public WallContact? Probe(string id, Position feet, Position facing, double reach)
    {
        var size = world.Capsule(id);
        var from = feet + new Position(0, size.Height / 2, 0);
        var query = PhysicsRayQueryParameters3D.Create(coordinates.Native(from), coordinates.Native(from + facing * (size.Radius + reach)), 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0) return null;
        var normal = hit["normal"].AsVector3(); var at = coordinates.Logical(hit["position"].AsVector3());
        return new(new(normal.X, normal.Y, normal.Z), Math.Max(0, (at - from).Length - size.Radius));
    }
}
