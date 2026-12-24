// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// Lengths of the actions that are not hero attacks (those take <see cref="HeroAttackTiming"/>): skills, uses and monster
/// strikes. The client's action lasts this long and its effect is paced by it.
/// </summary>
public static class ActionDurations
{
    /// <summary>Gets the length of an action of <paramref name="kind"/> in seconds.</summary>
    public static float Seconds(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.AxeChop => 0.30f,
        ActionAnimationKind.PickaxeMine => 0.30f,
        ActionAnimationKind.BowShot => 0.26f,
        ActionAnimationKind.StaffCast => 0.28f,
        ActionAnimationKind.ConsumeItem => 0.56f,
        ActionAnimationKind.PlaceStructure => 0.20f,
        ActionAnimationKind.SpinSlash => 0.42f,
        ActionAnimationKind.ArcaneWave => 0.45f,
        ActionAnimationKind.SelfAura => 0.48f,
        ActionAnimationKind.EarthSlam => 0.46f,
        ActionAnimationKind.ShadowDash => 0.32f,
        ActionAnimationKind.VolleyShot => 0.30f,
        ActionAnimationKind.FlameBurst => 0.38f,
        ActionAnimationKind.LightningStrike => 0.38f,
        ActionAnimationKind.GuardAegis => 0.48f,
        ActionAnimationKind.SwordSlash
            or ActionAnimationKind.MonsterStrike
            or ActionAnimationKind.MonsterBowShot
            or ActionAnimationKind.MonsterSpellCast
            or ActionAnimationKind.MonsterHeavySlam
            or ActionAnimationKind.Punch
            or ActionAnimationKind.None
            or _ => 0.24f,
    };
}
