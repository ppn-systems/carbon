// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Repair;

/// <summary>JSON shape of <c>resources/config/repair.json</c> (ADR-028). Compiled by <see cref="RepairTable"/>.</summary>
public sealed record RepairDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the durability one repair step restores, in percent of the item's maximum (divides 100).</summary>
    public int StepPercent { get; set; }

    /// <summary>Gets or sets the material multiplier per item tier, in percent, indexed by <c>items.json</c> tier.</summary>
    public IReadOnlyList<int> TierPercent { get; set; } = [];

    /// <summary>Gets or sets the tier of each repair venue.</summary>
    public RepairStationTiers Stations { get; set; } = new();

    /// <summary>Gets or sets the blacksmith's gold fee.</summary>
    public RepairFeeDefinition BlacksmithFee { get; set; } = new();

    /// <summary>Gets or sets the material families. Every item with durability is in exactly one family or in <see cref="NotRepairable"/>.</summary>
    public IReadOnlyList<RepairFamilyDefinition> Families { get; set; } = [];

    /// <summary>Gets or sets the items that wear but cannot be repaired, such as one whose durability is what it holds.</summary>
    public IReadOnlyList<string> NotRepairable { get; set; } = [];

    /// <summary>Gets or sets when a durability bar warns before the item breaks (ADR-035).</summary>
    public DurabilityWarningDefinition DurabilityWarning { get; set; } = new();

    /// <summary>Gets or sets per-strike combat durability wear for weapons, indexed by <c>items.json</c> tier (defaults to <c>[1.5]</c> when omitted, ADR-081).</summary>
    public IReadOnlyList<float>? WeaponStrikeWearByTier { get; set; }

    /// <summary>Gets or sets per-strike combat durability wear when fighting with a non-weapon tool (defaults to <c>2.2</c>, ADR-081).</summary>
    public float ToolCombatStrikeWear { get; set; } = 2.2f;
}
