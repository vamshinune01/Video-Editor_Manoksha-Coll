using System.Diagnostics;

namespace CollectionMediaProcessor.Tests.TestSupport;

internal static class ExternalTools
{
    internal static bool IsAvailable(string executable)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(executable, "-version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            process?.WaitForExit(2000);
            return process is { ExitCode: 0 };
        }
        catch
        {
            return false;
        }
    }
}
