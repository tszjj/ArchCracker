// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Text;
using ArchCracker.Desktop.Models;

namespace ArchCracker.Desktop.Services;

public static class ReportFormatter
{
    public static string Format(JobReportSnapshot report)
    {
        var stats = report.Stats;
        var text = new StringBuilder();
        text.AppendLine("ArchCracker report");
        text.AppendLine($"Outcome: {report.Outcome}");
        text.AppendLine($"Error category: {report.ErrorCategory}");
        text.AppendLine($"Status: {(int)report.LastStatus} ({report.LastStatus})");
        text.AppendLine($"Password: <redacted>");
        text.AppendLine();
        text.AppendLine("Archive");
        text.AppendLine($"  Name: {report.ArchiveName}");
        text.AppendLine($"  Encoding: {report.EncodingSummary}");
        text.AppendLine();
        text.AppendLine("Attack");
        text.AppendLine($"  {report.AttackSummary}");
        text.AppendLine($"  Checkpoint: {report.CheckpointStatus}");
        text.AppendLine();
        text.AppendLine("Statistics");
        text.AppendLine($"  Elapsed: {stats.ElapsedMs} ms");
        text.AppendLine($"  Tried: {stats.Tried} / {stats.Total}");
        text.AppendLine($"  Completed through: {stats.CompletedThrough}");
        text.AppendLine($"  Encoding attempts: {stats.EncodingAttempts}");
        text.AppendLine($"  Encoding candidates: {stats.EncodingCandidates}");
        text.AppendLine($"  Skipped encoding variants: {stats.EncodingVariantsSkipped}");
        text.AppendLine($"  fast rejects={stats.FastRejected}");
        text.AppendLine($"    zip_verifier={stats.ZipVerifier}");
        text.AppendLine($"    sevenz_first_block={stats.SevenZFirstBlock}");
        text.AppendLine($"    rar5_check_value={stats.Rar5CheckValue}");
        text.AppendLine($"  full attempted={stats.FullAttempted}");
        text.AppendLine($"  external attempts={stats.ExternalAttempts}");
        text.AppendLine($"  External confirms: {stats.ExternalConfirmed}");
        text.AppendLine($"  Invariants valid: {stats.HasInvariants}");
        text.AppendLine();
        text.AppendLine("Verification");
        text.AppendLine("  Password is only accepted after full archive verification.");
        text.AppendLine("  Automatic extraction is not provided. RAR verification uses UnRAR t.");
        return LogRedactor.Redact(text.ToString());
    }
}
