using System.Diagnostics;

namespace Wymcmd.Launcher;

internal static class Program
{
    private static int Main(string[] args)
    {
        // winget starts this launcher through a link named wymcmd.exe in its own folder. The tool sits next to the file the link points at, not next to the
        // link, and the link itself must never be what gets started: it would start itself again.
        var self = RealPath(Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "wymcmd.com"));
        var directory = Path.GetDirectoryName(self) ?? AppContext.BaseDirectory;
        var target = Path.Combine(directory, "wymcmd.exe");

        if (!File.Exists(target))
        {
            Console.Error.WriteLine($"wymcmd.exe not found next to this launcher ({directory})");
            return 1;
        }

        if (string.Equals(RealPath(target), self, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine($"wymcmd.exe in {directory} is this launcher, not the tool; reinstall wymcmd");
            return 1;
        }

        var info = new ProcessStartInfo(target)
        {
            UseShellExecute = false,
            CreateNoWindow = false
        };

        foreach (var argument in args) info.ArgumentList.Add(argument);

        using var process = Process.Start(info);
        if (process is null) return 1;

        // With no arguments wymcmd is the window, not a command: let go of it immediately so
        // double-clicking the launcher does not leave a console sitting behind the window.
        if (args.Length == 0) return 0;

        process.WaitForExit();
        return process.ExitCode;
    }

    private static string RealPath(string path)
    {
        var full = Path.GetFullPath(path);
        try
        {
            return File.ResolveLinkTarget(full, returnFinalTarget: true)?.FullName ?? full;
        }
        catch (IOException)
        {
            return full; // a dangling or unreadable link: keep the path as given
        }
    }
}
