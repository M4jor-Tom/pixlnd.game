using System.Text.Json;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;

namespace Pixlnd.Domain.Storage;

/// <summary>One cooperating writer per isolated root. Keep open for the entire server lifetime.</summary>
public sealed class CheckpointStore : IDisposable
{
    private const string Marker = "pixlnd-csharp/checkpoint-store/v1\n";
    private const string LockName = ".pixlnd-csharp.lock";
    private readonly Catalog catalog;
    private readonly FileStream writerLock;
    private readonly object sync = new();
    private bool disposed;
    private static readonly JsonSerializerOptions Json = DomainJson.CreateOptions();
    public string RootPath { get; }
    public string CheckpointPath => Path.Combine(RootPath, "checkpoint.json");
    public string PreviousPath => Path.Combine(RootPath, "previous.json");
    internal Action<CheckpointWritePoint>? BeforeWritePoint { get; set; }

    private CheckpointStore(Catalog catalog, string root, FileStream writerLock) => (this.catalog, RootPath, this.writerLock) = (catalog, root, writerLock);

    /// <summary>Explicit absolute, new/marked directory only; parent must exist. Never discovers or migrates old saves.</summary>
    public static CheckpointStore Open(Catalog catalog, string directory)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var root = Absolute(directory);
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Checkpoint store requires Windows or Linux");
        var parent = Path.GetDirectoryName(root);
        if (parent is null || !Directory.Exists(parent)) throw new IOException("Save root requires an existing parent directory");
        AtomicFile.NoLinks(root);
        var marker = Path.Combine(root, ".pixlnd-csharp-store");
        // Do not touch an arbitrary nonempty directory, even to acquire a lock.
        if (Directory.Exists(root) && !AtomicFile.Exists(marker) && Directory.EnumerateFileSystemEntries(root).Any(p => Path.GetFileName(p) != LockName))
            throw new IOException($"Refusing nonempty, unmarked save root: {root}");
        Directory.CreateDirectory(root);
        AtomicFile.SyncDirectory(parent);
        var lockPath = Path.Combine(root, LockName);
        AtomicFile.NoLinks(lockPath);
        FileStream handle;
        try { handle = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException e) { throw new IOException($"Save root is locked or inaccessible: {root}", e); }
        var store = new CheckpointStore(catalog, root, handle);
        try
        {
            if (AtomicFile.Exists(marker))
            {
                if (AtomicFile.Read(marker) != Marker) throw new IOException($"Unknown save-store marker; original retained: {marker}");
            }
            else
            {
                if (Directory.EnumerateFileSystemEntries(root).Any(p => Path.GetFileName(p) != LockName)) throw new IOException($"Unmarked root changed while acquiring lock: {root}");
                AtomicFile.Write(marker, Marker, overwrite: false);
            }
            _ = store.ReadCheckpoint(); // Invalid originals fail at open, not only after the first attempted save.
            return store;
        }
        catch { store.Dispose(); throw; }
    }

    /// <summary>Null only for a never-published world; malformed/unknown saves throw, never start over.</summary>
    public Expedition? Load()
    {
        lock (sync)
        {
            ThrowIfDisposed();
            var checkpoint = ReadCheckpoint();
            return checkpoint is null ? null : Expedition.FromCheckpoint(catalog, checkpoint);
        }
    }

    /// <summary>Admits the complete graph, retains previous-good, then atomically publishes world and all residents.</summary>
    public void Save(ExpeditionCheckpoint checkpoint)
    {
        lock (sync)
        {
            ThrowIfDisposed();
            SaveCore(checkpoint);
        }
    }

    private void SaveCore(ExpeditionCheckpoint checkpoint)
    {
        // Serialize/admit a detached graph before any temporary write or backup replacement.
        var json = JsonSerializer.Serialize(checkpoint, Json);
        var candidate = catalog.ReadBound<ExpeditionCheckpoint>("expedition-checkpoint", json);
        _ = Expedition.FromCheckpoint(catalog, candidate);
        var prior = ReadCheckpoint();
        if (prior is not null && prior.World.WorldId != candidate.World.WorldId) throw new IOException("Cannot replace a different saved-world identity, even with the same seed");
        if (AtomicFile.Exists(PreviousPath)) _ = ReadAndAdmit(PreviousPath);
        try
        {
            if (prior is not null) AtomicFile.Write(PreviousPath, AtomicFile.Read(CheckpointPath), overwrite: true);
            AtomicFile.Write(CheckpointPath, json, overwrite: true, BeforeWritePoint);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Checkpoint publication failed at {CheckpointPath}. If rename succeeded, the new checkpoint may already be visible; stop mutations and reload before retrying. Originals are never reset automatically.", e);
        }
    }

    /// <summary>Exports a committed resident only. Destination must be new; never replaces any existing file.</summary>
    public void ExportHero(string heroId, string destination)
    {
        lock (sync)
        {
            ThrowIfDisposed();
            var path = Absolute(destination);
            AtomicFile.NoLinks(path);
            if (AtomicFile.Exists(path)) throw new IOException($"Export destination already exists; original retained: {path}");
            var graph = ReadCheckpoint() ?? throw new IOException("No committed checkpoint to export");
            var hero = graph.Residents.SingleOrDefault(h => h.State.Id == heroId) ?? throw new ArgumentException("No committed resident with that hero ID", nameof(heroId));
            AtomicFile.Write(path, JsonSerializer.Serialize(hero, Json), overwrite: false);
        }
    }

    /// <summary>Imports into committed state, saves atomically, returns a replacement disconnected authority. Duplicate IDs reject.</summary>
    public Expedition ImportHero(string source)
    {
        lock (sync)
        {
            ThrowIfDisposed();
            var path = Absolute(source);
            var portable = catalog.ReadBound<PortableCharacterSave>("portable-character-save", AtomicFile.Read(path));
            var graph = ReadCheckpoint() ?? throw new IOException("Commit the target world before importing a hero");
            var id = portable.State.Id;
            if (graph.Residents.Any(h => h.State.Id == id)) throw new IOException("Resident hero ID already exists; reconnect to the resident instead of replacing its progress");
            if (!graph.World.Lands.TryGetValue("0,0", out var origin)) throw new IOException("Target world has no origin village");
            var village = origin.Value.Village;
            var location = new CharacterWorldPosition { Character = id, Position = [village.Centre[0], village.Height, village.Centre[1]], Respawn = [village.Centre[0], village.Height, village.Centre[1]] };
            graph.Residents.Add(portable);
            graph.World.Characters.Add(id, location);
            graph.PersonalWorlds.Add(new ExpeditionPersonalWorld { Character = id, World = graph.World.WorldId, Location = location, DiscoveredLands = [], DiscoveredPortals = [], DiscoveredShrines = [], DiscoveredFlightPoints = [], Lore = [], Claims = [] });
            graph.CheckpointId = Guid.NewGuid().ToString("N");
            var replacement = Expedition.FromCheckpoint(catalog, graph);
            SaveCore(graph);
            return replacement;
        }
    }

    private ExpeditionCheckpoint? ReadCheckpoint()
    {
        if (AtomicFile.Exists(CheckpointPath)) return ReadAndAdmit(CheckpointPath);
        if (AtomicFile.Exists(PreviousPath)) throw new IOException($"Current checkpoint missing while previous-good exists; explicit recovery required: {RootPath}");
        return null;
    }

    private ExpeditionCheckpoint ReadAndAdmit(string path)
    {
        try
        {
            var graph = catalog.ReadBound<ExpeditionCheckpoint>("expedition-checkpoint", AtomicFile.Read(path));
            _ = Expedition.FromCheckpoint(catalog, graph);
            return graph;
        }
        catch (Exception e) when (e is DomainAdmissionException or JsonException or IOException or ArgumentException or OverflowException)
        { throw new IOException($"Cannot admit checkpoint; original retained at {path}: {e.Message}", e); }
    }

    private static string Absolute(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("Save/import/export paths must be explicit absolute paths", nameof(path));
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(disposed, this);
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true;
            writerLock.Dispose(); // Never unlink the lock inode: another writer may already be opening it.
        }
    }
}
