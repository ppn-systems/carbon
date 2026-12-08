// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Catalog.Actors;

/// <summary>
/// Rolled equipment loadout and derived combat bonuses applied to a spawned humanoid monster.
/// </summary>
/// <param name="HeadId">Equipped head armor item ID (0 if none).</param>
/// <param name="ChestId">Equipped chest armor item ID (0 if none).</param>
/// <param name="LegsId">Equipped leg armor item ID (0 if none).</param>
/// <param name="FeetId">Equipped feet armor item ID (0 if none).</param>
/// <param name="WeaponId">Equipped held weapon item ID (0 if none).</param>
/// <param name="WeaponUpgrade">Weapon enhancement glow level (0..5).</param>
/// <param name="BonusDamage">Additional attack power contributed by the equipped weapon.</param>
/// <param name="BonusDefense">Additional defense contributed by the equipped armor pieces.</param>
/// <param name="BonusHealth">Additional max health contributed by the equipped armor pieces.</param>
public readonly record struct MonsterEquipmentLoadout(
    ushort HeadId,
    ushort ChestId,
    ushort LegsId,
    ushort FeetId,
    ushort WeaponId,
    byte WeaponUpgrade,
    float BonusDamage,
    float BonusDefense,
    float BonusHealth)
{
    /// <summary>Empty loadout for unequipped monsters.</summary>
    public static MonsterEquipmentLoadout None => default;

    /// <summary>Gets whether at least one weapon or armor piece is equipped.</summary>
    public bool HasAny =>
        this.HeadId != 0 || this.ChestId != 0 || this.LegsId != 0 || this.FeetId != 0 || this.WeaponId != 0;
}
