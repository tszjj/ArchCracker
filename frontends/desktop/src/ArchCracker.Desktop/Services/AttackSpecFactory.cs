// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Runtime.InteropServices;
using System.Text;
using ArchCracker.Desktop.Models;
using ArchCracker.Desktop.Native;

namespace ArchCracker.Desktop.Services;

public static class AttackSpecFactory
{
    public const int MaxArrays = 64;
    public const int MaxExpressionBytes = 512;
    public const int MaxCustomSetBytes = 256;

    public static NativeAttackSpec Create(AttackConfig config)
    {
        Validate(config);
        var input = AcxInput.FromPath(config.ArchivePath);
        var spec = AcxAttackSpec.Create(input);
        spec.Mode = (uint)config.Mode;
        spec.Threads = config.Threads;

        var owner = new SpecOwner(spec);
        try
        {
            switch (config.Mode)
            {
                case AttackModeKind.Dictionary:
                    owner.AddString(ref owner.Spec.DictionaryPath, config.DictionaryPath);
                    break;
                case AttackModeKind.Mask:
                    owner.AddStringArray(ref owner.Spec.Masks, ref owner.Spec.MaskCount, config.Masks);
                    owner.AddCustom(ref owner.Spec, config.CustomCharsets);
                    break;
                case AttackModeKind.Brute:
                    owner.AddString(ref owner.Spec.Charset, config.Charset);
                    owner.Spec.MinLen = config.MinLen;
                    owner.Spec.MaxLen = config.MaxLen;
                    owner.AddCustom(ref owner.Spec, config.CustomCharsets);
                    break;
                case AttackModeKind.Hybrid:
                    owner.AddString(ref owner.Spec.DictionaryPath, config.DictionaryPath);
                    owner.AddStringArray(ref owner.Spec.Rules, ref owner.Spec.RuleCount, config.Rules);
                    owner.AddString(ref owner.Spec.PrefixMask, config.PrefixMask);
                    owner.AddString(ref owner.Spec.SuffixMask, config.SuffixMask);
                    owner.AddCustom(ref owner.Spec, config.CustomCharsets);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(config), "unknown attack mode");
            }

            owner.AddString(ref owner.Spec.CheckpointPath, config.CheckpointPath);
            owner.AddString(ref owner.Spec.Encoding, config.Encoding);
            owner.Spec.Resume = config.Resume ? (byte)1 : (byte)0;
            owner.Spec.Strict = config.Strict ? (byte)1 : (byte)0;
            owner.Spec.RarNoFastReject = config.RarNoFastReject ? (byte)1 : (byte)0;
            owner.Spec.ReportStats = 1;
            return new NativeAttackSpec(owner);
        }
        catch
        {
            owner.Dispose();
            throw;
        }
    }

    public static void Validate(AttackConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.ArchivePath)) throw new ArgumentException("archive is required", nameof(config));
        if (config.Threads is < 1 or > 256) throw new ArgumentException("threads must be 1..256", nameof(config));
        if (config.CustomCharsets.Count != 4) throw new ArgumentException("exactly four custom charsets are required", nameof(config));
        ValidateEncoding(config.Encoding);

        foreach (var custom in config.CustomCharsets)
        {
            if (custom is null) throw new ArgumentException("custom charset cannot be null", nameof(config));
            if (ExpandedCustomSetBytes(custom, config.CustomCharsets, new HashSet<int>()) > MaxCustomSetBytes)
                throw new ArgumentException("expanded custom charset exceeds 256 bytes", nameof(config));
        }

        switch (config.Mode)
        {
            case AttackModeKind.Dictionary:
                RequireFile(config.DictionaryPath, "dictionary");
                break;
            case AttackModeKind.Mask:
                ValidateExpressions(config.Masks, "mask");
                break;
            case AttackModeKind.Brute:
                if (string.IsNullOrWhiteSpace(config.Charset)) throw new ArgumentException("charset is required", nameof(config));
                if (config.MinLen is < 1 or > 128 || config.MaxLen is < 1 or > 128 || config.MinLen > config.MaxLen)
                    throw new ArgumentException("brute lengths must be 1..128 and min <= max", nameof(config));
                break;
            case AttackModeKind.Hybrid:
                RequireFile(config.DictionaryPath, "dictionary");
                if (config.Rules.Count == 0 && string.IsNullOrWhiteSpace(config.PrefixMask) && string.IsNullOrWhiteSpace(config.SuffixMask))
                    throw new ArgumentException("hybrid requires rules or a prefix/suffix mask", nameof(config));
                ValidateExpressions(config.Rules, "rule");
                var masks = new[] { config.PrefixMask, config.SuffixMask }
                    .Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
                if (masks.Length > 0) ValidateExpressions(masks, "hybrid-mask");
                break;
            default:
                throw new ArgumentException("unknown attack mode", nameof(config));
        }
    }

    private static void RequireFile(string path, string label)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new ArgumentException($"{label} is required", nameof(path));
    }

    private static void ValidateExpressions(IReadOnlyList<string> values, string label)
    {
        if (values.Count is < 1 or > MaxArrays)
            throw new ArgumentException($"{label} count must be 1..{MaxArrays}", nameof(values));
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value) || Encoding.UTF8.GetByteCount(value) > MaxExpressionBytes)
                throw new ArgumentException($"{label} must be 1..{MaxExpressionBytes} bytes", nameof(values));
            if (label == "mask")
            {
                if (value.Contains("?b", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("?b is not supported", nameof(values));
                if (value.Length > 128)
                    throw new ArgumentException("mask exceeds 128 positions", nameof(values));
            }
            if (label == "hybrid-mask")
            {
                if (value.Contains("?b", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("?b is not supported", nameof(values));
                if (value.Length > 128)
                    throw new ArgumentException("mask exceeds 128 positions", nameof(values));
            }
            if (label == "rule") ValidateRuleChain(value);
        }
    }

    private static int ExpandedCustomSetBytes(string value, IReadOnlyList<string> custom, HashSet<int> visiting)
    {
        var total = 0;
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] != '?' || index + 1 >= value.Length)
            {
                total += Encoding.UTF8.GetByteCount(value[index].ToString());
                continue;
            }
            var token = value[++index];
            total += token switch
            {
                'd' => 10,
                'l' => 26,
                'u' => 26,
                's' => 33,
                'a' => 95,
                '?' => 1,
                >= '1' and <= '4' => ExpandCustomReference(token - '1', custom, visiting),
                _ => throw new ArgumentException($"unknown charset token ?{token}", nameof(value)),
            };
        }
        return total;
    }

    private static int ExpandCustomReference(int index, IReadOnlyList<string> custom, HashSet<int> visiting)
    {
        if (index < 0 || index >= custom.Count) throw new ArgumentException("custom charset index out of range");
        if (!visiting.Add(index)) throw new ArgumentException("recursive custom charset");
        var bytes = string.IsNullOrWhiteSpace(custom[index])
            ? 0
            : ExpandedCustomSetBytes(custom[index], custom, visiting);
        visiting.Remove(index);
        return bytes;
    }

    private static void ValidateRuleChain(string chain)
    {
        var segments = chain.Split('|');
        if (segments.Length is < 1 or > 8)
            throw new ArgumentException("rule chain must have 1..8 segments", nameof(chain));
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "identity", "lower", "upper", "capitalize", "toggle", "reverse", "append", "prepend",
        };
        foreach (var segment in segments)
        {
            var parts = segment.Split(':', 2);
            var name = parts[0];
            if (!allowed.Contains(name))
                throw new ArgumentException($"unsupported rule: {name}", nameof(chain));
            var takesLiteral = name.Equals("append", StringComparison.OrdinalIgnoreCase)
                || name.Equals("prepend", StringComparison.OrdinalIgnoreCase);
            if (takesLiteral != (parts.Length == 2))
                throw new ArgumentException($"invalid rule segment: {segment}", nameof(chain));
            if (takesLiteral)
            {
                var literal = parts[1];
                if (literal.Length == 0 || Encoding.UTF8.GetByteCount(literal) > 64)
                    throw new ArgumentException("rule literal must be 1..64 bytes", nameof(chain));
                for (var index = 0; index < literal.Length; index++)
                {
                    if (literal[index] != '?') continue;
                    if (index + 1 >= literal.Length || literal[index + 1] != '?')
                        throw new ArgumentException("rule literal contains an invalid ? escape", nameof(chain));
                    index++;
                }
                if (literal.Any(ch => !char.IsAscii(ch) || ch is < ' ' or > '~'))
                    throw new ArgumentException("rule literal must be printable ASCII", nameof(chain));
            }
        }
    }

    private static void ValidateEncoding(string encoding)
    {
        if (string.Equals(encoding, "auto", StringComparison.OrdinalIgnoreCase)) return;
        if (encoding is null) throw new ArgumentException("encoding is required", nameof(encoding));
        var tokens = encoding.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) throw new ArgumentException("encoding is required", nameof(encoding));
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "utf8", "gbk", "cp437", "oem" };
        if (tokens.Any(token => !allowed.Contains(token)))
            throw new ArgumentException("unsupported encoding", nameof(encoding));
    }

    public sealed class NativeAttackSpec : IDisposable
    {
        private readonly SpecOwner _owner;
        private bool _disposed;

        public NativeAttackSpec(SpecOwner owner) => _owner = owner;

        public AcxAttackSpec Spec => _owner.Spec;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _owner.Dispose();
        }
    }

    public sealed class SpecOwner : IDisposable
    {
        private readonly List<IntPtr> _strings = new();
        private readonly List<IntPtr> _arrays = new();

        public SpecOwner(AcxAttackSpec spec) => Spec = spec;

        public AcxAttackSpec Spec;

        public void AddString(ref IntPtr field, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            field = Marshal.StringToCoTaskMemUTF8(value);
            _strings.Add(field);
        }

        public void AddStringArray(ref IntPtr field, ref uint count, IReadOnlyList<string> values)
        {
            if (values.Count == 0) return;
            field = Marshal.AllocHGlobal(values.Count * IntPtr.Size);
            _arrays.Add(field);
            for (var index = 0; index < values.Count; index++)
            {
                var value = Marshal.StringToCoTaskMemUTF8(values[index]);
                _strings.Add(value);
                Marshal.WriteIntPtr(field, index * IntPtr.Size, value);
            }
            count = (uint)values.Count;
        }

        public void AddCustom(ref AcxAttackSpec spec, IReadOnlyList<string> values)
        {
            if (values.Count != 4) throw new ArgumentException("four custom charsets required");
            AddString(ref spec.Custom0, values[0]);
            AddString(ref spec.Custom1, values[1]);
            AddString(ref spec.Custom2, values[2]);
            AddString(ref spec.Custom3, values[3]);
        }

        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Spec.Input.Free();
            foreach (var pointer in _strings) Marshal.FreeCoTaskMem(pointer);
            foreach (var pointer in _arrays) Marshal.FreeHGlobal(pointer);
            _strings.Clear();
            _arrays.Clear();
        }
    }
}
