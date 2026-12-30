// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>The training under way (ADR-080): which skill and rank, what is left of it, and what finishing it now takes.</summary>
/// <param name="SkillId">The skill, 0 when nothing is trained.</param>
/// <param name="Rank">The rank being trained.</param>
/// <param name="Seconds">Whole seconds left, rounded up.</param>
/// <param name="Share">The share of the time already trained.</param>
/// <param name="Diamonds">What finishing now takes, as the server counts it.</param>
/// <param name="CanPay">Whether the character's diamonds cover it.</param>
internal readonly record struct SkillDrill(ushort SkillId, byte Rank, int Seconds, float Share, int Diamonds, bool CanPay)
{
    public bool Running => this.SkillId != 0;

    public static SkillDrill Of(IWorldReadModel world)
    {
        ushort skillId = world.Growth.TrainingSkillId;
        if (skillId == 0)
        {
            return default;
        }

        byte rank = world.Growth.TrainingTargetRank;
        long left = Math.Max(0L, world.Growth.TrainingFinishUtcMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        float share = 0f;
        int diamonds = 0;
        ProgressionConfig? cfg = world.Progression?.Current;
        if (cfg is not null && world.Skills.Current.TryGet(skillId, out SkillDefinition? skill))
        {
            diamonds = cfg.SkillTraining.ComputeRemainingSkipDiamonds(rank, skill.TrainingTier, left);
            if (cfg.SkillTraining.TryGetScaled(rank, skill.TrainingTier, out _, out _, out int total, out _, out _) && total > 0)
            {
                share = Math.Clamp(1f - (left / (total * 1000f)), 0f, 1f);
            }
        }

        bool canPay = world.IsLocalPlayerCreative || world.LocalPlayerDiamonds >= diamonds;
        return new SkillDrill(skillId, rank, (int)((left + 999L) / 1000L), share, diamonds, canPay);
    }
}
