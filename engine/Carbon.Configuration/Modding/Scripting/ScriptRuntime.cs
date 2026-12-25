// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Primitives.Random;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Sandboxed, AOT-safe runtime evaluating declarative <c>.script.json</c> mod rules with deterministic RNG and
/// strict per-event action step budgets (ADR-069).
/// </summary>
public sealed class ScriptRuntime : IScriptRuntime
{
    /// <summary>Maximum action steps executed per single event trigger to guarantee bounded server tick execution.</summary>
    public const int MaxStepsPerEvent = 64;

    private static readonly int s_eventKindCount = Enum.GetValues<ScriptEventKind>().Length;
    private static readonly ScriptRuntime s_empty = new([]);

    private readonly CompiledScriptRule[][] _byEvent;
    private readonly FrozenDictionary<string, CompiledScriptRule[]> _byCommand;
    private readonly ScriptCommandDefinition[] _commands;
    private readonly int _ruleCount;

    private ScriptRuntime(List<CompiledScriptRule> rules)
    {
        List<CompiledScriptRule>[] eventBuckets = new List<CompiledScriptRule>[s_eventKindCount];
        Dictionary<string, List<CompiledScriptRule>> commandBuckets = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < rules.Count; i++)
        {
            CompiledScriptRule r = rules[i];
            if (r.Event == ScriptEventKind.OnCommand)
            {
                if (!commandBuckets.TryGetValue(r.Command, out List<CompiledScriptRule>? cmdList))
                {
                    cmdList = [];
                    commandBuckets[r.Command] = cmdList;
                }
                else
                {
                    RequireSameMod(cmdList[0], r);
                }

                cmdList.Add(r);
                continue;
            }

            int idx = (int)r.Event;
            eventBuckets[idx] ??= [];
            eventBuckets[idx].Add(r);
        }

        _byEvent = new CompiledScriptRule[s_eventKindCount][];
        for (int i = 0; i < s_eventKindCount; i++)
        {
            _byEvent[i] = eventBuckets[i] is { Count: > 0 } bucket ? [.. bucket] : [];
        }

        if (commandBuckets.Count == 0)
        {
            _byCommand = FrozenDictionary<string, CompiledScriptRule[]>.Empty;
        }
        else
        {
            Dictionary<string, CompiledScriptRule[]> frozenCommands = new(commandBuckets.Count, StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<CompiledScriptRule>> kvp in commandBuckets)
            {
                frozenCommands[kvp.Key] = [.. kvp.Value];
            }

            _byCommand = frozenCommands.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        }

        _commands = new ScriptCommandDefinition[commandBuckets.Count];
        int described = 0;
        foreach (List<CompiledScriptRule> bucket in commandBuckets.Values)
        {
            _commands[described++] = Describe(bucket);
        }

        _ruleCount = rules.Count;
    }

    /// <summary>Gets an empty runtime with zero rules.</summary>
    public static ScriptRuntime Empty => s_empty;

    /// <summary>Gets total compiled rules across all mods.</summary>
    public int RuleCount => _ruleCount;

    /// <summary>Gets slash commands declared by loaded mods.</summary>
    public IReadOnlyList<ScriptCommandDefinition> RegisteredCommands => _commands;

    /// <summary>Loads and validates all <c>scripts/*.script.json</c> files from <paramref name="mods"/>.</summary>
    public static ScriptRuntime LoadFromMods(IReadOnlyList<ModPack> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        if (mods.Count == 0)
        {
            return s_empty;
        }

        List<CompiledScriptRule> compiled = [];
        for (int m = 0; m < mods.Count; m++)
        {
            ModPack mod = mods[m];
            for (int s = 0; s < mod.ScriptFiles.Count; s++)
            {
                string path = mod.ScriptFiles[s];
                try
                {
                    ScriptCompiler.ParseAndCompile(mod.Manifest.Id, File.ReadAllText(path), path, compiled);
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
                {
                    throw RefusedConfigFile.Because($"{mod.Manifest.Id}/scripts/{Path.GetFileName(path)}", ex.Message, ex);
                }
            }
        }

        return compiled.Count == 0 ? s_empty : new ScriptRuntime(compiled);
    }

    /// <summary>Executes all matching non-command rules for <paramref name="eventKind"/> up to <see cref="MaxStepsPerEvent"/>.</summary>
    public int ExecuteEvent(
        ScriptEventKind eventKind,
        in ScriptEvent args,
        IScriptContext context,
        ref DeterministicRandom rng)
    {
        ArgumentNullException.ThrowIfNull(context);
        int idx = (int)eventKind;
        if ((uint)idx >= (uint)_byEvent.Length)
        {
            return 0;
        }

        CompiledScriptRule[] rules = _byEvent[idx];
        return rules.Length == 0 ? 0 : ExecuteRules(rules, in args, context, ref rng);
    }

    /// <inheritdoc/>
    public ScriptCommandStatus ExecuteCommand(
        string commandName,
        in ScriptEvent args,
        IScriptContext context,
        ref DeterministicRandom rng,
        Func<string, bool> mayRun)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(mayRun);
        if (string.IsNullOrWhiteSpace(commandName) || !_byCommand.TryGetValue(commandName.Trim(), out CompiledScriptRule[]? rules))
        {
            return ScriptCommandStatus.Unknown;
        }

        CompiledScriptRule[] allowed = Array.FindAll(rules, rule => mayRun(rule.RequiredPermission));
        if (allowed.Length == 0)
        {
            return ScriptCommandStatus.Refused;
        }

        _ = ExecuteRules(allowed, in args, context, ref rng);
        return ScriptCommandStatus.Ran;
    }

    // A command belongs to one mod: otherwise one mod's free rule would open the way to another's.
    private static void RequireSameMod(CompiledScriptRule first, CompiledScriptRule next)
    {
        if (!string.Equals(first.ModId, next.ModId, StringComparison.Ordinal))
        {
            throw RefusedConfigFile.Because(
                $"{next.ModId}/scripts/{Path.GetFileName(next.Source)}",
                $"Command '/{next.Command}' is declared by mod '{first.ModId}' and mod '{next.ModId}'; a command belongs to one mod.");
        }
    }

    private static ScriptCommandDefinition Describe(List<CompiledScriptRule> rules)
    {
        CompiledScriptRule first = rules[0];
        string description = rules.Find(static r => !string.IsNullOrWhiteSpace(r.Description))?.Description ?? $"/{first.Command}";
        List<string> permissions = [];
        foreach (CompiledScriptRule rule in rules)
        {
            if (!permissions.Contains(rule.RequiredPermission))
            {
                permissions.Add(rule.RequiredPermission);
            }
        }

        return new ScriptCommandDefinition(first.ModId, first.Command, description, [.. permissions]);
    }

    private static int ExecuteRules(
        CompiledScriptRule[] rules,
        in ScriptEvent args,
        IScriptContext context,
        ref DeterministicRandom rng)
    {
        int steps = 0;
        for (int i = 0; i < rules.Length && steps < MaxStepsPerEvent; i++)
        {
            CompiledScriptRule rule = rules[i];
            if (rule.HasCondition && !rule.Condition.Evaluate(in args, ref rng))
            {
                continue;
            }

            CompiledScriptAction[] actions = rule.Actions;
            for (int a = 0; a < actions.Length && steps < MaxStepsPerEvent; a++)
            {
                actions[a].Executor.Execute(in actions[a], in args, context);
                steps++;
            }
        }

        return steps;
    }
}
