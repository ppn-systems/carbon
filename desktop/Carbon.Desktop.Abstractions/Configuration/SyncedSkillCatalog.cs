// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Carbon.Configuration.Catalog;
using Carbon.Data.Registry;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Parses <c>skills.json</c> from the server-synced config catalog (ADR-014, ADR-069)
/// and holds one session's active skill registry so modded skills render without recompilation.
/// </summary>
public sealed class SyncedSkillCatalog
{
    private DefinitionRegistry<ushort, SkillDefinition> _current = SkillBookCatalog.Embedded;

    /// <summary>Gets the currently active skill registry (embedded default until server sync completes).</summary>
    public DefinitionRegistry<ushort, SkillDefinition> Current => Volatile.Read(ref _current);

    /// <summary>Applies <c>skills.json</c> from <paramref name="config"/> when present and valid.</summary>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet(SkillBookCatalog.DocumentName, out ConfigCatalogEntry? entry))
        {
            return false;
        }

        try
        {
            Volatile.Write(ref _current, SkillBookCatalog.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span)));
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            return false;
        }
    }

    /// <summary>Restores the embedded <c>skills.json</c> default.</summary>
    public void ResetToEmbedded() => Volatile.Write(ref _current, SkillBookCatalog.Embedded);
}
