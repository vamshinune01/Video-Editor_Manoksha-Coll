using System.Diagnostics;
using System.Text;

namespace CollectionMediaProcessor.Infrastructure.Video;

/// <summary>
/// Runs an external process with an explicit argument array — never through a shell,
/// so no argument is ever subject to shell interpretation/injection (spec section 35).
/// </summary>
internal static class ProcessRunner
{
    internal static async Task RunAsync(
        string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        var stderr = new StringBuilder();
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };

        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new InvalidOperationException($"Could not start process '{fileName}'. Is it installed and on PATH?", ex);
        }

        process.BeginErrorReadLine();
        process.BeginOutputReadLine();

        using var timeoutCts = timeout is { } t ? new CancellationTokenSource(t) : null;
        using var linkedCts = timeoutCts is null
            ? null
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
        var effectiveToken = linkedCts?.Token ?? cancellationToken;

        try
        {
            await process.WaitForExitAsync(effectiveToken);
        }
        catch (OperationCanceledException) when (timeoutCts?.IsCancellationRequested == true)
        {
            TryKill(process);
            throw new InvalidOperationException(
                $"'{fileName}' did not finish within {timeout}. This usually means a source file is corrupt or unreadable. Process killed.");
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"'{fileName}' exited with code {process.ExitCode}.\n{stderr}");
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best-effort — the process may have exited between the check and the kill.
        }
    }
}
