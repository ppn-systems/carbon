// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>
/// What a skill does at a rank, and what the next rank changes: the one place the page of a skill and the tip of the bar
/// read it from. Built again only when the skill, the rank, the pools or the language change.
/// </summary>
internal sealed class SkillFacts
{
    private readonly DerivedTextCache _statusNames = new("status_effects.", ".name");
    private readonly List<SkillFact> _lines = new(8);
    private (SkillDefinition? Skill, byte Rank, float MaxMana, float MaxStamina, int Language) _key;

    public IReadOnlyList<SkillFact> Lines => _lines;

    /// <returns><see langword="true"/> when the lines were rebuilt.</returns>
    public bool Update(SkillDefinition skill, byte rank, float maxMana, float maxStamina)
    {
        (SkillDefinition?, byte, float, float, int) key = (skill, rank, maxMana, maxStamina, GameText.Current.Version);
        if (_key.Equals(key))
        {
            return false;
        }

        _key = key;
        this.Build(skill, rank, maxMana, maxStamina);
        return true;
    }

    /// <summary>The damage percent a mastery adds at <paramref name="rank"/>; an unlearned one previews rank 1.</summary>
    internal static int MasteryBonusPercent(SkillDefinition skill, byte rank) =>
        Percent(SkillMasteryPolicy.DamageMultiplier(skill, Math.Clamp(rank, (byte)1, skill.MaxRank)) - 1f);

    private static int Percent(float ratio) => (int)MathF.Round(ratio * 100f);

    private static string Whole(int value) => GameText.Format("hud.skills.val_percent", new TextArg("n", value));

    private static string Cost(int percent, float amount) => GameText.Format(
        "hud.skills.val_cost", new TextArg("pct", percent), new TextArg("n", (int)MathF.Ceiling(amount)));

    private void Build(SkillDefinition skill, byte rank, float maxMana, float maxStamina)
    {
        _lines.Clear();
        byte held = Math.Max(rank, (byte)1);
        bool grows = rank > 0 && rank < skill.MaxRank;
        SkillSpec now = skill.EvaluateRank(held);
        SkillSpec next = skill.EvaluateRank(grows ? (byte)(rank + 1) : held);
        if (skill.IsPassive)
        {
            this.Add("hud.skills.fact_damage", Bonus(skill, held), Bonus(skill, grows ? (byte)(rank + 1) : held));
        }
        else if (now.SelfHealRatio > 0f || now.StaminaRestoreRatio > 0f)
        {
            this.Add("hud.skills.fact_heal", Whole(Percent(now.SelfHealRatio)), Whole(Percent(next.SelfHealRatio)));
            this.Add("hud.skills.fact_stamina_back", Whole(Percent(now.StaminaRestoreRatio)), Whole(Percent(next.StaminaRestoreRatio)));
        }
        else
        {
            this.Add("hud.skills.fact_damage", Whole(Percent(now.DamageMultiplier)), Whole(Percent(next.DamageMultiplier)));
            if (now.Radius > 0f)
            {
                this.Add("hud.skills.fact_radius", Radius(now), Radius(next));
            }
        }

        if (!skill.IsPassive)
        {
            this.Add(
                "hud.skills.fact_mana",
                Cost(Percent(now.ManaCostPercent), now.ComputeManaCost(maxMana)),
                Cost(Percent(next.ManaCostPercent), next.ComputeManaCost(maxMana)));
            if (now.StaminaCostPercent > 0f)
            {
                this.Add(
                    "hud.skills.fact_stamina",
                    Cost(Percent(now.StaminaCostPercent), now.ComputeStaminaCost(maxStamina)),
                    Cost(Percent(next.StaminaCostPercent), next.ComputeStaminaCost(maxStamina)));
            }

            this.Add("hud.skills.fact_cooldown", Seconds(now), Seconds(next));
        }

        if (skill.ProcEffectKey is { Length: > 0 } effect)
        {
            string name = _statusNames.Text(effect, effect);
            string here = GameText.Format(
                "hud.skills.val_effect", new TextArg("effect", name), new TextArg("chance", Percent(skill.ProcChanceAt(in now))), new TextArg("level", now.ProcLevel));
            string there = Percent(skill.ProcChanceAt(in now)) == Percent(skill.ProcChanceAt(in next)) && now.ProcLevel == next.ProcLevel
                ? string.Empty
                : GameText.Format("hud.skills.val_effect_next", new TextArg("chance", Percent(skill.ProcChanceAt(in next))), new TextArg("level", next.ProcLevel));
            _lines.Add(new SkillFact("hud.skills.fact_effect", here, there, IsEffect: true));
        }
    }

    private static string Bonus(SkillDefinition skill, byte rank) =>
        GameText.Format("hud.skills.val_bonus", new TextArg("n", MasteryBonusPercent(skill, rank)));

    private static string Radius(in SkillSpec spec) => GameText.Format("hud.skills.val_number", new TextArg("n", (int)MathF.Round(spec.Radius)));

    private static string Seconds(in SkillSpec spec) =>
        GameText.Format("hud.skills.val_seconds", new TextArg("n", spec.CooldownSeconds, decimals: 1));

    private void Add(string label, string now, string next) =>
        _lines.Add(new SkillFact(label, now, string.Equals(now, next, StringComparison.Ordinal) ? string.Empty : next));
}
