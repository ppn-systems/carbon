// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Progression.Characters;

namespace Carbon.Progression.Config;

/// <summary>The stat contributions of one upgrade step in each direct <see cref="PrimaryAttributeId"/> (ADR-080).</summary>
public sealed class AttributeEffectsConfig
{
    /// <summary>Gets the effect of one MaxHealth step (+20 HP).</summary>
    public StatBlock MaxHealth { get; init; } = new();

    /// <summary>Gets the effect of one MaxMana step (+20 MP).</summary>
    public StatBlock MaxMana { get; init; } = new();

    /// <summary>Gets the effect of one Attack step (+2.5% Attack).</summary>
    public StatBlock Attack { get; init; } = new();

    /// <summary>Gets the effect of one SpellPower step (+2.5% SpellPower).</summary>
    public StatBlock SpellPower { get; init; } = new();

    /// <summary>Gets the effect of one Defense step (+2 Defense).</summary>
    public StatBlock Defense { get; init; } = new();

    /// <summary>Gets the effect of one MagicResist step (+2 MagicResist).</summary>
    public StatBlock MagicResist { get; init; } = new();

    /// <summary>Gets the effect of one MaxStamina step (+10 Stamina).</summary>
    public StatBlock MaxStamina { get; init; } = new();

    /// <summary>Gets the effect of one Critical step (+1% CritChance, +3% CritDamage).</summary>
    public StatBlock Critical { get; init; } = new();

    /// <summary>Gets the effect of one Agility step (+1% AttackSpeed, +0.75% MoveSpeed, +2 Evasion).</summary>
    public StatBlock Agility { get; init; } = new();

    /// <summary>Gets the effect block of <paramref name="attribute"/>, or <see langword="null"/> when it has none.</summary>
    public StatBlock? Get(PrimaryAttributeId attribute) => attribute switch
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
}
