// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Diagnostics;

namespace ArchCracker.Desktop.Tests;

internal static class ProcessRunner
{
    public static ProcessResult Run(ProcessStartInfo start, TimeSpan timeout)
    {
        using var process = Process.Start(start) ?? throw new InvalidOperationException("process did not start");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(timeout))
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (NotSupportedException) { }
            process.WaitForExit(TimeSpan.FromSeconds(5));
            throw new TimeoutException($"process timed out after {timeout}: {start.FileName}");
        }

        return new ProcessResult(process.ExitCode, stdout.GetAwaiter().GetResult(), stderr.GetAwaiter().GetResult());
    }
}

internal sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
