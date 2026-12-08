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
        List<ScriptCommandDefinition> commands = [];
        HashSet<string> seenCmds = new(StringComparer.OrdinalIgnoreCase);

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

                cmdList.Add(r);
                if (seenCmds.Add(r.Command))
                {
                    commands.Add(new ScriptCommandDefinition(
                        r.ModId,
                        r.Command,
                        string.IsNullOrWhiteSpace(r.Description) ? $"/{r.Command}" : r.Description,
                        r.RequiredPermission));
                }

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

        _commands = [.. commands];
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
                string json = File.ReadAllText(path);
                ScriptCompiler.ParseAndCompile(mod.Manifest.Id, json, path, compiled);
            }
        }

        return compiled.Count == 0 ? s_empty : new ScriptRuntime(compiled);
    }

    /// <summary>Compiles script documents directly from memory without filesystem I/O (testing / embedded pipelines).</summary>
    public static ScriptRuntime LoadFromDocuments(
        IReadOnlyList<(string ModId, ScriptDocument Document, string SourceName)> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        if (documents.Count == 0)
        {
            return s_empty;
        }

        List<CompiledScriptRule> compiled = [];
        for (int i = 0; i < documents.Count; i++)
        {
            (string modId, ScriptDocument doc, string sourceName) = documents[i];
            ScriptCompiler.CompileDocument(modId, doc, sourceName, compiled);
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

    /// <summary>Executes matching <c>on_command</c> rules for <paramref name="commandName"/>.</summary>
    public bool TryExecuteCommand(
        string commandName,
        in ScriptEvent args,
        IScriptContext context,
        ref DeterministicRandom rng,
        out int stepsExecuted)
    {
        ArgumentNullException.ThrowIfNull(context);
        stepsExecuted = 0;
        if (string.IsNullOrWhiteSpace(commandName) || !_byCommand.TryGetValue(commandName.Trim(), out CompiledScriptRule[]? rules))
        {
            return false;
        }

        stepsExecuted = ExecuteRules(rules, in args, context, ref rng);
        return true;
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
