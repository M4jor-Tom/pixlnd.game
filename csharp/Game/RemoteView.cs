using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Entities;
using Pixlnd.Game.World;

namespace Pixlnd.Game;

public partial class RemotePlay
{
    private Node3D? scene;
    private readonly Dictionary<string, ActorView> avatars = [];
    private readonly Dictionary<string, Node3D> props = [];
    public int AvatarCount => avatars.Count;
    private void ClearView()
    {
        if (scene is not null) { NativePhysics.ReleaseRuntimeShapes(scene); RemoveChild(scene); scene.QueueFree(); scene = null; }
        avatars.Clear(); props.Clear(); initialized = false; geography = null; displayed = null; Terrain = null; Camera = null;
    }
    private void InitializeView()
    {
        scene = new(); AddChild(scene);
        // Geometry cache only: no heroes, no Advance, no intentions, no local inventory/combat.
        geography = new(Game.Catalog, Client.Welcome!.Seed);
        var at = Pixlnd.Domain.Simulation.Position.From(Own!.Position); EnsureGeography(at);
        coordinates.Origin = new(Math.Floor(at.X / (double)Game.Design.Terrain.ZoneBlocks) * (double)Game.Design.Terrain.ZoneBlocks, 0, Math.Floor(at.Z / (double)Game.Design.Terrain.ZoneBlocks) * (double)Game.Design.Terrain.ZoneBlocks);
        Terrain = new(); scene.AddChild(Terrain); Terrain.Setup(geography, coordinates, Game.Design); Terrain.Stream(at, true);
        Camera = new(); scene.AddChild(Camera); Camera.Setup(Game.Design.Camera, coordinates);
        initialized = true; UpdateView(); UpdateHud();
    }
    private void EnsureGeography(Position at)
    {
        var reach = (int)Game.Design.Terrain.ViewZones * (int)Game.Design.Terrain.ZoneBlocks;
        foreach (var dx in new[] { -reach, 0, reach })
            foreach (var dz in new[] { -reach, 0, reach })
            {
                var point = at + new Position(dx, 0, dz);
                if (!geography!.Generator.InBounds(point)) continue;
                var land = geography.Generator.LandAt(point); geography.EnsureLand(land.X, land.Z);
            }
    }
    private Position? Ray(Position from, Position to)
    {
        var query = PhysicsRayQueryParameters3D.Create(coordinates.Native(from), coordinates.Native(to), 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? null : coordinates.Logical((Vector3)hit["position"]);
    }
    private static Color Skin(string race) => race switch { "goblin" or "orc" => new("80b969"), "frogman" => new("70baac"), "lizardman" => new("bfa16c"), "undead" => new("dedaca"), _ => new("e2bc94") };
    private void UpdateView()
    {
        var snapshot = Snapshot!; var own = Own!;
        var visible = new HashSet<string>();
        var radius = (int)Game.Design.Terrain.ZoneBlocks * (int)Game.Design.Terrain.ViewZones;
        foreach (var actor in snapshot.Actors)
        {
            var at = Pixlnd.Domain.Simulation.Position.From(actor.Position);
            if (!actor.Connected || (at - Pixlnd.Domain.Simulation.Position.From(own.Position)).HorizontalLength > radius) continue;
            visible.Add(actor.Id);
            var player = actor.Appearance is not null;
            var weapon = player ? actor.MainHand : actor.Role == "melee" ? "sword" : actor.Role == "ranged" ? "bow" : "staff";
            if (!avatars.TryGetValue(actor.Id, out var avatar))
            {
                avatar = new(); scene!.AddChild(avatar);
                var rgb = actor.Appearance?.HairRgb.Value;
                Color? hair = rgb is { Count: 3 } ? new((float)rgb[0] / 255, (float)rgb[1] / 255, (float)rgb[2] / 255) : null;
                avatar.Build(actor.Height, player ? Skin(actor.Kind) : new("d6d3bd"), player ? new("347aaf") : new("793b45"), weapon, actor.Label, Game.Design.Feel, hair);
                avatars.Add(actor.Id, avatar);
            }
            avatar.Equip(weapon);
            // ponytail: direct snapshot poses; add interpolation if measured motion quality requires it.
            avatar.UpdateActor(coordinates.Native(at), Pixlnd.Domain.Simulation.Position.From(actor.Facing), actor.Hp, actor.MaxHp,
                $"{actor.Label}{(actor.Boss ? " ★" : "")} L{actor.Level}", actor.Warning, snapshot.Elapsed, !actor.Dead && (actor.Id != own.Id || Camera!.Distance > 0));
        }
        foreach (var id in avatars.Keys.Where(id => !visible.Contains(id)).ToArray()) { avatars[id].QueueFree(); avatars.Remove(id); }
        visible.Clear();
        void Object(string id, Position at, Vector3 size, Color color, string label, bool solid = false)
        {
            if ((at - Pixlnd.Domain.Simulation.Position.From(own.Position)).HorizontalLength > radius) return;
            visible.Add(id);
            if (!props.TryGetValue(id, out var node))
            {
                node = WorldView.Box(size, new(0, size.Y / 2, 0), color, solid);
                if (label.Length > 0) node.AddChild(WorldView.Sign(label, size.Y + 0.35f, Colors.White));
                scene!.AddChild(node); props.Add(id, node);
            }
            node.Position = coordinates.Native(at);
            ((StandardMaterial3D)node.GetChild<MeshInstance3D>(0).MaterialOverride).AlbedoColor = color;
        }
        foreach (var drop in snapshot.Drops) Object(drop.Id, Pixlnd.Domain.Simulation.Position.From(drop.Position), new(0.35f, 0.35f, 0.35f), drop.Coins > 0 ? new("f2cb51") : new("65d6e6"), drop.Item?.Subtype ?? $"{drop.Coins} coins");
        foreach (var site in snapshot.Sites)
        {
            var trap = 0;
            foreach (var content in geography!.ContentObjects.Where(o => o.Id.StartsWith(site.Id + "/", StringComparison.Ordinal)))
            {
                var phase = content.Kind == "spikes" ? site.Contents.Traps[trap++].Phase : TrapPhase.Idle;
                if (content.Kind == "rubble" ? site.Contents.Rubble[content.Id].Value.Broken : content.Kind != "spikes" && site.Contents.Props[content.Id].Value.Hp <= 0) continue;
                var color = content.Kind == "rubble" ? new Color("797779") : content.Kind != "spikes" ? new("a17952") : phase == TrapPhase.Warning ? new("f6cf60") : phase == TrapPhase.Active ? new("dd4537") : new("747b86");
                Object(content.Id, content.Position, new((float)content.Width, content.Kind == "spikes" ? 0.2f : (float)content.Width, (float)content.Depth), color, content.Kind, content.Kind != "spikes");
            }
            if (!site.Completed && site.Geometry.Captive.Value is { } captive)
                Object(site.Id + "/captive", Pixlnd.Domain.Simulation.Position.From(captive.EnumerateArray().Select(v => v.GetDouble()).ToArray()), new(0.6f, 1.5f, 0.6f), new("ddbe68"), site.Cleared ? "Captive · free in Goals" : "Captive · defeat guards");
        }
        foreach (var shot in snapshot.Shots) Object(shot.Id, Pixlnd.Domain.Simulation.Position.From(shot.Position), new(0.14f, 0.14f, 0.45f), shot.Magical ? new("ff9f4b") : new("a8d7dc"), "");
        foreach (var id in props.Keys.Where(id => !visible.Contains(id)).ToArray()) { NativePhysics.ReleaseRuntimeShapes(props[id]); props[id].QueueFree(); props.Remove(id); }
    }
}
