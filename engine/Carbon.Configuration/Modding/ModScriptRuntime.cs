// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Primitives.Random;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Sandboxed, AOT-safe runtime evaluating declarative <c>.script.json</c> mod rules with deterministic RNG and
/// strict per-event action step budgets (ADR-069).
/// </summary>
public sealed class ModScriptRuntime : IModScriptRuntime
{
    /// <summary>Maximum action steps executed per single event trigger to guarantee bounded server tick execution.</summary>
    public const int MaxStepsPerEvent = 64;

    private static readonly int s_eventKindCount = Enum.GetValues<ModScriptEventKind>().Length;
    private static readonly ModScriptRuntime s_empty = new([]);

    private readonly CompiledModScriptRule[][] _byEvent;
    private readonly FrozenDictionary<string, CompiledModScriptRule[]> _byCommand;
    private readonly ModScriptCommandRegistration[] _commands;
    private readonly int _ruleCount;

    private ModScriptRuntime(List<CompiledModScriptRule> rules)
    {
        List<CompiledModScriptRule>[] eventBuckets = new List<CompiledModScriptRule>[s_eventKindCount];
        Dictionary<string, List<CompiledModScriptRule>> commandBuckets = new(StringComparer.OrdinalIgnoreCase);
        List<ModScriptCommandRegistration> commands = [];
        HashSet<string> seenCmds = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < rules.Count; i++)
        {
            CompiledModScriptRule r = rules[i];
            if (r.Event == ModScriptEventKind.OnCommand)
            {
                if (!commandBuckets.TryGetValue(r.Command, out List<CompiledModScriptRule>? cmdList))
                {
                    cmdList = [];
                    commandBuckets[r.Command] = cmdList;
                }

                cmdList.Add(r);
                if (seenCmds.Add(r.Command))
                {
                    commands.Add(new ModScriptCommandRegistration(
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

        _byEvent = new CompiledModScriptRule[s_eventKindCount][];
        for (int i = 0; i < s_eventKindCount; i++)
        {
            _byEvent[i] = eventBuckets[i] is { Count: > 0 } bucket ? [.. bucket] : [];
        }

        if (commandBuckets.Count == 0)
        {
            _byCommand = FrozenDictionary<string, CompiledModScriptRule[]>.Empty;
        }
        else
        {
            Dictionary<string, CompiledModScriptRule[]> frozenCommands = new(commandBuckets.Count, StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<CompiledModScriptRule>> kvp in commandBuckets)
            {
                frozenCommands[kvp.Key] = [.. kvp.Value];
            }

            _byCommand = frozenCommands.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        }

        _commands = [.. commands];
        _ruleCount = rules.Count;
    }

    /// <summary>Gets an empty runtime with zero rules.</summary>
    public static ModScriptRuntime Empty => s_empty;

    /// <summary>Gets total compiled rules across all mods.</summary>
    public int RuleCount => _ruleCount;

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

        List<CompiledModScriptRule> compiled = [];
        for (int m = 0; m < mods.Count; m++)
        {
            ModPackEntry mod = mods[m];
            for (int s = 0; s < mod.ScriptFiles.Count; s++)
            {
                string path = mod.ScriptFiles[s];
                string json = File.ReadAllText(path);
                ModScriptCompiler.ParseAndCompile(mod.Manifest.Id, json, path, compiled);
            }
        }

        return compiled.Count == 0 ? s_empty : new ModScriptRuntime(compiled);
    }

    /// <summary>Compiles script documents directly from memory without filesystem I/O (testing / embedded pipelines).</summary>
    public static ModScriptRuntime LoadFromDocuments(
        IReadOnlyList<(string ModId, ModScriptDocument Document, string SourceName)> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        if (documents.Count == 0)
        {
            return s_empty;
        }

        List<CompiledModScriptRule> compiled = [];
        for (int i = 0; i < documents.Count; i++)
        {
            (string modId, ModScriptDocument doc, string sourceName) = documents[i];
            ModScriptCompiler.CompileDocument(modId, doc, sourceName, compiled);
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
        int idx = (int)eventKind;
        if ((uint)idx >= (uint)_byEvent.Length)
        {
            return 0;
        }

        CompiledModScriptRule[] rules = _byEvent[idx];
        return rules.Length == 0 ? 0 : ExecuteRules(rules, in args, context, ref rng);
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
        if (string.IsNullOrWhiteSpace(commandName) || !_byCommand.TryGetValue(commandName.Trim(), out CompiledModScriptRule[]? rules))
        {
            return false;
        }

        stepsExecuted = ExecuteRules(rules, in args, context, ref rng);
        return true;
    }

    private static int ExecuteRules(
        CompiledModScriptRule[] rules,
        in ModScriptEventData args,
        IModScriptContext context,
        ref DeterministicRandom rng)
    {
        int steps = 0;
        for (int i = 0; i < rules.Length && steps < MaxStepsPerEvent; i++)
        {
            CompiledModScriptRule rule = rules[i];
            if (rule.HasCondition && !rule.Condition.Evaluate(in args, ref rng))
            {
                continue;
            }

            CompiledModScriptAction[] actions = rule.Actions;
            for (int a = 0; a < actions.Length && steps < MaxStepsPerEvent; a++)
            {
                actions[a].Executor.Execute(in actions[a], in args, context);
                steps++;
            }
        }

        return steps;
    }
}
