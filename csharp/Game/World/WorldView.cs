using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Entities;

namespace Pixlnd.Game.World;

public sealed class Coordinates
{
    public Position Origin { get; set; }
    public Vector3 Native(Position p) => new((float)(p.X - Origin.X), (float)(p.Y - Origin.Y), (float)(p.Z - Origin.Z));
    public Position Logical(Vector3 p) => Origin + new Position(p.X, p.Y, p.Z);
}

public partial class WorldView : Node3D
{
    private Expedition world = null!;
    private Coordinates coordinates = null!;
    private GeneratorDesign design = null!;
    private Position lastOrigin;
    private readonly Dictionary<(int X, int Z), StaticBody3D> zones = [];
    private readonly Dictionary<string, (Node3D Node, Position At)> scenery = [];
    private readonly Dictionary<(int X, int Z), List<string>> decorated = [];
    private (int X, int Z) decorating;
    private readonly Dictionary<Pixlnd.Domain.Simulation.Land, Position> villageCentres = [];
    private readonly StandardMaterial3D ground = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1 };
    public int ZoneSize => (int)design.Terrain.ZoneBlocks;
    public int ZoneCount => zones.Count;

    public void Setup(Expedition simulation, Coordinates space, GeneratorDesign configuration)
    {
        world = simulation; coordinates = space; design = configuration; lastOrigin = coordinates.Origin;
    }

    public void Stream(Position focus, bool warm = false, int? collisionRadius = null)
    {
        var cx = (int)Math.Floor(focus.X / ZoneSize); var cz = (int)Math.Floor(focus.Z / ZoneSize);
        var radius = collisionRadius ?? (warm ? 1 : (int)design.Terrain.ViewZones);
        var budget = collisionRadius is not null ? (2 * radius + 1) * (2 * radius + 1) : warm ? 9 : 1;
        for (var ring = 0; ring <= radius && budget > 0; ring++)
            for (var dx = -ring; dx <= ring && budget > 0; dx++)
                for (var dz = -ring; dz <= ring && budget > 0; dz++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != ring || zones.ContainsKey((cx + dx, cz + dz))) continue;
                    var at = new Position((cx + dx) * (double)ZoneSize, 0, (cz + dz) * (double)ZoneSize);
                    if (!world.Generator.InBounds(at)) continue;
                    BuildZone(cx + dx, cz + dz); budget--;
                }
        foreach (var key in zones.Keys.Where(k => Math.Abs(k.X - cx) > (collisionRadius ?? (int)design.Terrain.ViewZones + 1) || Math.Abs(k.Z - cz) > (collisionRadius ?? (int)design.Terrain.ViewZones + 1)).ToArray())
        {
            NativePhysics.ReleaseRuntimeShapes(zones[key]); zones[key].QueueFree(); zones.Remove(key);
        }
        var rebase = lastOrigin != coordinates.Origin;
        if (rebase)
            foreach (var (key, node) in zones) node.Position = coordinates.Native(new(key.X * (double)ZoneSize, 0, key.Z * (double)ZoneSize));
        var reach = (double)design.InitialEncounters.DistanceMax + radius * ZoneSize + (double)design.InitialEncounters.Ruins.Bounds.Second;
        var nearby = world.Lands.Values.Where(l => (VillageCentre(l) - focus).HorizontalLength <= reach).ToArray();
        foreach (var key in decorated.Keys.Where(k => !nearby.Any(l => (l.X, l.Z) == k)).ToArray())
        {
            foreach (var id in decorated[key]) { NativePhysics.ReleaseRuntimeShapes(scenery[id].Node); scenery[id].Node.QueueFree(); scenery.Remove(id); }
            decorated.Remove(key);
        }
        foreach (var land in nearby)
            if (!decorated.ContainsKey((land.X, land.Z)))
            {
                decorating = (land.X, land.Z); decorated.Add(decorating, []); Decorate(land);
            }
        if (rebase)
            foreach (var (node, at) in scenery.Values) node.Position = coordinates.Native(at);
        lastOrigin = coordinates.Origin;
    }

    private Position VillageCentre(Pixlnd.Domain.Simulation.Land land)
    {
        if (villageCentres.TryGetValue(land, out var cached)) return cached;
        var village = land.Plan.Village;
        var centre = new Position(village.Centre[0], village.Height, village.Centre[1]);
        villageCentres.Add(land, centre); return centre;
    }

    public void BuildZone(int x, int z)
    {
        if (zones.ContainsKey((x, z))) return;
        var mesh = VoxelMesher.Columns(x * ZoneSize, z * ZoneSize, ZoneSize, ZoneSize, (float)design.Terrain.Height.Min, world.HeightAt, world.Generator.SurfaceColor);
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = ground });
        body.AddChild(new CollisionShape3D { Shape = mesh.CreateTrimeshShape() });
        AddChild(body); body.Position = coordinates.Native(new(x * (double)ZoneSize, 0, z * (double)ZoneSize));
        zones.Add((x, z), body);
        var water = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new(ZoneSize, ZoneSize) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new(design.Terrain.WaterColor), Roughness = 0.25f },
            Position = new(ZoneSize / 2f, (float)world.Generator.SeaLevel + 0.01f, ZoneSize / 2f)
        };
        body.AddChild(water);
    }

    private void AddScenery(string id, Node3D node, Position at)
    {
        AddChild(node); node.Position = coordinates.Native(at); scenery.Add(id, (node, at)); decorated[decorating].Add(id);
    }

    private void Decorate(Pixlnd.Domain.Simulation.Land land)
    {
        var settlement = System.Text.Json.JsonSerializer.Deserialize<GeneratorDesignSettlement>(design.Settlement.GetRawText(), Pixlnd.Domain.DomainJson.CreateOptions())!;
        var village = land.Plan.Village;
        var colors = settlement.StyleColors.Entries.Single(e => e.Key == village.Style).Value;
        var buildings = settlement.Buildings;
        for (var i = 0; i < buildings.Count; i++)
        {
            var kind = buildings[i]; var angle = i * Math.Tau / buildings.Count;
            var size = settlement.Footprint.Entries.FirstOrDefault(e => e.Key == kind)?.Value ?? settlement.Footprint.Default;
            var at = new Position(village.Centre[0] + Math.Sin(angle) * settlement.RingRadius, village.Height, village.Centre[1] + Math.Cos(angle) * settlement.RingRadius);
            var building = new Node3D();
            var w = (float)size[0]; var h = (float)size[1]; var d = (float)size[2];
            // Door faces the square; the service marker is outside, never buried inside a solid box.
            building.Rotation = new(0, (float)angle, 0);
            building.AddChild(Box(new(w, h, 0.3f), new(0, h / 2, d / 2), new(colors[0]), true));
            building.AddChild(Box(new(0.3f, h, d), new(-w / 2, h / 2, 0), new(colors[0]), true));
            building.AddChild(Box(new(0.3f, h, d), new(w / 2, h / 2, 0), new(colors[0]), true));
            building.AddChild(Box(new(w + 0.6f, 0.6f, d + 0.6f), new(0, h, 0), new(colors[1]), true));
            AddScenery($"village/{land.X},{land.Z}/{i}", building, at + new Position(Math.Sin(angle) * (d / 2 + 1), 0, Math.Cos(angle) * (d / 2 + 1)));
        }
        foreach (var npc in world.Services(land.X, land.Z))
        {
            var node = new Node3D();
            node.AddChild(Box(new(0.6f, 1.1f, 0.4f), new(0, 0.65f, 0), new(settlement.Npc.Color), false));
            node.AddChild(Box(new(0.5f, 0.5f, 0.5f), new(0, 1.45f, 0), new("e8c99a"), false));
            node.AddChild(Sign(npc.Service.Replace('-', ' '), 2.2f, Colors.White));
            AddScenery(npc.Id, node, npc.Position);
        }
        foreach (var site in world.Sites.Values.Where(s => s.Land == land))
        {
            var layout = site.Geometry;
            if (layout.Family == SavedSiteFamily.Ruins)
            {
                // Component boundaries are united first: overlapping room/corridor edges never close a doorway.
                var cells = new HashSet<(int X, int Z)>();
                foreach (var c in layout.Components)
                    for (var x = (int)Math.Ceiling(c[0]); x < c[0] + c[2]; x++)
                        for (var z = (int)Math.Ceiling(c[1]); z < c[1] + c[3]; z++) cells.Add((x, z));
                var entryX = layout.Entry[0]; var entryZ = layout.Entry[1];
                foreach (var cell in cells)
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        if (cells.Contains((cell.X + dx, cell.Z + dz))) continue;
                        if (Math.Abs(cell.X - entryX) <= (double)design.InitialEncounters.Ruins.Door.First / 2 && Math.Abs(cell.Z - entryZ) < 1) continue;
                        var at = new Position(cell.X + 0.5 + dx * 0.5, layout.Floor, cell.Z + 0.5 + dz * 0.5);
                        var height = (float)design.InitialEncounters.Ruins.Ceiling;
                        AddScenery($"{site.Id}/wall/{cell.X},{cell.Z}/{dx},{dz}", Box(new(dx == 0 ? 1 : 0.2f, height, dz == 0 ? 1 : 0.2f), new(0, height / 2, 0), new("686a73"), true), at);
                    }
            }
            var marker = new Node3D(); marker.AddChild(Sign($"{layout.Family} — explore / defeat guards", 4, new("f2db78")));
            AddScenery(site.Id + "/marker", marker, new(layout.Entry[0], layout.Floor, layout.Entry[1]));
        }
    }

    public static Node3D Box(Vector3 size, Vector3 offset, Color color, bool solid)
    {
        Node3D node = solid ? new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 } : new Node3D();
        node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = offset, MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f } });
        if (solid) node.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = offset });
        return node;
    }

    public static Label3D Sign(string text, float y, Color color) => new()
    {
        Text = text,
        Position = new(0, y, 0),
        FontSize = 32,
        PixelSize = 0.008f,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        Modulate = color,
        NoDepthTest = false
    };
}
