// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Progression.Quests;

/// <summary>JSON shape of <c>resources/config/quests.json</c> (ADR-107 D4). Compiled by <see cref="QuestCatalog"/>.</summary>
public sealed record QuestCatalogDocument
{
    /// <summary>Document version.</summary>
    public int Version { get; set; }

    /// <summary>The chain, in order.</summary>
    public IReadOnlyList<QuestDefinition> Quests { get; set; } = [];
}
