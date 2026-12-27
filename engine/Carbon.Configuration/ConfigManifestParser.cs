// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.Documents.S2C;

namespace Carbon.Configuration;

/// <summary>
/// Converts a <see cref="ConfigManifestChangedEvent"/> packet to entries, rejecting any manifest that breaks the protocol
/// limits (mismatched arrays, invalid or duplicate names, oversize documents).
/// </summary>
public static class ConfigManifestParser
{
    /// <summary>Validates and converts <paramref name="manifest"/>.</summary>
    /// <param name="manifest">Received manifest packet.</param>
    /// <param name="entries">Entries in manifest order when valid.</param>
    /// <param name="error">Reason the manifest was rejected.</param>
    /// <returns><see langword="true"/> when the manifest is well-formed.</returns>
    public static bool TryParse(
        ConfigManifestChangedEvent manifest,
        [NotNullWhen(true)] out ConfigManifestEntry[]? entries,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        entries = null;

        ConfigDocumentWire[] documents = manifest.Documents ?? [];
        int count = documents.Length;
        if (count > ConfigProtocolLimits.MaxDocuments)
        {
            error = $"Manifest lists {count} documents; the limit is {ConfigProtocolLimits.MaxDocuments}.";
            return false;
        }

        ConfigManifestEntry[] result = new ConfigManifestEntry[count];
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            ConfigDocumentWire document = documents[i];
            string name = document.Name;
            if (!ConfigDocumentName.IsValid(name) || !seen.Add(name))
            {
                error = $"Manifest entry {i} has an invalid or duplicate name.";
                return false;
            }

            int length = document.ByteLength;
            if (length is < 0 or > ConfigProtocolLimits.MaxDocumentBytes)
            {
                error = $"Manifest entry '{name}' has an invalid byte length {length}.";
                return false;
            }

            result[i] = new ConfigManifestEntry(name, document.ContentHash, length, document.Version);
        }

        entries = result;
        error = null;
        return true;
    }
}
