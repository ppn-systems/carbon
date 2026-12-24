// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Progression.Skills;

namespace Carbon.ScreenshotTool;

/// <summary>
/// A sample skill bar with six slots on cooldown (<c>CARBON_UI_PREVIEW=skill-cooldowns</c>): learning six skills takes
/// scrolls and hours of training, which a capture cannot do. Visual only.
/// </summary>
internal sealed class SampleSkillBarSource : ISkillBarSource
{
    private const byte Rank = 3;

    private static readonly float[] s_shares = [0.92f, 0.75f, 0.55f, 0.4f, 0.22f, 0.08f];

    public int LoadSlots(IWorldCombatView world, Span<ushort> skillIds, Span<int> slotIndices)
    {
        for (int i = 0; i < s_shares.Length; i++)
        {
            slotIndices[i] = i;
            skillIds[i] = (ushort)(i + 1);
        }

        return s_shares.Length;
    }

    public byte RankOf(IWorldCombatView world, ushort skillId) => Rank;

    public float CooldownOf(IWorldCombatView world, SkillDefinition skill) => s_shares[skill.Id - 1] * skill.EvaluateRank(Rank).CooldownSeconds;
}
