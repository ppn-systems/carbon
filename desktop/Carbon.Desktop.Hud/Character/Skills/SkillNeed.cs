// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>What the next rank of a skill asks for, and whether the character has it.</summary>
/// <param name="Next">The shared rule's answer, with the numbers of the rank.</param>
/// <param name="Power">The character's Power.</param>
/// <param name="Potential">The character's Potential.</param>
/// <param name="Creative">Whether the character is in creative mode, which pays nothing.</param>
internal readonly record struct SkillNeed(SkillRankCheck Next, ulong Power, ulong Potential, bool Creative)
{
    /// <summary>Gets whether there is a next rank with numbers to show.</summary>
    public bool Listed => this.Next.Verdict is SkillRankVerdict.Met or SkillRankVerdict.NeedsPower;

    public bool LacksPower => this.Next.Verdict == SkillRankVerdict.NeedsPower;

    // Power is the shared rule; Potential is what training alone costs.
    public bool LacksPotential => this.Listed && !this.Creative && this.Potential < this.Next.PotentialCost;

    public bool Met => this.Listed && !this.LacksPower && !this.LacksPotential;

    /// <summary>Gets the line of the time the next rank takes, or the scrolls in its place.</summary>
    public string TimeLine() => GameText.Plural(
        "hud.skills.tip_train_time",
        this.Next.ScrollCount,
        new TextArg("time", DurationTextFormatter.Format(this.Next.DurationSeconds)),
        new TextArg("scrolls", this.Next.ScrollCount));

    public static SkillNeed Of(IWorldCombatView combat, SkillDefinition skill, byte rank) => new(
        SkillRankRequirement.Check(
            combat.Progression?.Current?.SkillTraining, skill, rank, combat.LocalPlayerPower, combat.IsLocalPlayerCreative),
        combat.LocalPlayerPower,
        combat.LocalPlayerPotential,
        combat.IsLocalPlayerCreative);
}
