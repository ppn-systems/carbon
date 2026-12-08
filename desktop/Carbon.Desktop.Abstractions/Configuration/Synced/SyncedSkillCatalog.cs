// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Catalog;
using Carbon.Data.Registry;
using Carbon.Items.Progression.Skills;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>
/// Parses <c>skills.json</c> from the server-synced config catalog (ADR-014, ADR-069)
/// and holds one session's active skill registry so modded skills render without recompilation.
/// </summary>
public sealed class SyncedSkillCatalog
{
    private readonly SyncedConfigDocument<DefinitionRegistry<ushort, SkillDefinition>> _document = new(
        SkillBookCatalog.DocumentName,
        SkillBookCatalog.Embedded,
        SkillBookCatalog.LoadFromJson);

    /// <summary>Gets the currently active skill registry (embedded default until server sync completes).</summary>
    public DefinitionRegistry<ushort, SkillDefinition> Current => _document.Current;

    /// <summary>Applies <c>skills.json</c> from <paramref name="config"/> when present and valid.</summary>
    public bool Apply(ConfigCatalog config) => _document.Apply(config);
}
