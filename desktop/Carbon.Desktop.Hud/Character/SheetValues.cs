// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Progression.Characters;

namespace Carbon.Desktop.Hud.Character;

/// <summary>Every value of the sheet, once, in the order of the sheet.</summary>
internal static class SheetValues
{
    /// <summary>Gets the values, group by group.</summary>
    public static ImmutableArray<SheetValue> All { get; } =
    [
        new(SheetGroup.Survival, "stat.max_hp", static r => StatText.Whole(r.Stats.MaxHealth), static r => Pool(
            "stat.tip_max_hp", r.Stats.MaxHealth, r.Config.HealthRegenMaxHealthFraction)),
        new(SheetGroup.Survival, "stat.max_mp", static r => StatText.Whole(r.Stats.MaxMana), static r => Pool(
            "stat.tip_max_mp", r.Stats.MaxMana, r.Config.ManaRegenMaxManaFraction)),
        new(SheetGroup.Survival, "stat.stamina", static r => StatText.Whole(r.Stats.MaxStamina), static r => Say(
            "stat.tip_stamina", StatText.Whole(r.Stats.MaxStamina))),
        new(SheetGroup.Survival, "stat.hp_regen", static r => StatText.PerSecond(r.Stats.HealthRegenPerSecond), static r => Say(
            "stat.tip_hp_regen", GameText.Numbers.Fraction(r.Stats.HealthRegenPerSecond, 1))),
        new(SheetGroup.Survival, "stat.mp_regen", static r => StatText.PerSecond(r.Stats.ManaRegenPerSecond), static r => Say(
            "stat.tip_mp_regen", GameText.Numbers.Fraction(r.Stats.ManaRegenPerSecond, 1))),
        new(SheetGroup.Offense, "stat.atk", static r => StatText.Multiplier(r.Stats.AttackMultiplier), static r => Say(
            "stat.tip_atk", StatText.Multiplier(r.Stats.AttackMultiplier))),
        new(SheetGroup.Offense, "stat.matk", static r => StatText.Multiplier(r.Stats.SpellPowerMultiplier), static r => Say(
            "stat.tip_matk", StatText.Multiplier(r.Stats.SpellPowerMultiplier))),
        new(SheetGroup.Offense, "stat.crit", static r => StatText.Chance(r.Stats.CritChance), static r => Capped(
            "stat.tip_crit", StatText.Chance(r.Stats.CritChance), StatText.Share(r.Config.Caps.CritChance))),
        new(SheetGroup.Offense, "stat.crit_dmg", static r => StatText.Chance(r.Stats.CritDamage), static r => Capped(
            "stat.tip_crit_dmg", StatText.Chance(r.Stats.CritDamage), StatText.Share(r.Config.Caps.CritDamage))),
        new(SheetGroup.Offense, "stat.atk_speed", static r => StatText.Multiplier(r.Stats.AttackSpeedMultiplier), static r => Capped(
            "stat.tip_atk_speed", StatText.Multiplier(r.Stats.AttackSpeedMultiplier), StatText.Share(r.Config.Caps.AttackSpeed))),
        new(SheetGroup.Defense, "stat.def", static r => Mitigated(r.Stats.Defense, r.Config.Mitigation.Physical, r.Level), static r => Reducing(
            "stat.tip_def", r.Stats.Defense, r.Config.Mitigation.Physical, r.Level)),
        new(SheetGroup.Defense, "stat.mres", static r => Mitigated(r.Stats.MagicResist, r.Config.Mitigation.Magical, r.Level), static r => Reducing(
            "stat.tip_mres", r.Stats.MagicResist, r.Config.Mitigation.Magical, r.Level)),
        new(SheetGroup.Defense, "stat.evasion", static r => StatText.Chance(Dodge(r)), static r => GameText.Format(
            "stat.tip_evasion",
            new TextArg("value", StatText.Whole(r.Stats.Evasion)),
            new TextArg("pct", StatText.Share(Dodge(r))),
            new TextArg("cap", StatText.Share(r.Config.Mitigation.Evasion.Cap)))),
        new(SheetGroup.Defense, "stat.move_speed", static r => StatText.Multiplier(r.Stats.MoveSpeedMultiplier), static r => Capped(
            "stat.tip_move_speed", StatText.Multiplier(r.Stats.MoveSpeedMultiplier), StatText.Share(r.Config.Caps.MoveSpeed))),
    ];

    private static float Dodge(in SheetReading r)
    {
        DerivedCharacterStats stats = r.Stats;
        return r.Config.Mitigation.GetEvasionChance(in stats, r.Level);
    }

    private static string Mitigated(float rating, MitigationCurve curve, int level) =>
        $"{StatText.Whole(rating)} ({StatText.Share(curve.Evaluate(rating, level))})";

    private static string Say(string key, string value) => GameText.Format(key, new TextArg("value", value));

    private static string Capped(string key, string value, string cap) =>
        GameText.Format(key, new TextArg("value", value), new TextArg("cap", cap));

    private static string Pool(string key, float value, float regenFraction) => GameText.Format(
        key,
        new TextArg("value", StatText.Whole(value)),
        new TextArg("regen", GameText.Numbers.Fraction(value * regenFraction, 1)));

    private static string Reducing(string key, float rating, MitigationCurve curve, int level) => GameText.Format(
        key,
        new TextArg("value", StatText.Whole(rating)),
        new TextArg("pct", StatText.Share(curve.Evaluate(rating, level))),
        new TextArg("cap", StatText.Share(curve.Cap)));
}
