// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Characters;

namespace Carbon.Progression.Config;

/// <summary>The stat contributions of one upgrade step in each direct <see cref="PrimaryAttributeId"/> (ADR-080).</summary>
public sealed class AttributeEffectsConfig
{
    /// <summary>Gets the effect of one MaxHealth step (+24 HP).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock MaxHealth { get; internal set; } = new();

    /// <summary>Gets the effect of one MaxMana step (+20 MP).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock MaxMana { get; internal set; } = new();

    /// <summary>Gets the effect of one Attack step (+3% Attack).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock Attack { get; internal set; } = new();

    /// <summary>Gets the effect of one SpellPower step (+3% SpellPower).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock SpellPower { get; internal set; } = new();

    /// <summary>Gets the effect of one Defense step (+2 Defense).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock Defense { get; internal set; } = new();

    /// <summary>Gets the effect of one MagicResist step (+2 MagicResist).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock MagicResist { get; internal set; } = new();

    /// <summary>Gets the effect of one MaxStamina step (+10 Stamina).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock MaxStamina { get; internal set; } = new();

    /// <summary>Gets the effect of one Critical step (+1% CritChance, +3% CritDamage).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock Critical { get; internal set; } = new();

    /// <summary>Gets the effect of one Agility step (+1% AttackSpeed, +0.75% MoveSpeed, +2 Evasion).</summary>
    [JsonRequired, JsonInclude]
    public StatBlock Agility { get; internal set; } = new();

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
