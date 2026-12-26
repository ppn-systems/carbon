// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>What keeps the skill of a slot from being cast now.</summary>
internal enum SkillSlotState : byte
{
    Ready = 0,
    Waiting = 1,
    Locked = 2,
    LacksMana = 3,
    LacksStamina = 4,
}

/// <summary>The state of one slot of the skill bar.</summary>
/// <param name="State">The one thing the slot says.</param>
/// <param name="Share">
/// What is left of a wait or a lock; of a lack, how much of the cost one has, of the pool further from enough.
/// </param>
internal readonly record struct SkillSlotReading(SkillSlotState State, float Share)
{
    /// <summary>Gets whether something is short, which a bar under the icon fills towards.</summary>
    public bool Lacks => this.State is SkillSlotState.LacksMana or SkillSlotState.LacksStamina;

    public static SkillSlotReading Of(
        in SkillSpec spec, float cooldown, float lockLeft, float lockDuration, float mana, float maxMana, float stamina, float maxStamina)
    {
        if (SkillSlotFace.IsWaiting(cooldown))
        {
            return new SkillSlotReading(SkillSlotState.Waiting, spec.CooldownSeconds > 0.1f ? Math.Clamp(cooldown / spec.CooldownSeconds, 0f, 1f) : 0f);
        }

        if (lockLeft > SkillSlotFace.WaitFloor)
        {
            return new SkillSlotReading(SkillSlotState.Locked, Math.Clamp(lockLeft / MathF.Max(0.1f, lockDuration), 0f, 1f));
        }

        float manaShare = Held(mana, spec.ComputeManaCost(maxMana));
        float staminaShare = Held(stamina, spec.ComputeStaminaCost(maxStamina));
        return manaShare >= 1f && staminaShare >= 1f ? new SkillSlotReading(SkillSlotState.Ready, 0f)
            : manaShare <= staminaShare ? new SkillSlotReading(SkillSlotState.LacksMana, manaShare)
            : new SkillSlotReading(SkillSlotState.LacksStamina, staminaShare);
    }

    private static float Held(float has, float cost) => cost <= 0f || has >= cost ? 1f : Math.Clamp(has / cost, 0f, 1f);
}
