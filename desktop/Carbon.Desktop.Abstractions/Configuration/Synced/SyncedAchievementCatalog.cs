// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Catalog;
using Carbon.Progression.Achievements;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>One session's active <c>achievements.json</c> (ADR-014, ADR-108).</summary>
public sealed class SyncedAchievementCatalog
{
    private readonly SyncedConfigDocument<AchievementCatalog> _document = new(
        AchievementCatalog.DocumentName,
        AchievementCatalog.Embedded,
        AchievementCatalog.LoadFromJson);

    /// <summary>Gets the active catalog (embedded until server sync completes).</summary>
    public AchievementCatalog Current => _document.Current;

    /// <summary>Applies <c>achievements.json</c> from <paramref name="config"/> when present and valid.</summary>
    public bool Apply(ConfigCatalog config) => _document.Apply(config);
}
