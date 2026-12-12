using System.Collections.Concurrent;
using System.Diagnostics;
using Godot;

namespace Pixlnd.Game.Meta;

public sealed class DedicatedChild : IDisposable
{
    private Process? process;
    private readonly ConcurrentQueue<string> output = new();
    private string stopFile = "";
    private Task? stdout, stderr;
    public bool Ready { get; private set; }
    public bool Running => process is { HasExited: false };
    public int? ExitCode => process is { HasExited: true } ? process.ExitCode : null;
    public string LogDirectory { get; private set; } = "";
    public void Start(string worldRoot, string listen, int port, long seed, string logRoot)
    {
        if (process is not null) throw new InvalidOperationException("Already own a dedicated child");
        Directory.CreateDirectory(logRoot);
        LogDirectory = Path.Combine(logRoot, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(LogDirectory);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(LogDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        stopFile = Path.Combine(LogDirectory, "stop");
        var start = new ProcessStartInfo(OS.GetExecutablePath()) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("--headless");
        if (OS.HasFeature("editor")) { start.ArgumentList.Add("--path"); start.ArgumentList.Add(ProjectSettings.GlobalizePath("res://")); }
        foreach (var arg in new[] { "--", "--server", "--listen=" + listen, "--port=" + port, "--seed=" + seed, "--save-dir=" + worldRoot, "--shutdown-file=" + stopFile }) start.ArgumentList.Add(arg);
        start.Environment.Remove("LD_LIBRARY_PATH");
        process = Process.Start(start) ?? throw new IOException("Dedicated server could not start");
        File.WriteAllText(Path.Combine(LogDirectory, "child.json"), System.Text.Json.JsonSerializer.Serialize(new { pid = process.Id, executable = start.FileName, arguments = start.ArgumentList.ToArray() }));
        stdout = Drain(process.StandardOutput, Path.Combine(LogDirectory, "server.stdout"));
        stderr = Drain(process.StandardError, Path.Combine(LogDirectory, "server.stderr"));
    }
    private async Task Drain(StreamReader reader, string path)
    {
        using var writer = new StreamWriter(path) { AutoFlush = true };
        // Dispose waits on the main thread; pipe draining must not need that thread to finish.
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line) { await writer.WriteLineAsync(line).ConfigureAwait(false); output.Enqueue(line); }
    }
    public void Poll()
    {
        while (output.TryDequeue(out var line)) if (line.Contains("SERVER READY ", StringComparison.Ordinal)) Ready = true;
    }
    public void Stop() { if (Running) File.WriteAllText(stopFile, "stop"); }
    public void Dispose()
    {
        if (Running) throw new InvalidOperationException("Owned dedicated child must exit before disposal");
        process?.WaitForExit(); Task.WhenAll(new[] { stdout, stderr }.OfType<Task>()).GetAwaiter().GetResult();
        if (process is not null) File.WriteAllText(Path.Combine(LogDirectory, "exit.json"), System.Text.Json.JsonSerializer.Serialize(new { pid = process.Id, exit = process.ExitCode, reaped = true }));
        process?.Dispose(); process = null;
    }
}
