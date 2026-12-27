// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Entities.Growth;

namespace Carbon.Progression.Config;

/// <summary>
/// Per-attribute Potential (TN) cost curves and step caps loaded from <c>progression.json</c> (ADR-080).
/// Core combat stats scale uncapped with differentiated TN curves (Attack/SpellPower &gt; Defense/MagicResist &gt; MaxHealth/MaxMana),
/// while special attributes enforce hard step caps.
/// </summary>
public sealed class AttributeCostsConfig
{
    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.MaxHealth"/>.</summary>
    public required AttributeCostConfig MaxHealth { get; init; }

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.MaxMana"/>.</summary>
    public required AttributeCostConfig MaxMana { get; init; }

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.Attack"/>.</summary>
    public required AttributeCostConfig Attack { get; init; }

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.SpellPower"/>.</summary>
    public required AttributeCostConfig SpellPower { get; init; }

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.Defense"/>.</summary>
    public required AttributeCostConfig Defense { get; init; }

    /// <summary>Gets the TN cost curve for <see cref="PrimaryAttributeId.MagicResist"/>.</summary>
    public required AttributeCostConfig MagicResist { get; init; }

    /// <summary>Gets the TN cost curve and cap for <see cref="PrimaryAttributeId.MaxStamina"/>.</summary>
    public required AttributeCostConfig MaxStamina { get; init; }

    /// <summary>Gets the TN cost curve and cap for <see cref="PrimaryAttributeId.Critical"/>.</summary>
    public required AttributeCostConfig Critical { get; init; }

    /// <summary>Gets the TN cost curve and cap for <see cref="PrimaryAttributeId.Agility"/>.</summary>
    public required AttributeCostConfig Agility { get; init; }

    /// <summary>Gets the cost curve for <paramref name="attribute"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="attribute"/> is not a direct attribute.</exception>
    public AttributeCostConfig Get(PrimaryAttributeId attribute) => attribute switch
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
        _ => throw new ArgumentOutOfRangeException(nameof(attribute), attribute, "Not a direct attribute."),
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
