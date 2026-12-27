// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sockets;

/// <summary>The stat a gem raises (ADR-093 D2, ADR-198), in percent. The names are the <c>gems.json</c> <c>stat</c> values.</summary>
public enum GemStat : byte
{
    /// <summary>Not a stat.</summary>
    None = 0,

    /// <summary>Damage, added to the set damage bonus and the weapon damage enchant.</summary>
    DamagePercent,

    /// <summary>Max health.</summary>
    MaxHealthPercent,

    /// <summary>Max mana.</summary>
    MaxManaPercent,

    /// <summary>Attack speed, in percent points.</summary>
    AttackSpeedPercent,

    /// <summary>Stamina regeneration.</summary>
    StaminaRegenPercent,

    /// <summary>Crit chance, in percent points.</summary>
    CritChancePercent,

    /// <summary>Armor defense of the piece the gem sits in.</summary>
    ArmorPercent,

    /// <summary>Weapon damage against a target under a quarter of its health, added to the executioner enchant.</summary>
    ExecuteDamagePercent,

    /// <summary>Melee damage taken reflected to the attacking monster.</summary>
    ThornsPercent,

    /// <summary>Power earned from the wearer's kills.</summary>
    PowerGainPercent,

    /// <summary>Potential earned from the wearer's kills.</summary>
    PotentialGainPercent,

    /// <summary>Gold the wearer takes from what kills drop.</summary>
    GoldGainPercent,

    /// <summary>Chance a weapon hit applies the existing <c>bleeding</c> status.</summary>
    BleedChancePercent,

    /// <summary>Shorter <c>burning</c> on the wearer.</summary>
    BurnWardPercent,

    /// <summary>Less stamina per swing.</summary>
    StaminaCostPercent,

    /// <summary>Move speed.</summary>
    MoveSpeedPercent,

    /// <summary>Health regeneration.</summary>
    HealthRegenPercent,

    /// <summary>Shorter <c>poisoned</c> on the wearer.</summary>
    PoisonWardPercent,

    /// <summary>Less wear of the weapon the gem sits in.</summary>
    DurabilityLossPercent,

    /// <summary>Shorter <c>frostbite</c> and <c>slowed</c> on the wearer.</summary>
    FrostWardPercent,
}
