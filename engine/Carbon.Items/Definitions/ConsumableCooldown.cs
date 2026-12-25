// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Definitions;

/// <summary>How long the server ignores the next consumable after one is used; the client shows and keeps the same wait.</summary>
public static class ConsumableCooldown
{
    /// <summary>The wait after a potion, in seconds: the longest of them, so the HUD sweeps against it.</summary>
    public const float PotionSeconds = 1.5f;

    /// <summary>Gets the wait after <paramref name="use"/>, in seconds.</summary>
    public static float SecondsAfter(ConsumableUseKind use) => use switch
    {
        ConsumableUseKind.Dose or ConsumableUseKind.TreasureMap => PotionSeconds,
        ConsumableUseKind.TamingTreat => 1f,
        ConsumableUseKind.SkillScroll => 0.75f,
        ConsumableUseKind.None or _ => 0f,
    };
}
