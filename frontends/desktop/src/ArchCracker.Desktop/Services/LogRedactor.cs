// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using System.Text;

namespace ArchCracker.Desktop.Services;

/// <summary>
/// Removes password material from native log text before it reaches the UI
/// dispatcher. Report export applies the same rules to its assembled text.
/// </summary>
public static class LogRedactor
{
    public static string Redact(string message, byte[]? password = null)
    {
        if (string.IsNullOrEmpty(message)) return string.Empty;
        var result = message;
        if (password is { Length: > 0 })
        {
            result = ReplaceAll(result, SafeUtf8(password), "<redacted>");
            result = ReplaceAll(result, Convert.ToHexString(password), "<redacted>");
            result = ReplaceAll(result, Convert.ToHexString(password).ToLowerInvariant(), "<redacted>");
            result = ReplaceAll(result, Convert.ToBase64String(password), "<redacted>");
            var urlSafeBase64 = Convert.ToBase64String(password)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
            result = ReplaceAll(result, urlSafeBase64, "<redacted>");
        }
        return result;
    }

    private static string SafeUtf8(byte[] bytes)
    {
        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { return string.Empty; }
    }

    private static string ReplaceAll(string source, string needle, string replacement)
    {
        if (needle.Length == 0) return source;
        return source.Replace(needle, replacement, StringComparison.Ordinal);
    }
}
