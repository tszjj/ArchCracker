// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Text;
using ArchCracker.Desktop.Models;

namespace ArchCracker.Desktop.Services;

public static class ReportFormatter
{
    public static string Format(JobReportSnapshot report, ILocalizationService? localization = null)
    {
        string Text(string key, string fallback) => localization is null ? fallback : localization[key];
        string YesNo(bool value) => Text(value ? "status.ok" : "status.unknown", value ? "yes" : "no");
        var stats = report.Stats;
        var text = new StringBuilder();
        text.AppendLine(Text("report.title", "ArchCracker report"));
        text.AppendLine(string.Format(Text("report.outcome", "Outcome: {0}"), report.Outcome));
        text.AppendLine(string.Format(Text("report.error_category", "Error category: {0}"), report.ErrorCategory));
        text.AppendLine(string.Format(Text("report.status", "Status: {0} ({1})"), (int)report.LastStatus, report.LastStatus));
        text.AppendLine(Text("report.password", "Password: <redacted>"));
        text.AppendLine();
        text.AppendLine(Text("report.archive", "Archive file"));
        text.AppendLine(string.Format(Text("report.name", "  Name: {0}"), report.ArchiveName));
        text.AppendLine(string.Format(Text("report.encoding", "  Encoding: {0}"), report.EncodingSummary));
        text.AppendLine();
        text.AppendLine(Text("report.matching", "Matching"));
        text.AppendLine($"  {report.AttackSummary}");
        text.AppendLine(string.Format(Text("report.checkpoint", "  Checkpoint: {0}"), report.CheckpointStatus));
        text.AppendLine();
        text.AppendLine(Text("report.statistics", "Statistics"));
        text.AppendLine(string.Format(Text("report.elapsed", "  Elapsed: {0} ms"), stats.ElapsedMs));
        text.AppendLine(string.Format(Text("report.tried", "  Tried: {0} / {1}"), stats.Tried, stats.Total));
        text.AppendLine(string.Format(Text("report.completed", "  Completed through: {0}"), stats.CompletedThrough));
        text.AppendLine(string.Format(Text("report.encoding_attempts", "  Encoding attempts: {0}"), stats.EncodingAttempts));
        text.AppendLine(string.Format(Text("report.encoding_candidates", "  Encoding candidates: {0}"), stats.EncodingCandidates));
        text.AppendLine(string.Format(Text("report.encoding_skipped", "  Skipped encoding variants: {0}"), stats.EncodingVariantsSkipped));
        text.AppendLine(string.Format(Text("report.fast_rejects", "  Fast rejects: {0}"), stats.FastRejected));
        text.AppendLine(string.Format(Text("report.zip_verifier", "    ZIP verifier: {0}"), stats.ZipVerifier));
        text.AppendLine(string.Format(Text("report.sevenz_first_block", "    7z first block: {0}"), stats.SevenZFirstBlock));
        text.AppendLine(string.Format(Text("report.rar5_check", "    RAR5 check value: {0}"), stats.Rar5CheckValue));
        text.AppendLine(string.Format(Text("report.full_attempted", "  Full verifications: {0}"), stats.FullAttempted));
        text.AppendLine(string.Format(Text("report.external_attempts", "  External attempts: {0}"), stats.ExternalAttempts));
        text.AppendLine(string.Format(Text("report.external_confirmed", "  External confirmations: {0}"), stats.ExternalConfirmed));
        text.AppendLine(string.Format(Text("report.invariants", "  Invariants valid: {0}"), YesNo(stats.HasInvariants)));
        text.AppendLine();
        text.AppendLine(Text("report.verification", "Verification"));
        text.AppendLine(Text("report.verification_note", "  A password is accepted only after full archive verification."));
        text.AppendLine(Text("report.no_extraction", "  Automatic extraction is not provided. RAR verification uses UnRAR t."));
        return LogRedactor.Redact(text.ToString());
    }
}
