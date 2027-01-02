// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// JSON model of a monster's tactical personality (the optional <c>behavior</c> block in <c>monsters.json</c>).
/// Every member has a conservative default so a monster without the block behaves like a plain brawler.
/// </summary>
public sealed class MonsterBehaviorDefinition
{
    /// <summary>Gets the combat positioning role.</summary>
    [JsonInclude]
    public MonsterRole Role { get; internal set; } = MonsterRole.Melee;

    /// <summary>
    /// Gets the distance ranged monsters and casters try to hold from the target; 0 = midpoint of
    /// <see cref="MonsterDefinition.RetreatRange"/> and <see cref="MonsterDefinition.EngageRange"/>.
    /// </summary>
    public float PreferredRange { get; init; }

    /// <summary>Gets the half width of the band around <see cref="PreferredRange"/> where the monster is content to strafe.</summary>
    [JsonInclude]
    public float RangeTolerance { get; internal set; } = 24f;

    /// <summary>Gets the strafe speed as a fraction of move speed while holding range; 0 disables strafing.</summary>
    public float StrafeSpeedFactor { get; init; }

    /// <summary>Gets the ticks between strafe direction flips.</summary>
    [JsonInclude]
    public uint StrafeSwitchTicks { get; internal set; } = 45;

    /// <summary>Gets the melee surround ring radius (must be below <see cref="MonsterDefinition.EngageRange"/>); 0 disables.</summary>
    public float SurroundRadius { get; init; }

    /// <summary>Gets the pack identifier; monsters with the same pack assist each other. Empty = solitary.</summary>
    public string? Pack { get; init; }

    /// <summary>Gets the radius in which pack allies answer a call for help.</summary>
    public float AssistRadius { get; init; }

    /// <summary>Gets the health fraction at or below which the monster flees once per engagement; 0 = never flees.</summary>
    public float FleeHealthFraction { get; init; }

    /// <summary>Gets the flee duration in ticks.</summary>
    public uint FleeTicks { get; init; }

    /// <summary>Gets the optional status effect key (e.g. <c>war_haste</c>) granted when fleeing at low HP.</summary>
    public string? FleeStatusEffectKey { get; init; }

    /// <summary>Gets the amplifier level applied with <see cref="FleeStatusEffectKey"/> (1..255).</summary>
    [JsonInclude]
    public byte FleeStatusEffectLevel { get; internal set; } = 1;

    /// <summary>Gets the consecutive chase ticks without reaching the target before giving up and leashing; 0 = never.</summary>
    public uint GiveUpTicks { get; init; }

    /// <summary>Gets the threat-switch hysteresis factor (new leader must exceed the current target's threat by this factor).</summary>
    [JsonInclude]
    public float ThreatSwitchMargin { get; internal set; } = 1.1f;

    /// <summary>
    /// Gets the ticks one that lies hidden takes to show itself once someone is within its aggro range or strikes it
    /// (ADR-227 D10); 0 = it does not hide.
    /// </summary>
    public uint EmergeTicks { get; init; }

    /// <summary>
    /// Gets whether it lies under the lava (ADR-227 D10): born only in a lake, woken by a blow or by somebody who wades,
    /// and never left lying on dry ground. Needs <see cref="MonsterDefinition.WalksInLava"/> and <see cref="EmergeTicks"/>.
    /// </summary>
    public bool LurksInLava { get; init; }

    /// <summary>Gets the aggro and assist radius multiplier at night.</summary>
    [JsonInclude]
    public float NightAggroMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the leash radius multiplier at night.</summary>
    [JsonInclude]
    public float NightLeashMultiplier { get; internal set; } = 1f;
}
