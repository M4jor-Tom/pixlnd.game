using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Pixlnd.Domain.Storage;

internal enum CheckpointWritePoint { BeforeWrite, BeforeFlush, BeforeReplace }

/// <summary>Same-directory publication: fsynced file plus directory on Linux; write-through rename on Windows.</summary>
internal static class AtomicFile
{
    // ponytail: 64 MiB per JSON payload; profile streamed admission before raising this operational ceiling.
    internal const int MaximumBytes = 64 * 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static string Read(string path)
    {
        NoLinks(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > MaximumBytes) throw new IOException($"Save payload exceeds {MaximumBytes} bytes: {path}");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new IOException($"Save payload changed during read: {path}");
        return Utf8.GetString(bytes);
    }

    internal static void Write(string path, string json, bool overwrite, Action<CheckpointWritePoint>? fault = null)
    {
        NoLinks(path);
        var bytes = Utf8.GetBytes(json);
        if (bytes.Length > MaximumBytes) throw new IOException($"Save payload exceeds {MaximumBytes} bytes: {path}");
        var parent = Path.GetDirectoryName(path)!;
        var temporary = Path.Combine(parent, ".pixlnd-" + Guid.NewGuid().ToString("N") + ".tmp");
        fault?.Invoke(CheckpointWritePoint.BeforeWrite);
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                fault?.Invoke(CheckpointWritePoint.BeforeFlush);
                stream.Flush(flushToDisk: true);
            }
            fault?.Invoke(CheckpointWritePoint.BeforeReplace);
            if (OperatingSystem.IsWindows())
            {
                if (!MoveFileEx(temporary, path, (overwrite ? 1u : 0u) | 8u)) throw NativeError("write-through rename", path);
            }
            else if (OperatingSystem.IsLinux())
            {
                File.Move(temporary, path, overwrite);
                SyncDirectory(parent);
            }
            else throw new PlatformNotSupportedException("Durable checkpoint store supports Windows and Linux only");
        }
        finally
        {
            // Only this operation's unique temporary is ours to remove; crash leftovers remain untouched.
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    internal static bool Exists(string path)
    {
        try { _ = File.GetAttributes(path); return true; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    internal static void NoLinks(string path)
    {
        for (var current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
            if (Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"Save paths cannot traverse symbolic links/reparse points: {current}");
    }

    internal static void SyncDirectory(string directory)
    {
        if (!OperatingSystem.IsLinux()) return;
        var fd = Open(directory, 0x10000 | 0x80000); // Linux O_DIRECTORY | O_CLOEXEC, read-only.
        if (fd < 0) throw NativeError("open directory", directory);
        try { if (Fsync(fd) != 0) throw NativeError("fsync directory", directory); }
        finally { _ = Close(fd); }
    }

    private static IOException NativeError(string operation, string path) => new($"Cannot {operation}: {path}", new Win32Exception(Marshal.GetLastPInvokeError()));

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
    [DllImport("libc", EntryPoint = "fsync", SetLastError = true)]
    private static extern int Fsync(int fd);
    [DllImport("libc", EntryPoint = "close", SetLastError = true)]
    private static extern int Close(int fd);
    [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MoveFileEx(string existing, string destination, uint flags);
}
