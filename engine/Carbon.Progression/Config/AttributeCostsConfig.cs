// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Contracts.Entities;

namespace Carbon.Progression.Config;

/// <summary>
/// Per-attribute Potential (TN) cost curves and step caps loaded from <c>progression.json</c> (ADR-080).
/// Core combat stats scale uncapped with differentiated TN curves (Attack/SpellPower &gt; Defense/MagicResist &gt; MaxHealth/MaxMana),
/// while special attributes enforce hard step caps.
/// </summary>
public sealed class AttributeCostsConfig
{
    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.MaxHealth"/>.</summary>
    public AttributeCostConfig MaxHealth { get; init; } = new() { BaseCost = 100UL, LinearCost = 35UL, QuadraticCost = 2UL, MaxSteps = 0U };

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.MaxMana"/>.</summary>
    public AttributeCostConfig MaxMana { get; init; } = new() { BaseCost = 100UL, LinearCost = 35UL, QuadraticCost = 2UL, MaxSteps = 0U };

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.Attack"/>.</summary>
    public AttributeCostConfig Attack { get; init; } = new() { BaseCost = 600UL, LinearCost = 220UL, QuadraticCost = 16UL, MaxSteps = 0U };

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.SpellPower"/>.</summary>
    public AttributeCostConfig SpellPower { get; init; } = new() { BaseCost = 600UL, LinearCost = 220UL, QuadraticCost = 16UL, MaxSteps = 0U };

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.Defense"/>.</summary>
    public AttributeCostConfig Defense { get; init; } = new() { BaseCost = 250UL, LinearCost = 90UL, QuadraticCost = 6UL, MaxSteps = 0U };

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.MagicResist"/>.</summary>
    public AttributeCostConfig MagicResist { get; init; } = new() { BaseCost = 250UL, LinearCost = 90UL, QuadraticCost = 6UL, MaxSteps = 0U };

    /// <summary>Gets the TN cost curve and cap for <see cref="PrimaryAttributeId.MaxStamina"/>.</summary>
    public AttributeCostConfig MaxStamina { get; init; } = new() { BaseCost = 1_500UL, LinearCost = 2_500UL, QuadraticCost = 800UL, MaxSteps = 20U };

    /// <summary>Gets the TN cost curve and cap for <see cref="PrimaryAttributeId.Critical"/>.</summary>
    public AttributeCostConfig Critical { get; init; } = new() { BaseCost = 8_000UL, LinearCost = 15_000UL, QuadraticCost = 5_000UL, MaxSteps = 20U };

    /// <summary>Gets the TN cost curve and cap for <see cref="PrimaryAttributeId.Agility"/>.</summary>
    public AttributeCostConfig Agility { get; init; } = new() { BaseCost = 5_000UL, LinearCost = 10_000UL, QuadraticCost = 3_500UL, MaxSteps = 20U };

    /// <summary>Gets the cost curve for <paramref name="attribute"/>, or <see langword="null"/> when unknown.</summary>
    public AttributeCostConfig? Get(PrimaryAttributeId attribute) => attribute switch
    {
        PrimaryAttributeId.MaxHealth => this.MaxHealth,
        PrimaryAttributeId.MaxMana => this.MaxMana,
        PrimaryAttributeId.Attack => this.Attack,
        PrimaryAttributeId.SpellPower => this.SpellPower,
        PrimaryAttributeId.Defense => this.Defense,
        PrimaryAttributeId.MagicResist => this.MagicResist,
        PrimaryAttributeId.MaxStamina => this.MaxStamina,
        PrimaryAttributeId.Critical => this.Critical,
        PrimaryAttributeId.Agility => this.Agility,
        _ => null,
    };

    /// <summary>Validates all per-attribute cost entries.</summary>
    /// <exception cref="InvalidDataException">Thrown when any entry is missing or out of range.</exception>
    public void Validate()
    {
        ValidateEntry(this.MaxHealth, "attributeCosts.maxHealth");
        ValidateEntry(this.MaxMana, "attributeCosts.maxMana");
        ValidateEntry(this.Attack, "attributeCosts.attack");
        ValidateEntry(this.SpellPower, "attributeCosts.spellPower");
        ValidateEntry(this.Defense, "attributeCosts.defense");
        ValidateEntry(this.MagicResist, "attributeCosts.magicResist");
        ValidateEntry(this.MaxStamina, "attributeCosts.maxStamina");
        ValidateEntry(this.Critical, "attributeCosts.critical");
        ValidateEntry(this.Agility, "attributeCosts.agility");
    }

    private static void ValidateEntry(AttributeCostConfig? entry, string section)
    {
        if (entry is null)
        {
            throw new InvalidDataException($"progression.json is missing '{section}'.");
        }

        entry.Validate(section);
    }
}
