// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;

namespace Carbon.Items.Sets;

/// <summary>One compiled armor set from <c>item_sets.json</c> (ADR-087).</summary>
/// <param name="Id">Lower_snake id; the locale key is <c>item_set.&lt;id&gt;</c>.</param>
/// <param name="Name">Fallback display name.</param>
/// <param name="ItemIds">Member items, one per armor slot.</param>
/// <param name="Thresholds">Bonuses, fewest pieces first.</param>
public sealed record ItemSetDefinition(string Id, string Name, ImmutableArray<uint> ItemIds, ImmutableArray<ItemSetThreshold> Thresholds);
