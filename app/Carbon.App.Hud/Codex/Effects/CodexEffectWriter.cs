// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Ui.Skin;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Creatures.Definitions;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;

namespace Carbon.App.Hud.Codex.Effects;

/// <summary>
/// Writes the page of one status effect from what the client is sent: its definition, the items, skills and monsters that
/// name it. What only the server knows (shrines, springs and the like) is left to the effect's own description.
/// </summary>
internal sealed class CodexEffectWriter(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex)
{
    private const string Lasts = "codex_effect.label.lasts";
    private const string Does = "codex_effect.label.does";
    private const string Stacks = "codex_effect.label.stacks";
    private const string Levels = "codex_effect.label.levels";
    private const string Danger = "codex_effect.label.danger";
    private const string From = "codex_effect.label.from";
    private const string Inflict = "codex_effect.label.inflict";
    private const string Cure = "codex_effect.label.cure";

    private static readonly string[] s_labels = [Lasts, Does, Stacks, Levels, Danger, From, Inflict, Cure];

    private readonly StatusLevelLabels _numerals = new();
    private readonly CachedText _value = new();
    private readonly CachedText _interval = new();
    private readonly CachedText _duration = new();
    private readonly List<(string Kind, string Text)> _values = new(8);

    private CodexProse _prose = null!; // Write sets the three before anything is added.
    private BitmapFont _font = null!;
    private float _width;
    private float _indent;
    private string? _label;

    public void Write(CodexProse prose, BitmapFont font, float width, StatusEffectDefinition def)
    {
        (_prose, _font, _width) = (prose, font, width);
        prose.Clear();
        prose.Add(font, GameText.Get("status_effects." + def.Key + ".desc"), width);
        prose.AddGap();

        float indent = 0f;
        foreach (string key in s_labels)
        {
            indent = MathF.Max(indent, font.MeasureString(GameText.Get(key), TextLayoutOptions.Default, UiMetrics.BodyScale).Width);
        }

        _indent = MathF.Ceiling(indent) + UiMetrics.Space2;

        this.WriteRules(def);
        this.WriteSources(def);
        this.WriteCures(def);
    }

    private void WriteRules(StatusEffectDefinition def)
    {
        this.Section(Lasts);
        this.Line(this.Duration(def));

        this.Section(Does);
        this.Values(def, 1);
        if (def.MaxLevel > 1)
        {
            (string Kind, string Text)[] first = [.. _values];
            this.Values(def, def.MaxLevel);
            foreach ((string kind, string last) in _values)
            {
                string? before = Array.Find(first, value => value.Kind == kind).Text;
                this.Line(before is not null && before != last
                    ? GameText.Format(
                        "codex_effect.range", new TextArg("first", before), new TextArg("level", _numerals.Numeral(def.MaxLevel)),
                        new TextArg("last", last))
                    : last);
            }
        }
        else
        {
            foreach ((_, string value) in _values)
            {
                this.Line(value);
            }
        }

        this.Section(Stacks);
        if (def.MaxStacks > 1)
        {
            this.Line(GameText.Format("codex_effect.stacks.up_to", new TextArg("count", def.MaxStacks)));
        }
        else if (def.Derived == StatusDerivation.None)
        {
            this.Line(GameText.Get(def.Stacking == StatusStacking.Strongest ? "codex_effect.stacks.strongest" : "codex_effect.stacks.refresh"));
        }

        this.Section(Levels);
        if (def.MaxLevel > 1)
        {
            this.Line(GameText.Format(
                "codex_effect.levels", new TextArg("first", _numerals.Numeral(1)), new TextArg("last", _numerals.Numeral(def.MaxLevel))));
        }

        this.Section(Danger);
        if (def.MagnitudeAt(1) > 0f && def.TickIntervalSeconds > 0f)
        {
            this.Line(GameText.Get(def.Lethal ? "codex_effect.danger.lethal" : "codex_effect.danger.not_lethal"));
        }
    }

    private string Duration(StatusEffectDefinition def)
    {
        if (def.Derived != StatusDerivation.None)
        {
            return GameText.Get("codex_effect.lasts.condition");
        }

        // Drowning's long timer is never what ends it: surfacing is.
        return def.Key == "drowning"
            ? GameText.Get("codex_effect.lasts.surfacing")
            : DurationTextFormatter.Format(_duration, def.DurationSeconds);
    }

    // What the effect does at a level, one string for each thing it changes.
    private void Values(StatusEffectDefinition def, byte level)
    {
        _values.Clear();
        if (def.Stun)
        {
            _values.Add((StatusEffectValueText.StunKey, GameText.Get(StatusEffectValueText.StunKey)));
        }

        if (def.Root)
        {
            _values.Add((StatusEffectValueText.RootKey, GameText.Get(StatusEffectValueText.RootKey)));
        }

        if (def.MagnitudeAt(level) > 0f && def.TickIntervalSeconds > 0f)
        {
            _values.Add(("damage", StatusEffectValueText.Damage(_value, _interval, def, def.MagnitudeAt(level))));
        }

        this.Multiplier(StatusEffectValueText.SpeedKey, def.MoveSpeedMultiplierAt(level));
        this.Multiplier(StatusEffectValueText.DamageDealtKey, def.DamageDealtMultiplierAt(level));
        this.Multiplier(StatusEffectValueText.ViewKey, def.ViewRadiusMultiplierAt(level));
        this.Multiplier(StatusEffectValueText.HealthRegenKey, def.HealthRegenMultiplierAt(level));
        this.Multiplier(StatusEffectValueText.StaminaRegenKey, def.StaminaRegenMultiplierAt(level));
        this.Multiplier("codex_effect.harvest", def.HarvestYieldMultiplier);
    }

    private void Multiplier(string key, float value)
    {
        if (MathF.Abs(value - 1f) > 0.001f)
        {
            _values.Add((key, StatusEffectValueText.Multiplier(_value, key, value)));
        }
    }

    private void WriteSources(StatusEffectDefinition def)
    {
        this.Section(From);
        this.Items(def, cures: false);
        if (def.Derived != StatusDerivation.None)
        {
            this.Line(GameText.Get("status_effects.source.needs"));
        }

        if (combat.StatusEffectDefinitions.HeavyHitEffect?.Id == def.Id)
        {
            this.Line(GameText.Get("status_effects.source.heavy_hit"));
        }

        if (combat.StatusEffectDefinitions.RestedEffect?.Id == def.Id)
        {
            this.Line(GameText.Get("status_effects.source.sleep"));
        }

        foreach (SkillDefinition skill in combat.Skills.Current.All)
        {
            bool self = OnCaster(skill);
            if (self && skill.ProcEffectKey == def.Key)
            {
                this.Line(SkillName(skill));
            }
            else if (self && skill.Tier3BonusEffectKey == def.Key)
            {
                this.Line(SkillFromRank(skill, 3));
            }
        }

        this.Monsters(def);

        this.Section(Inflict);
        foreach (SkillDefinition skill in combat.Skills.Current.All)
        {
            if (!OnCaster(skill) && skill.ProcEffectKey == def.Key)
            {
                this.Line(SkillName(skill));
            }
        }
    }

    private void WriteCures(StatusEffectDefinition def)
    {
        this.Section(Cure);
        this.Items(def, cures: true);
        foreach (SkillDefinition skill in combat.Skills.Current.All)
        {
            if (skill.Tier2CleanseEffects is { } cleansed && Array.IndexOf(cleansed, def.Key) >= 0)
            {
                this.Line(SkillFromRank(skill, 2));
            }
        }

        if (def.ExtinguishedByWater)
        {
            this.Line(GameText.Get("codex_effect.cure.water"));
        }

        if (def.Derived is StatusDerivation.Hungry or StatusDerivation.Starving)
        {
            this.Line(GameText.Get("codex_effect.cure.eat"));
        }
        else if (def.Derived == StatusDerivation.Tired)
        {
            this.Line(GameText.Get("codex_effect.cure.rest"));
        }

        if (def.SurvivesDeath)
        {
            this.Line(GameText.Get("codex_effect.cure.survives_death"));
        }
        else if (def.Category == StatusCategory.Debuff && def.Derived == StatusDerivation.None)
        {
            this.Line(GameText.Get("codex_effect.cure.death"));
        }
    }

    // The items that give the effect, or take it away; those this character has not seen are only counted.
    private void Items(StatusEffectDefinition def, bool cures)
    {
        int unseen = 0;
        foreach (ItemArchetype item in inventory.Items.Rules.Items.All)
        {
            bool named = cures ? Names(item.CleansesStatusEffects, def.Key) : item.GrantsStatusEffect == def.Key;
            if (!named)
            {
                continue;
            }

            if (CodexDiscovery.Item(combat, codex, item.Id))
            {
                this.Link(GameText.ItemName(item.Code, inventory.Items.Rules.GetDisplayName(item.Id)), (ushort)item.Id, 0);
            }
            else
            {
                unseen++;
            }
        }

        this.Unseen(unseen);
    }

    // The monsters whose blows carry the effect: the procs of the status config and those of a monster's own attacks.
    private void Monsters(StatusEffectDefinition def)
    {
        int unseen = 0;
        foreach (MonsterDefinition monster in combat.Monsters.Current.Definitions)
        {
            if (!this.Carries(monster, def))
            {
                continue;
            }

            if (combat.IsLocalPlayerCreative || codex.View.GetKillCount(monster.ArchetypeId) > 0)
            {
                this.Link(GameText.MonsterName(monster.Id, monster.DisplayName), 0, monster.ArchetypeId);
            }
            else
            {
                unseen++;
            }
        }

        this.Unseen(unseen);
    }

    private bool Carries(MonsterDefinition monster, StatusEffectDefinition def)
    {
        foreach (MonsterProcEntry proc in combat.StatusEffectDefinitions.MonsterProcs)
        {
            if (proc.Effect.Id == def.Id && proc.Monster == monster.Id)
            {
                return true;
            }
        }

        foreach (AttackProfileDefinition attack in monster.Attacks)
        {
            if (attack.ProcEffectKey == def.Key)
            {
                return true;
            }
        }

        return monster.RareProc?.EffectKey == def.Key;
    }

    // A skill that puts its effect on who casts it, not on who it hits.
    private static bool OnCaster(SkillDefinition skill) => skill.EffectKind is SkillEffectKind.SelfBuff or SkillEffectKind.SelfRestore;

    private static string SkillName(SkillDefinition skill) => GameText.Get("skill." + skill.Code + ".name");

    // The rank a skill's visual tier begins at, asked of the skill's own rule.
    private static string SkillFromRank(SkillDefinition skill, byte tier)
    {
        byte rank = 1;
        while (rank < skill.MaxRank && SkillDefinition.ResolveTier(rank) < tier)
        {
            rank++;
        }

        return GameText.Format("codex_effect.skill_rank", new TextArg("skill", SkillName(skill)), new TextArg("rank", rank));
    }

    private static bool Names(IReadOnlyList<string> keys, string key)
    {
        for (int i = 0; i < keys.Count; i++)
        {
            if (keys[i] == key)
            {
                return true;
            }
        }

        return false;
    }

    private void Unseen(int count)
    {
        if (count > 0)
        {
            this.Line(GameText.Format("codex_effect.unseen", new TextArg("count", count)));
        }
    }

    // The label is written beside the first line of its section, and not at all when the section has none.
    private void Section(string label) => _label = GameText.Get(label);

    private void Line(string text)
    {
        _prose.Add(_font, text, _width - _indent, _indent, _label);
        _label = null;
    }

    private void Link(string name, ushort item, ushort monster)
    {
        _prose.AddLink(name, _indent, _label, item, monster);
        _label = null;
    }
}
