// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>When a gear tier came within reach.</summary>
/// <param name="Tier">Tier 1..6.</param>
/// <param name="RequiredLevel">Reference monster stage of the tier's materials.</param>
/// <param name="BandEndLevel">Last stage of the tier's reference band.</param>
/// <param name="AffordableLevel">Stage at which the whole kit was first affordable prior to equipping (0 = equipped immediately).</param>
/// <param name="FirstPieceLevel">Stage at which the first piece was worn (0 = never).</param>
/// <param name="CompleteLevel">Stage at which every slot was this tier or better (0 = never).</param>
/// <param name="CompleteHours">Play hours at completion.</param>
/// <param name="SkippedSlots">Slots that went from a lower tier straight past this one.</param>
/// <param name="ForgeTargetLevel">Stage at which the tier's weapon reached the forge target (0 = never).</param>
/// <param name="FullEnchantLevel">Stage at which the tier's weapon held its full enchant lines (0 = never).</param>
internal sealed record GearTierRow(
    int Tier,
    int RequiredLevel,
    int BandEndLevel,
    int AffordableLevel,
    int FirstPieceLevel,
    int CompleteLevel,
    double CompleteHours,
    int SkippedSlots,
    int ForgeTargetLevel,
    int FullEnchantLevel);
