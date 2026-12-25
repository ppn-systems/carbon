// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>Cost of +10 and a full enchant on a tier's weapon.</summary>
/// <param name="Tier">Tier.</param>
/// <param name="Weapon">Kit weapon code.</param>
/// <param name="IncomePerHour">Expected kill gold per hour over the tier's reference band (the owner targets' income).</param>
/// <param name="ForgeGold">Expected gold (fees, materials, scrolls, replacements) to +10.</param>
/// <param name="ForgeAttempts">Expected attempts.</param>
/// <param name="Catalysts">Expected catalysts (boss materials).</param>
/// <param name="Destroys">Expected destroyed items.</param>
/// <param name="ForgeHours">Hours of income.</param>
/// <param name="EnchantLines">Line cap.</param>
/// <param name="EnchantGold">Expected gold to fill the lines.</param>
/// <param name="EnchantHours">Hours of income.</param>
internal sealed record UpgradeCostRow(
    int Tier,
    string Weapon,
    double IncomePerHour,
    double ForgeGold,
    double ForgeAttempts,
    double Catalysts,
    double Destroys,
    double ForgeHours,
    int EnchantLines,
    double EnchantGold,
    double EnchantHours);
