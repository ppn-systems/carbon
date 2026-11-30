// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// The client's view of the server's <c>skills.json</c> (ADR-014, ADR-048). Falls back to the shipped defaults
/// embedded in <c>Carbon.Items</c> until the first verified sync completes; replaced atomically on sync.
/// </summary>
public sealed class SyncedSkillCatalog
{
    private volatile SkillRules _current = SkillRules.LoadShippedDefaults();

    /// <summary>Gets the active skill rules.</summary>
    public SkillRules Current => _current;

    /// <summary>Rebuilds the skill rules from a verified config sync.</summary>
    /// <param name="config">Verified server config.</param>
    /// <returns><see langword="true"/> when <c>skills.json</c> was present and valid.</returns>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet(SkillRules.DocumentName, out ConfigCatalogEntry? entry))
        {
            return false;
        }

        try
        {
            _current = SkillRules.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span));
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
