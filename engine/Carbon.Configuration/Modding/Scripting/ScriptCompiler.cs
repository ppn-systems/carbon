// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Filesystem-free compiler converting declarative <see cref="ScriptDocument"/> JSON payloads into validated
/// compiled script rules ready for <see cref="ScriptRuntime"/> (ADR-069).
/// </summary>
public static class ScriptCompiler
{
    private static readonly FrozenDictionary<string, ScriptEventKind> s_eventKinds =
        new Dictionary<string, ScriptEventKind>(6, StringComparer.OrdinalIgnoreCase)
        {
            ["on_world_start"] = ScriptEventKind.OnWorldStart,
            ["on_player_join"] = ScriptEventKind.OnPlayerJoin,
            ["on_command"] = ScriptEventKind.OnCommand,
            ["on_monster_killed"] = ScriptEventKind.OnMonsterKilled,
            ["on_night_start"] = ScriptEventKind.OnNightStart,
            ["on_blood_moon_start"] = ScriptEventKind.OnBloodMoonStart,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Parses raw JSON text from <paramref name="sourceName"/> and compiles its rules into <paramref name="destination"/>.</summary>
    internal static void ParseAndCompile(
        string modId,
        string json,
        string sourceName,
        List<CompiledScriptRule> destination)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modId);
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(destination);

        ScriptDocument doc;
        try
        {
            doc = JsonSerializer.Deserialize(json, ModdingJsonContext.Default.ScriptDocument)
                ?? throw new InvalidDataException($"Script '{sourceName}' deserialized to null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Mod '{modId}' has malformed script '{sourceName}': {ex.Message}", ex);
        }

        CompileDocument(modId, doc, sourceName, destination);
    }

    internal static void CompileDocument(
        string modId,
        ScriptDocument document,
        string sourceName,
        List<CompiledScriptRule> destination)
    {
        ArgumentNullException.ThrowIfNull(document);
        for (int i = 0; i < document.Rules.Count; i++)
        {
            ScriptRule rule = document.Rules[i]
                ?? throw new InvalidDataException($"Mod '{modId}' declares a null rule at rules[{i}] in '{sourceName}'.");
            destination.Add(CompileRule(modId, rule, sourceName));
        }
    }

    private static CompiledScriptRule CompileRule(string modId, ScriptRule raw, string sourceName)
    {
        if (string.IsNullOrWhiteSpace(raw.Event) || !s_eventKinds.TryGetValue(raw.Event.Trim(), out ScriptEventKind eventKind))
        {
            throw new InvalidDataException($"Mod '{modId}' declares unknown script event '{raw.Event}' in '{sourceName}'.");
        }

        string command = raw.Command.Trim().TrimStart('/');
        if (eventKind == ScriptEventKind.OnCommand && string.IsNullOrWhiteSpace(command))
        {
            throw new InvalidDataException($"Mod '{modId}' rule '{raw.Id}' in '{sourceName}' has event 'on_command' without a command name.");
        }

        CompiledScriptAction[] actions = new CompiledScriptAction[raw.Actions.Count];
        for (int i = 0; i < raw.Actions.Count; i++)
        {
            ScriptAction a = raw.Actions[i]
                ?? throw new InvalidDataException($"Mod '{modId}' declares a null action at actions[{i}] in '{sourceName}'.");
            if (!ScriptActionRegistry.TryResolve(a.Type, out ScriptActionKind actionType, out IScriptActionExecutor? executor))
            {
                throw new InvalidDataException($"Mod '{modId}' declares unknown script action '{a.Type}' in '{sourceName}'.");
            }

            string text = a.Text;
            string target = a.Target;
            int count = actionType == ScriptActionKind.SummonMonster
                ? Math.Clamp(a.Count, 1, 20)
                : Math.Max(1, a.Count);
            float duration = float.IsFinite(a.DurationSeconds) ? MathF.Max(0.5f, a.DurationSeconds) : 10f;
            int level = Math.Max(1, a.Level);

            actions[i] = new CompiledScriptAction(
                actionType,
                executor,
                text,
                HasPlaceholders: text.Contains('{', StringComparison.Ordinal),
                target,
                count,
                a.Amount,
                duration,
                level);
        }

        bool hasCondition = raw.Condition is not null;
        CompiledScriptCondition condition = hasCondition
            ? CompiledScriptCondition.Compile(raw.Condition!)
            : default;

        return new CompiledScriptRule(
            modId,
            eventKind,
            command,
            raw.Description,
            raw.RequiredPermission,
            hasCondition,
            condition,
            actions,
            sourceName);
    }
}
