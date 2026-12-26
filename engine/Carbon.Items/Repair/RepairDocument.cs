// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Items.Repair;

/// <summary>JSON shape of <c>resources/config/repair.json</c> (ADR-028). Compiled by <see cref="RepairCompiler"/>.</summary>
public sealed record RepairDocument
{
    /// <summary>Gets the schema version.</summary>
    public int Version { get; init; }

    /// <summary>Gets the durability one repair step restores, in percent of the item's maximum (divides 100).</summary>
    public int StepPercent { get; init; }

    /// <summary>Gets the material multiplier per item tier, in percent, indexed by <c>items.json</c> tier.</summary>
    [JsonInclude]
    public IReadOnlyList<int> TierPercent { get; internal set; } = [];

    /// <summary>Gets the tier of each repair venue.</summary>
    [JsonInclude]
    public RepairStationTiers Stations { get; internal set; } = new();

    /// <summary>Gets the blacksmith's gold fee.</summary>
    [JsonInclude]
    public RepairFeeDefinition BlacksmithFee { get; internal set; } = new();

    /// <summary>Gets the material families. Every item with durability is in exactly one family or in <see cref="NotRepairable"/>.</summary>
    [JsonInclude]
    public IReadOnlyList<RepairFamilyDefinition> Families { get; internal set; } = [];

    /// <summary>Gets the items that wear but cannot be repaired, such as one whose durability is what it holds.</summary>
    [JsonInclude]
    public IReadOnlyList<string> NotRepairable { get; internal set; } = [];

    /// <summary>Gets when a durability bar warns before the item breaks (ADR-035).</summary>
    [JsonInclude]
    public DurabilityWarningDefinition DurabilityWarning { get; internal set; } = new();

    /// <summary>Gets per-strike combat durability wear for weapons, indexed by <c>items.json</c> tier (defaults to <c>[1.5]</c> when omitted, ADR-081).</summary>
    public IReadOnlyList<float>? WeaponStrikeWearByTier { get; init; }

    /// <summary>Gets per-strike combat durability wear when fighting with a non-weapon tool (defaults to <c>2.2</c>, ADR-081).</summary>
    [JsonInclude]
    public float ToolCombatStrikeWear { get; internal set; } = 2.2f;
}
