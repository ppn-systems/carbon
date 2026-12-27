// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Config.Documents;

namespace Carbon.Contracts.Config.ModAssets;

/// <summary>
/// Validation and parsing rules for server-synced mod asset wire paths formatted as
/// <c>&lt;modId&gt;/&lt;category&gt;/&lt;relativePath&gt;</c> (ADR-071).
/// Rejects path traversal, Windows separators, control characters, empty segments, and unallowlisted file types.
/// </summary>
public static class ModAssetPath
{
    /// <summary>Art asset category (<c>assets/art</c>).</summary>
    public const string CategoryArt = "art";

    /// <summary>Audio asset category (<c>assets/audio</c>).</summary>
    public const string CategoryAudio = "audio";

    /// <summary>VFX asset category (<c>assets/vfx</c>).</summary>
    public const string CategoryVfx = "vfx";

    /// <summary>Localization asset category (<c>assets/localization</c>).</summary>
    public const string CategoryLocalization = "localization";

    /// <summary>Determines whether <paramref name="path"/> is a safe canonical mod asset path.</summary>
    public static bool IsValid(string? path) => TryParse(path, out _, out _, out _);

    /// <summary>
    /// Validates <paramref name="path"/> and extracts its mod identifier, asset category, and relative path.
    /// </summary>
    public static bool TryParse(
        string? path,
        out string modId,
        out string category,
        out string relativePath)
    {
        modId = string.Empty;
        category = string.Empty;
        relativePath = string.Empty;

        if (string.IsNullOrEmpty(path) || path.Length > ConfigProtocolLimits.MaxAssetPathLength)
        {
            return false;
        }

        for (int i = 0; i < path.Length; i++)
        {
            char c = path[i];
            if (c < ' ' || c == '\x7F' || c is '\\' or ':')
            {
                return false;
            }
        }

        if (path[0] == '/' || path[^1] == '/')
        {
            return false;
        }

        int firstSlash = path.IndexOf('/', StringComparison.Ordinal);
        if (firstSlash < 0)
        {
            return false;
        }

        int secondSlash = path.IndexOf('/', firstSlash + 1);
        if (secondSlash < 0 || secondSlash + 1 >= path.Length)
        {
            return false;
        }

        string candidateModId = path[..firstSlash];
        if (!IsValidModId(candidateModId))
        {
            return false;
        }

        string candidateCategory = path[(firstSlash + 1)..secondSlash];
        string candidateRel = path[(secondSlash + 1)..];
        if (!ValidateSegments(candidateRel) || !IsAllowedExtension(candidateCategory, candidateRel))
        {
            return false;
        }

        modId = candidateModId;
        category = candidateCategory;
        relativePath = candidateRel;
        return true;
    }

    private static bool IsValidModId(string id)
    {
        if (id.Length is < 2 or > 48)
        {
            return false;
        }

        for (int i = 0; i < id.Length; i++)
        {
            char c = id[i];
            if (c is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '_'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ValidateSegments(string relativePath)
    {
        int start = 0;
        while (start < relativePath.Length)
        {
            int slash = relativePath.IndexOf('/', start);
            int end = slash < 0 ? relativePath.Length : slash;
            int len = end - start;
            if (len == 0)
            {
                return false;
            }

            if ((len == 1 && relativePath[start] == '.') ||
                (len == 2 && relativePath[start] == '.' && relativePath[start + 1] == '.'))
            {
                return false;
            }

            for (int i = start; i < end; i++)
            {
                char c = relativePath[i];
                bool safe = char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.';
                if (!safe)
                {
                    return false;
                }
            }

            start = end + 1;
        }

        return true;
    }

    private static bool IsAllowedExtension(string category, string relativePath) => category switch
    {
        CategoryArt => relativePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase),
        CategoryAudio => relativePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            || relativePath.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase),
        CategoryVfx => relativePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            || relativePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase),
        CategoryLocalization => relativePath.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)
            && relativePath.IndexOf('/', StringComparison.Ordinal) < 0,
        _ => false,
    };
}
