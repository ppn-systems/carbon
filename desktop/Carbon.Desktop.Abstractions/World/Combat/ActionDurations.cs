// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// The one rule of how long an action is drawn, for the player and for everybody else: a hero attack lasts its
/// <see cref="HeroAttackTiming"/> (the clip and the server's damage tick line up, <c>docs/art/combat-animation.md</c>
/// §3.1), an act its <see cref="PlayerActDurations"/> (ADR-135), and skills and monster strikes the lengths below.
/// </summary>
public static class ActionDurations
{
    /// <summary>Gets the length in seconds of an action of <paramref name="kind"/> at <paramref name="comboStep"/>.</summary>
    public static float Seconds(ActionAnimationKind kind, byte comboStep = 0)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, comboStep));
        if (timing.Total > 0f)
        {
            return timing.Total;
        }

        PlayerAct act = ActOf(kind);
        return act != PlayerAct.None ? PlayerActDurations.Seconds(act) : OfSkill(kind);
    }

    private static PlayerAct ActOf(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.ConsumeItem => PlayerAct.Eat,
        ActionAnimationKind.Drink => PlayerAct.Drink,
        ActionAnimationKind.Reach => PlayerAct.Reach,
        ActionAnimationKind.Hammer => PlayerAct.Hammer,
        ActionAnimationKind.Fell => PlayerAct.Fell,
        ActionAnimationKind.Till => PlayerAct.Till,
        ActionAnimationKind.Sow => PlayerAct.Sow,
        ActionAnimationKind.Pour => PlayerAct.Pour,
        ActionAnimationKind.Pluck => PlayerAct.Pluck,
        ActionAnimationKind.Dig => PlayerAct.Dig,
        ActionAnimationKind.Kneel => PlayerAct.Kneel,
        ActionAnimationKind.None
        or ActionAnimationKind.SwordSlash
        or ActionAnimationKind.AxeChop
        or ActionAnimationKind.PickaxeMine
        or ActionAnimationKind.MonsterStrike
        or ActionAnimationKind.SpinSlash
        or ActionAnimationKind.ArcaneWave
        or ActionAnimationKind.SelfAura
        or ActionAnimationKind.BowShot
        or ActionAnimationKind.StaffCast
        or ActionAnimationKind.MonsterBowShot
        or ActionAnimationKind.MonsterSpellCast
        or ActionAnimationKind.MonsterHeavySlam
        or ActionAnimationKind.Punch
        or ActionAnimationKind.EarthSlam
        or ActionAnimationKind.ShadowDash
        or ActionAnimationKind.VolleyShot
        or ActionAnimationKind.FlameBurst
        or ActionAnimationKind.LightningStrike
        or ActionAnimationKind.GuardAegis
        or _ => PlayerAct.None,
    };

    private static float OfSkill(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.SpinSlash => 0.42f,
        ActionAnimationKind.ArcaneWave => 0.45f,
        ActionAnimationKind.SelfAura => 0.48f,
        ActionAnimationKind.EarthSlam => 0.46f,
        ActionAnimationKind.ShadowDash => 0.32f,
        ActionAnimationKind.VolleyShot => 0.30f,
        ActionAnimationKind.FlameBurst => 0.38f,
        ActionAnimationKind.LightningStrike => 0.38f,
        ActionAnimationKind.GuardAegis => 0.48f,
        ActionAnimationKind.None
        or ActionAnimationKind.SwordSlash
        or ActionAnimationKind.AxeChop
        or ActionAnimationKind.PickaxeMine
        or ActionAnimationKind.MonsterStrike
        or ActionAnimationKind.ConsumeItem
        or ActionAnimationKind.Hammer
        or ActionAnimationKind.BowShot
        or ActionAnimationKind.StaffCast
        or ActionAnimationKind.MonsterBowShot
        or ActionAnimationKind.MonsterSpellCast
        or ActionAnimationKind.MonsterHeavySlam
        or ActionAnimationKind.Punch
        or ActionAnimationKind.Drink
        or ActionAnimationKind.Reach
        or ActionAnimationKind.Fell
        or ActionAnimationKind.Till
        or ActionAnimationKind.Sow
        or ActionAnimationKind.Pour
        or ActionAnimationKind.Pluck
        or ActionAnimationKind.Dig
        or ActionAnimationKind.Kneel
        or _ => 0.24f,
    };
}
