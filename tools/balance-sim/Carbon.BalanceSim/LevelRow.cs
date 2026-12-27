// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One equivalent monster stage of the run.</summary>
/// <param name="Level">Equivalent monster stage.</param>
/// <param name="Power">Combat Power (SM) when the stage was reached.</param>
/// <param name="RealmTier">Active Dark Fantasy Power Realm tier (1..12).</param>
/// <param name="HoursAtReach">Cumulative play hours when the stage was reached.</param>
/// <param name="HoursInLevel">Hours spent at the stage.</param>
/// <param name="HoursAtVeins">Hours of them at veins: minutes mined and the gathering share of hunting.</param>
/// <param name="Kills">Kills at the stage.</param>
/// <param name="MeanTimeToKill">Mean seconds per kill.</param>
/// <param name="MeanTimeToDie">Mean seconds the character would survive the monsters it fought.</param>
/// <param name="GoldAtReach">Wallet gold when the stage was reached.</param>
/// <param name="Gear">Equipped tiers (weapon/chest/legs/head/feet) at the stage.</param>
/// <param name="WeaponForge">Weapon forge level.</param>
/// <param name="WeaponEnchantLines">Weapon enchant lines.</param>
internal sealed record LevelRow(
    int Level,
    ulong Power,
    int RealmTier,
    double HoursAtReach,
    double HoursInLevel,
    double HoursAtVeins,
    int Kills,
    double MeanTimeToKill,
    double MeanTimeToDie,
    long GoldAtReach,
    string Gear,
    int WeaponForge,
    int WeaponEnchantLines);
