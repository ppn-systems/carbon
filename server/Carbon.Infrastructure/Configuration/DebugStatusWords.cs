// Copyright (c) 2026 PPN Systems. All rights reserved.

#if DEBUG
using System;
using System.Globalization;

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// The shape of <c>CARBON_DEBUG_STATUS_EFFECTS</c>, the saved text of status effects (ADR-073): <c>v1</c> then
/// <c>key:remainingMs:stacks:level</c> entries, or <c>key:remainingMs:stacks</c> entries without it, joined by <c>;</c>.
/// Which keys exist is the gameplay config's to say.
/// </summary>
internal static class DebugStatusWords
{
    public static string Read(VariableReader variables, string name)
    {
        if (variables.Text(name) is not { } raw)
        {
            return string.Empty;
        }

        string[] items = raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        bool versioned = items.Length > 0 && string.Equals(items[0], "v1", StringComparison.Ordinal);
        int first = versioned ? 1 : 0;
        bool right = items.Length > first;
        for (int i = first; right && i < items.Length; i++)
        {
            string[] parts = items[i].Split(':');
            right = parts.Length == (versioned ? 4 : 3) && parts[0].Length > 0 &&
                uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out uint remainingMs) && remainingMs > 0U &&
                byte.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out _) &&
                (!versioned || (byte.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out byte level) && level > 0));
        }

        return right ? raw : throw VariableReader.Refusal(name, "'v1;key:ms:stacks:level;...' or 'key:ms:stacks;...'", raw);
    }
}
#endif
