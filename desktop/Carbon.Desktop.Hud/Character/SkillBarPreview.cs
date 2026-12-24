// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// A sample skill bar with every slot on cooldown, for screenshots: learning six skills takes scrolls and hours of training,
/// which a capture cannot do. Visual only.
/// </summary>
internal static class SkillBarPreview
{
    /// <summary>Rank every sample skill is shown at.</summary>
    internal const byte Rank = 3;

    private static readonly float[] s_shares = [0.92f, 0.75f, 0.55f, 0.4f, 0.22f, 0.08f];

    /// <summary>Gets how many slots the sample fills, with skill ids 1 upward.</summary>
    internal static int Count => s_shares.Length;

    /// <summary>Gets the share of its cooldown that sample slot <paramref name="index"/> still waits.</summary>
    internal static float ShareOf(int index) => s_shares[index];
}
