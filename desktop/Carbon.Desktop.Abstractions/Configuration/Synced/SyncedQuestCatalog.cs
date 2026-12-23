// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Catalog;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>Parses <c>quests.json</c> from the server-synced config catalog (ADR-107 D4).</summary>
public sealed class SyncedQuestCatalog
{
    private readonly SyncedConfigDocument<QuestCatalog> _document = new(
        QuestCatalog.DocumentName,
        QuestCatalog.Embedded,
        QuestCatalog.LoadFromJson);

    /// <summary>Gets the active chain (embedded default until the server sync completes).</summary>
    public QuestCatalog Current => _document.Current;

    /// <summary>Applies <c>quests.json</c> from <paramref name="config"/> when present and valid.</summary>
    public bool Apply(ConfigCatalog config) => _document.Apply(config);
}
