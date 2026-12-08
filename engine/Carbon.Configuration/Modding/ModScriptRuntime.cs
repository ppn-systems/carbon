// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Primitives.Random;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Sandboxed, AOT-safe runtime evaluating declarative <c>.script.json</c> mod rules with deterministic RNG and
/// strict per-event action step budgets (ADR-069).
/// </summary>
public sealed class ModScriptRuntime
{
    /// <summary>Maximum action steps executed per single event trigger to guarantee bounded server tick execution.</summary>
    public const int MaxStepsPerEvent = 64;

    private static readonly ModScriptRuntime s_empty = new([]);

    private readonly Dictionary<ModScriptEventKind, List<CompiledRule>> _byEvent;
    private readonly Dictionary<string, List<CompiledRule>> _byCommand;
    private readonly List<ModScriptCommandRegistration> _commands;

    private ModScriptRuntime(List<CompiledRule> rules)
    {
        _byEvent = new Dictionary<ModScriptEventKind, List<CompiledRule>>();
        _byCommand = new Dictionary<string, List<CompiledRule>>(StringComparer.OrdinalIgnoreCase);
        _commands = [];
        HashSet<string> seenCmds = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < rules.Count; i++)
        {
            CompiledRule r = rules[i];
            if (!_byEvent.TryGetValue(r.Event, out List<CompiledRule>? list))
            {
                list = [];
                _byEvent[r.Event] = list;
            }

            list.Add(r);
            if (r.Event == ModScriptEventKind.OnCommand && !string.IsNullOrWhiteSpace(r.Command))
            {
                if (!_byCommand.TryGetValue(r.Command, out List<CompiledRule>? cmdList))
                {
                    cmdList = [];
                    _byCommand[r.Command] = cmdList;
                }

                cmdList.Add(r);
                if (seenCmds.Add(r.Command))
                {
                    _commands.Add(new ModScriptCommandRegistration(
                        r.ModId,
                        r.Command,
                        string.IsNullOrWhiteSpace(r.Description) ? $"/{r.Command}" : r.Description,
                        r.RequiredPermission));
                }
            }
        }
    }

    /// <summary>Gets an empty runtime with zero rules.</summary>
    public static ModScriptRuntime Empty => s_empty;

    /// <summary>Gets total compiled rules across all mods.</summary>
    public int RuleCount
    {
        get
        {
            int count = 0;
            foreach (List<CompiledRule> list in _byEvent.Values)
            {
                count += list.Count;
            }

            return count;
        }
    }

    /// <summary>Gets slash commands declared by loaded mods.</summary>
    public IReadOnlyList<ModScriptCommandRegistration> RegisteredCommands => _commands;

    /// <summary>Loads and validates all <c>scripts/*.script.json</c> files from <paramref name="mods"/>.</summary>
    public static ModScriptRuntime LoadFromMods(IReadOnlyList<ModPackEntry> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        if (mods.Count == 0)
        {
            return s_empty;
        }

        List<CompiledRule> compiled = [];
        for (int m = 0; m < mods.Count; m++)
        {
            ModPackEntry mod = mods[m];
            for (int s = 0; s < mod.ScriptFiles.Count; s++)
            {
                string path = mod.ScriptFiles[s];
                ModScriptDocument doc;
                try
                {
                    doc = JsonSerializer.Deserialize(File.ReadAllText(path), ModdingJsonContext.Default.ModScriptDocument)
                        ?? throw new InvalidDataException($"Script '{path}' deserialized to null.");
                }
                catch (JsonException ex)
                {
                    throw new InvalidDataException($"Mod '{mod.Manifest.Id}' has malformed script '{path}': {ex.Message}", ex);
                }

                for (int r = 0; r < doc.Rules.Count; r++)
                {
                    compiled.Add(CompileRule(mod.Manifest.Id, doc.Rules[r], path));
                }
            }
        }

        return compiled.Count == 0 ? s_empty : new ModScriptRuntime(compiled);
    }

    /// <summary>Executes all matching non-command rules for <paramref name="eventKind"/> up to <see cref="MaxStepsPerEvent"/>.</summary>
    public int ExecuteEvent(
        ModScriptEventKind eventKind,
        in ModScriptEventData args,
        IModScriptContext context,
        ref DeterministicRandom rng)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!_byEvent.TryGetValue(eventKind, out List<CompiledRule>? list) || list.Count == 0)
        {
            return 0;
        }

        return ExecuteRules(list, in args, context, ref rng);
    }

    /// <summary>Executes matching <c>on_command</c> rules for <paramref name="commandName"/>.</summary>
    public bool TryExecuteCommand(
        string commandName,
        in ModScriptEventData args,
        IModScriptContext context,
        ref DeterministicRandom rng,
        out int stepsExecuted)
    {
        ArgumentNullException.ThrowIfNull(context);
        stepsExecuted = 0;
        if (string.IsNullOrWhiteSpace(commandName) || !_byCommand.TryGetValue(commandName.Trim(), out List<CompiledRule>? list))
        {
            return false;
        }

        stepsExecuted = ExecuteRules(list, in args, context, ref rng);
        return true;
    }

    private static int ExecuteRules(
        List<CompiledRule> rules,
        in ModScriptEventData args,
        IModScriptContext context,
        ref DeterministicRandom rng)
    {
        int steps = 0;
        for (int i = 0; i < rules.Count && steps < MaxStepsPerEvent; i++)
        {
            CompiledRule rule = rules[i];
            if (!EvaluateCondition(rule.Condition, in args, ref rng))
            {
                continue;
            }

            for (int a = 0; a < rule.Actions.Length && steps < MaxStepsPerEvent; a++)
            {
                ExecuteAction(rule.Actions[a], in args, context);
                steps++;
            }
        }

        return steps;
    }

    private static bool EvaluateCondition(ModScriptCondition? cond, in ModScriptEventData args, ref DeterministicRandom rng)
    {
        if (cond is null)
        {
            return true;
        }

        if (cond.MinLevel > 0 && args.PlayerLevel < cond.MinLevel)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(cond.WorldId) &&
            !string.Equals(cond.WorldId, args.WorldId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (cond.IsNight is bool reqNight && args.IsNight != reqNight)
        {
            return false;
        }

        if (cond.IsBloodMoon is bool reqBlood && args.IsBloodMoon != reqBlood)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(cond.MonsterId) &&
            !string.Equals(cond.MonsterId, args.MonsterId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        float chance = Math.Clamp(cond.Chance, 0f, 1f);
        return chance >= 1f || rng.NextFloat() < chance;
    }

    private static void ExecuteAction(CompiledAction action, in ModScriptEventData args, IModScriptContext context)
    {
        string text = string.IsNullOrEmpty(action.Text)
            ? string.Empty
            : action.Text
                .Replace("{player}", args.PlayerName, StringComparison.Ordinal)
                .Replace("{world}", args.WorldId, StringComparison.Ordinal)
                .Replace("{monster}", args.MonsterId, StringComparison.Ordinal);

        switch (action.Type)
        {
            case ModScriptActionType.Announce:
                context.Announce(args.WorldId, text);
                break;
            case ModScriptActionType.Reply:
                if (args.PlayerConnectionId != 0UL)
                {
                    context.Reply(args.PlayerConnectionId, text);
                }

                break;
            case ModScriptActionType.GrantItem:
                if (args.PlayerConnectionId != 0UL)
                {
                    context.GrantItem(args.PlayerConnectionId, action.Target, Math.Max(1, action.Count));
                }

                break;
            case ModScriptActionType.GrantGold:
                if (args.PlayerConnectionId != 0UL)
                {
                    context.GrantGold(args.PlayerConnectionId, action.Amount);
                }

                break;
            case ModScriptActionType.GrantXp:
                if (args.PlayerConnectionId != 0UL)
                {
                    context.GrantXp(args.PlayerConnectionId, action.Amount);
                }

                break;
            case ModScriptActionType.ApplyEffect:
                if (args.PlayerConnectionId != 0UL)
                {
                    context.ApplyEffect(args.PlayerConnectionId, action.Target, MathF.Max(0.5f, action.DurationSeconds), Math.Max(1, action.Level));
                }

                break;
            case ModScriptActionType.SummonMonster:
                context.SummonMonster(args.WorldId, args.PlayerConnectionId, action.Target, Math.Clamp(action.Count, 1, 20));
                break;
            case ModScriptActionType.SetWeather:
                context.SetWeather(args.WorldId, action.Target);
                break;
            case ModScriptActionType.SetNightEvent:
                context.SetNightEvent(args.WorldId, action.Target);
                break;
            default:
                break;
        }
    }

    private static CompiledRule CompileRule(string modId, ModScriptRule raw, string sourcePath)
    {
        ModScriptEventKind ev = ParseEvent(raw.Event, modId, sourcePath);
        string command = raw.Command.Trim().TrimStart('/');
        if (ev == ModScriptEventKind.OnCommand && string.IsNullOrWhiteSpace(command))
        {
            throw new InvalidDataException($"Mod '{modId}' rule '{raw.Id}' in '{sourcePath}' has event 'on_command' without a command name.");
        }

        CompiledAction[] actions = new CompiledAction[raw.Actions.Count];
        for (int i = 0; i < raw.Actions.Count; i++)
        {
            ModScriptAction a = raw.Actions[i];
            actions[i] = new CompiledAction(
                ParseActionType(a.Type, modId, sourcePath),
                a.Text ?? string.Empty,
                a.Target ?? string.Empty,
                a.Count,
                a.Amount,
                a.DurationSeconds,
                a.Level);
        }

        return new CompiledRule(modId, ev, command, raw.Description ?? string.Empty, raw.RequiredPermission ?? string.Empty, raw.Condition, actions);
    }

    private static ModScriptEventKind ParseEvent(string raw, string modId, string sourcePath) => raw.Trim().ToLowerInvariant() switch
    {
        "on_world_start" => ModScriptEventKind.OnWorldStart,
        "on_player_join" => ModScriptEventKind.OnPlayerJoin,
        "on_command" => ModScriptEventKind.OnCommand,
        "on_monster_killed" => ModScriptEventKind.OnMonsterKilled,
        "on_night_start" => ModScriptEventKind.OnNightStart,
        "on_blood_moon_start" => ModScriptEventKind.OnBloodMoonStart,
        _ => throw new InvalidDataException($"Mod '{modId}' declares unknown script event '{raw}' in '{sourcePath}'."),
    };

    private static ModScriptActionType ParseActionType(string raw, string modId, string sourcePath) => raw.Trim().ToLowerInvariant() switch
    {
        "announce" => ModScriptActionType.Announce,
        "reply" => ModScriptActionType.Reply,
        "grant_item" => ModScriptActionType.GrantItem,
        "grant_gold" => ModScriptActionType.GrantGold,
        "grant_xp" => ModScriptActionType.GrantXp,
        "apply_effect" => ModScriptActionType.ApplyEffect,
        "summon_monster" => ModScriptActionType.SummonMonster,
        "set_weather" => ModScriptActionType.SetWeather,
        "set_night_event" => ModScriptActionType.SetNightEvent,
        _ => throw new InvalidDataException($"Mod '{modId}' declares unknown script action '{raw}' in '{sourcePath}'."),
    };

    private sealed record CompiledRule(
        string ModId,
        ModScriptEventKind Event,
        string Command,
        string Description,
        string RequiredPermission,
        ModScriptCondition? Condition,
        CompiledAction[] Actions);

    private readonly record struct CompiledAction(
        ModScriptActionType Type,
        string Text,
        string Target,
        int Count,
        int Amount,
        float DurationSeconds,
        int Level);
}
