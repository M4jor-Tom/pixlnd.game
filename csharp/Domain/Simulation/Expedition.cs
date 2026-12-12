using System.Collections.ObjectModel;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

/// <summary>Single writer authority. Hosts enqueue intentions, call Advance, and publish read-only snapshots.</summary>
public sealed partial class Expedition
{
    private readonly Catalog catalog;
    private readonly GeneratorDesign design;
    private readonly GeneratorDesignSettlement settlement;
    private readonly ItemRules items;
    private readonly Dictionary<string, RaceSourceRow> races;
    private readonly Dictionary<string, CreatureSourceRow> creatureRows;
    private readonly Dictionary<string, List<string>> landscapeRosters;
    private readonly Random random;
    private readonly Dictionary<(int X, int Z), Land> lands = [];
    private readonly Dictionary<string, Hero> heroes = [];
    private readonly Dictionary<string, Enemy> enemies = [];
    private readonly Dictionary<string, Site> sites = [];
    private readonly Dictionary<string, GroundReward> drops = [];
    private readonly List<Projectile> projectiles = [];
    public string Id { get; private set; } = Guid.NewGuid().ToString("N");
    public string DataHash => catalog.DataHash;
    public WorldGenerator Generator { get; }
    public IReadOnlyDictionary<(int X, int Z), Land> Lands => new ReadOnlyDictionary<(int X, int Z), Land>(lands);
    public IReadOnlyDictionary<string, Hero> Heroes => new ReadOnlyDictionary<string, Hero>(heroes);
    public IReadOnlyDictionary<string, Enemy> Enemies => new ReadOnlyDictionary<string, Enemy>(enemies);
    public IReadOnlyDictionary<string, Site> Sites => new ReadOnlyDictionary<string, Site>(sites);
    public IReadOnlyDictionary<string, GroundReward> Drops => new ReadOnlyDictionary<string, GroundReward>(drops);
    public IReadOnlyList<ProjectileView> Projectiles => projectiles.Select(p => new ProjectileView(p.Id, p.Position, p.Source, p.Magical)).ToArray();
    public double Elapsed { get; private set; }
    public double Clock { get; private set; }
    public long Day { get; private set; }
    public Func<Position, Position, Position?>? Raycast { get; set; }
    public Func<Position, Position, bool>? SightBlocked { get; set; }
    public Func<string, Position, Position, Position>? SweepBody { get; set; }

    public Expedition(Catalog catalog, long seed)
    {
        this.catalog = catalog; design = catalog.Generators.Design; items = new(catalog);
        settlement = catalog.ReadBound<GeneratorDesignSettlement>("generator-design-settlement", design.Settlement.GetRawText());
        races = catalog.Get<RacesSource>("races").Entries.ToDictionary(e => e.Key, e => e.Value);
        creatureRows = catalog.Get<CreaturesSource>("creatures").Entries.ToDictionary(e => e.Key, e => e.Value);
        landscapeRosters = catalog.Get<CreatureFamiliesSource>("creature-families").LandscapeRosters.AdditionalProperties;
        Generator = new(catalog, seed); random = new((int)(Seeded.Hash(seed, 0, 0) & int.MaxValue));
        Clock = design.Time.InitialHour / 24 * design.Time.DayS;
    }

    public Land EnsureLand(int x, int z)
    {
        if (lands.TryGetValue((x, z), out var prior)) { Populate(prior); return prior; }
        var land = Generator.Generate(x, z);
        // Publish only after the complete required geography succeeds.
        lands.Add((x, z), land);
        foreach (var layout in land.Data.Sites)
        {
            var id = $"{x},{z}/{layout.Ordinal}";
            var site = new Site(id, land, layout); sites.Add(id, site); BuildContents(site);
        }
        Populate(land); return land;
    }
    private void Populate(Land land)
    {
        if (!heroes.Values.Any(h => h.Connected)) return;
        foreach (var site in sites.Values.Where(s => s.Land == land && !s.Populated))
        {
            foreach (var assignment in site.Layout.Assignments)
            {
                var id = site.Id + "/" + assignment.Key;
                enemies.Add(id, Spawn(id, site, assignment));
            }
            site.Populated = true; IssueTables(site);
        }
    }
    private Enemy Spawn(string id, Site site, SavedAssignment assignment)
    {
        var party = heroes.Values.Where(h => h.Connected).Select(h => (int)h.Data.State.Level).ToArray();
        var low = Math.Max(1, party.Min() - (int)design.EnemyLevel.Below); var high = Math.Max(1, party.Max() + (int)design.EnemyLevel.Above);
        var level = (int)Math.Round(low + (high - low) * site.Land.Danger, MidpointRounding.AwayFromZero);
        if (!assignment.Boss && site.Layout.Family == SavedSiteFamily.Ruins) site.RoomLevel = level;
        if (assignment.Boss) site.InitialBossLevels.TryAdd(assignment.Key, level);
        var power = (double)(design.InitialEncounters.PowerBaseOffset + assignment.Tier);
        var hp = Rules.Curve(level) * 200 * Math.Pow(2, power * 0.25) * (assignment.Boss ? (double)design.InitialEncounters.BossHpMult : 1);
        var damage = Rules.Curve(level) * design.Combat.EnemyAttack.Mult * Math.Pow(2, power * 0.25) * (assignment.Boss ? design.InitialEncounters.BossDamageMult : 1);
        return new Enemy(id, site.Id, assignment, level, hp, damage) { Land = site.Land, PowerBase = power };
    }

    public Hero CreateHero(string id, string race, string classId, string name, Gender gender = Gender.Male, Appearance? appearance = null)
    {
        if (string.IsNullOrWhiteSpace(id) || heroes.ContainsKey(id)) throw new ArgumentException("Duplicate or empty hero ID");
        var origin = EnsureLand(0, 0).Data.Village;
        var hero = items.Create(id, race, classId, name, new(origin.Centre[0], origin.Height, origin.Centre[1]), gender, appearance);
        heroes.Add(id, hero); CancelSleep();
        foreach (var land in lands.Values) Populate(land);
        EnsureZone((int)Math.Floor(hero.Position.X / (double)design.Terrain.ZoneBlocks), (int)Math.Floor(hero.Position.Z / (double)design.Terrain.ZoneBlocks));
        return hero;
    }
    public bool SetConnected(string id, bool connected)
    {
        if (!heroes.TryGetValue(id, out var hero)) return false;
        if (hero.Connected != connected) { hero.Connected = connected; hero.Consumable = null; hero.Blocking = false; hero.Climbing = false; movement.Remove(id); charges.Remove(id); CancelSleep(); }
        return true;
    }
    public bool Equip(string id, int bagIndex, string slot) => Available(id, out var h) && items.Equip(h, bagIndex, slot);
    public bool Unequip(string id, string slot) => Available(id, out var h) && items.Unequip(h, slot);
    public bool SpendSkill(string id, string ability) => Available(id, out var h) && items.Spend(h, ability);
    private bool Available(string id, out Hero hero) => heroes.TryGetValue(id, out hero!) && hero.Connected && hero.Alive;
    private bool CanAct(string id, out Hero hero) => Available(id, out hero) && hero.StunUntil <= Elapsed;
    private bool Visible(Position a, Position b) => !(SightBlocked?.Invoke(a, b) ?? false);

    public double HeightAt(double x, double z) => Math.Floor(BlendedHeightAt(Math.Floor(x), Math.Floor(z)));

    private double BlendedHeightAt(double x, double z)
    {
        var natural = Generator.NaturalHeight(x, z);
        var coord = Generator.LandAt(new(x, 0, z));
        if (!lands.TryGetValue(coord, out var land)) return natural;
        var village = land.Data.Village; var radius = village.Hub ? (double)design.InitialEncounters.HubSize / 2 : settlement.Radius.GetDouble();
        var distance = Math.Max(Math.Abs(x - village.Centre[0]), Math.Abs(z - village.Centre[1]));
        if (distance <= radius) return village.Height;
        var blend = settlement.Blend;
        if (distance < radius + blend) return village.Height + (natural - village.Height) * (distance - radius) / blend;
        foreach (var site in land.Data.Sites)
            foreach (var component in site.Components)
            {
                var dx = Math.Max(component[0] - x, Math.Max(0, x - component[0] - component[2]));
                var dz = Math.Max(component[1] - z, Math.Max(0, z - component[1] - component[3]));
                var outside = Math.Max(dx, dz);
                if (outside <= 0) return site.Floor;
                if (outside < (double)design.InitialEncounters.Apron) natural = Math.Max(natural, site.Floor + (natural - site.Floor) * outside / (double)design.InitialEncounters.Apron);
            }
        return natural;
    }

    public void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0 || seconds > 1) throw new ArgumentOutOfRangeException(nameof(seconds), "Advance accepts 0..1 seconds; callers subdivide elapsed time");
        if (seconds == 0) return;
        var before = Elapsed; Elapsed += seconds;
        Clock += seconds * design.Time.Speed;
        while (Clock >= design.Time.DayS) { Clock -= design.Time.DayS; Day++; Midnight(); }
        foreach (var hero in heroes.Values.Where(h => h.Connected)) TickHero(hero, before, seconds);
        foreach (var enemy in enemies.Values.ToArray()) TickEnemy(enemy, seconds);
        TickProjectiles(seconds);
        RenewAmbient();
        TickContents(seconds);
        TickSites();
        foreach (var h in heroes.Values.Where(h => h.Connected && h.Alive))
            foreach (var drop in drops.Values.Where(d => d.Coins > 0 && (d.Position - h.Position).Length <= design.Loot.Ground.PickupRadius).ToArray()) Pickup(h.Id, drop.Id);
        foreach (var drop in drops.Values.Where(d => d.ExpiresAt <= Elapsed).ToArray()) drops.Remove(drop.Id);
    }
}

public sealed class Enemy
{
    public string Id { get; }
    public string SiteId { get; }
    public string Species { get; internal set; } = "skeleton";
    public bool IsBoss => Data.Boss;
    public SavedRole Role => Data.Role;
    public SavedHostility Hostility { get; internal set; } = SavedHostility.H;
    internal Land Land = null!;
    internal double PowerBase;
    internal long Cycle;
    internal HashSet<string> Provoked = [];
    internal Position WanderTarget;
    internal bool Wandering;
    internal double WanderAt;
    internal SavedAssignment Data { get; }
    public SavedAssignment Assignment => Rules.Copy(Data);
    public Position Position { get; internal set; }
    public int Level { get; }
    public double MaxHp { get; }
    public double Hp { get; internal set; }
    public double Damage { get; }
    public bool Alive => Hp > 0;
    public string? Target { get; internal set; }
    public bool Returning { get; internal set; }
    public string? Warning { get; internal set; }
    public double WarningUntil { get; internal set; }
    internal double AttackAt, StunUntil, SpecialAt, RecoveryUntil, TauntUntil, SlowUntil;
    internal double SlowMult = 1;
    internal string? Taunter;
    internal Position ChargeEnd, ChargeDirection;
    internal bool Charging;
    internal Dictionary<string, Threat> Threats { get; } = [];
    internal long NextOrder;
    internal List<Dot> Dots { get; } = [];
    public IReadOnlyDictionary<string, double> Threat => Threats.ToDictionary(e => e.Key, e => e.Value.Value);
    internal Enemy(string id, string site, SavedAssignment assignment, int level, double hp, double damage)
    {
        (Id, SiteId, Data, Level, MaxHp, Hp, Damage) = (id, site, assignment, level, hp, hp, damage);
        Position = Position.From(assignment.Home);
    }
}
internal sealed class Threat(double value, long order) { internal double Value = value; internal long Order = order; }
public sealed record ProjectileView(string Id, Position Position, string Source, bool Magical);
internal sealed class Projectile(string id, string source, bool enemy, Position position, Position velocity, double damage, bool magical, double radius, double gravity, double end, double splash, string[] statuses)
{
    internal string Id = id, Source = source;
    internal bool Enemy = enemy, Magical = magical;
    internal Position Position = position, Velocity = velocity;
    internal double Damage = damage, Radius = radius, Gravity = gravity, End = end, Splash = splash;
    internal string[] Statuses = statuses;
    internal bool Pierce, Returns, Basic;
    internal double Tick, CreatedAt;
    internal Dictionary<string, double> Contacts = [];
    internal AttackBatch Batch = null!;
}

internal sealed class AttackBatch(int outstanding) { internal int Outstanding = outstanding; internal bool Hit; }
