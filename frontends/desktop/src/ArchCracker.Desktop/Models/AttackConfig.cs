// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

namespace ArchCracker.Desktop.Models;

public sealed record AttackConfig
{
    public AttackModeKind Mode { get; init; } = AttackModeKind.Dictionary;
    public string ArchivePath { get; init; } = string.Empty;
    public string DictionaryPath { get; init; } = string.Empty;
    public IReadOnlyList<string> Masks { get; init; } = Array.Empty<string>();
    public string Charset { get; init; } = string.Empty;
    public uint MinLen { get; init; }
    public uint MaxLen { get; init; }
    public IReadOnlyList<string> CustomCharsets { get; init; } = new[] { string.Empty, string.Empty, string.Empty, string.Empty };
    public IReadOnlyList<string> Rules { get; init; } = Array.Empty<string>();
    public string PrefixMask { get; init; } = string.Empty;
    public string SuffixMask { get; init; } = string.Empty;
    public uint Threads { get; init; } = 1;
    public string CheckpointPath { get; init; } = string.Empty;
    public bool Resume { get; init; }
    public string Encoding { get; init; } = "auto";
    public bool Strict { get; init; }
    public bool RarNoFastReject { get; init; }
}
