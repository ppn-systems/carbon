// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text;
using System;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Progression.Characters;

namespace Carbon.Desktop.Hud.Character;

/// <summary>How a hero's numbers are written: the sheet, the bag's card and the question before a spend all ask here.</summary>
internal static class StatText
{
    /// <summary>Gets the name of <paramref name="attribute"/>.</summary>
    public static string NameOf(PrimaryAttributeId attribute) => attribute switch
    {
        PrimaryAttributeId.MaxHealth => GameText.Get("attribute.max_health"),
        PrimaryAttributeId.MaxMana => GameText.Get("attribute.max_mana"),
        PrimaryAttributeId.Attack => GameText.Get("attribute.attack"),
        PrimaryAttributeId.SpellPower => GameText.Get("attribute.spell_power"),
        PrimaryAttributeId.Defense => GameText.Get("attribute.defense"),
        PrimaryAttributeId.MagicResist => GameText.Get("attribute.magic_resist"),
        PrimaryAttributeId.MaxStamina => GameText.Get("attribute.max_stamina"),
        PrimaryAttributeId.Critical => GameText.Get("attribute.critical"),
        PrimaryAttributeId.Agility => GameText.Get("attribute.agility"),
        _ => attribute.ToString(),
    };

    /// <summary>A rating or a pool: a whole number.</summary>
    public static string Whole(float value) => GameText.Numbers.Quantity((long)MathF.Round(value));

    /// <summary>A multiplier of 1 as 100%.</summary>
    public static string Multiplier(float multiplier) => GameText.Numbers.Percent(multiplier * 100f, 0);

    /// <summary>A fraction of 1 with up to one decimal.</summary>
    public static string Chance(float fraction) => GameText.Numbers.Percent(fraction * 100f, 1);

    /// <summary>A fraction of 1 without decimals.</summary>
    public static string Share(float fraction) => GameText.Numbers.Percent(fraction * 100f, 0);

    /// <summary>An amount regained each second.</summary>
    public static string PerSecond(float value) =>
        GameText.Format("stat.per_second", new TextArg("value", GameText.Numbers.Fraction(value, 1)));

    /// <summary>Gets what <paramref name="steps"/> points that each give <paramref name="block"/> add, as "+14 max health +0.7 defense".</summary>
    public static string Gain(StatBlock block, uint steps = 1U)
    {
        ArgumentNullException.ThrowIfNull(block);
        StringBuilder text = new(48);
        Append(text, block.MaxHealth * steps, "stat.unit_hp", percent: false);
        Append(text, block.MaxMana * steps, "stat.unit_mp", percent: false);
        Append(text, block.Attack * steps, "stat.unit_atk", percent: true);
        Append(text, block.SpellPower * steps, "stat.unit_matk", percent: true);
        Append(text, block.Defense * steps, "stat.unit_def", percent: false);
        Append(text, block.MagicResist * steps, "stat.unit_mres", percent: false);
        Append(text, block.CritChance * steps, "stat.unit_crit", percent: true);
        Append(text, block.CritDamage * steps, "stat.unit_crit_dmg", percent: true);
        Append(text, block.AttackSpeed * steps, "stat.unit_aspd", percent: true);
        Append(text, block.MoveSpeed * steps, "stat.unit_mspd", percent: true);
        Append(text, block.Evasion * steps, "stat.unit_eva", percent: false);
        Append(text, block.MaxStamina * steps, "stat.unit_sta", percent: false);
        Append(text, block.HealthRegen * steps, "stat.unit_hp_regen", percent: false);
        Append(text, block.ManaRegen * steps, "stat.unit_mp_regen", percent: false);
        return text.ToString();
    }

    private static void Append(StringBuilder text, float value, string unitKey, bool percent)
    {
        if (value <= 0f)
        {
            return;
        }

        if (text.Length > 0)
        {
            _ = text.Append(' ');
        }

        float shown = percent ? value * 100f : value;
        _ = text.Append('+')
            .Append(GameText.Numbers.Fraction(shown, 2))
            .Append(percent ? "% " : " ")
            .Append(GameText.Get(unitKey));
    }
}
