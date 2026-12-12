using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Entities;
using Pixlnd.Game.World;

namespace Pixlnd.Game.Meta;

// A peer-local physics world avoids float precision loss for separated parties.
// Only the server builds these worlds and routes all collision queries to them.
public partial class ServerPhysics : Node
{
    private sealed record Region(SubViewport Viewport, Coordinates Space, WorldView Terrain, NativePhysics Physics,
        Dictionary<string, Node3D> Solids);
    private readonly Dictionary<string, Region> regions = [];
    private Expedition world = null!;
    private GeneratorDesign design = null!;
    public int RegionCount => regions.Count;
    public void Setup(Expedition simulation, GeneratorDesign configuration) { world = simulation; design = configuration; Bind(); }
    public void Synchronize()
    {
        var connected = world.Heroes.Values.Where(h => h.Connected).ToArray();
        foreach (var id in regions.Keys.Where(id => !connected.Any(h => h.Id == id)).ToArray())
        {
            Retire(regions[id]); regions.Remove(id);
        }
        foreach (var hero in connected)
        {
            if (!regions.TryGetValue(hero.Id, out var region))
            {
                // ponytail: peer-region geometry builds synchronously on join; stage chunk preparation if join stalls require it.
                var viewport = new SubViewport { OwnWorld3D = true, Size = new(1, 1), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
                AddChild(viewport);
                var space = new Coordinates { Origin = Origin(hero.Position) };
                var terrain = new WorldView(); viewport.AddChild(terrain); terrain.Setup(world, space, design);
                var physics = new NativePhysics(); viewport.AddChild(physics); physics.Setup(world, space, design.Movement.StepUp, design.Spawns.Ai.SimRadius);
                region = new(viewport, space, terrain, physics, []); regions.Add(hero.Id, region);
            }
            region.Space.Origin = Origin(hero.Position);
            region.Terrain.Stream(hero.Position, collisionRadius: (int)Math.Ceiling(design.Spawns.Ai.SimRadius / region.Terrain.ZoneSize)); // Complete the simulated collision halo before movement.
            region.Physics.Synchronize(hero.Position);
            var radius = (double)design.Spawns.Ai.SimRadius + region.Terrain.ZoneSize;
            var wanted = new HashSet<string>();
            foreach (var site in world.Sites.Values)
                foreach (var obj in world.ContentObjects.Where(o => o.Id.StartsWith(site.Id + "/", StringComparison.Ordinal)
                    && o.Kind != "spikes" && (o.Position - hero.Position).HorizontalLength <= radius && world.ContentVisible(site.Id, o.Id)))
                {
                    wanted.Add(obj.Id);
                    if (!region.Solids.TryGetValue(obj.Id, out var node))
                    {
                        var size = new Vector3((float)obj.Width, (float)obj.Width, (float)obj.Depth);
                        node = WorldView.Box(size, new(0, size.Y / 2, 0), Colors.Gray, true);
                        region.Viewport.AddChild(node); region.Solids.Add(obj.Id, node);
                    }
                    node.Position = region.Space.Native(obj.Position);
                }
            foreach (var id in region.Solids.Keys.Where(id => !wanted.Contains(id)).ToArray())
            {
                NativePhysics.ReleaseRuntimeShapes(region.Solids[id]);
                region.Viewport.RemoveChild(region.Solids[id]); region.Solids[id].QueueFree(); region.Solids.Remove(id);
            }
        }
        Bind();
    }
    public void Clear()
    {
        foreach (var region in regions.Values) Retire(region);
        regions.Clear();
    }
    private void Retire(Region region)
    {
        NativePhysics.ReleaseRuntimeShapes(region.Viewport);
        RemoveChild(region.Viewport); region.Viewport.QueueFree();
    }
    private Position Origin(Position at)
    {
        var zone = (double)design.Terrain.ZoneBlocks;
        return new(Math.Floor(at.X / zone) * zone, 0, Math.Floor(at.Z / zone) * zone);
    }
    private NativePhysics? Near(Position at) => regions.Count == 0 ? null : regions.MinBy(p => (world.Heroes[p.Key].Position - at).Length).Value.Physics;
    private void Bind()
    {
        world.SweepBody = (actor, from, to) => Near(from)?.Sweep(actor, from, to) ?? from;
        world.Raycast = (from, to) => Near(from)?.Ray(from, to) ?? (regions.Count == 0 ? from : null);
        world.SightBlocked = (from, to) => world.Raycast(from, to) is not null;
        world.ProbeWall = (actor, feet, facing, reach) => Near(feet)?.Probe(actor, feet, facing, reach);
        world.Navigate = (from, target, step) => Near(from)?.Navigate(from, target, step) ?? from;
    }
}
