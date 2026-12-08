// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Filesystem-free compiler converting declarative <see cref="ModScriptDocument"/> JSON payloads into validated
/// compiled script rules ready for <see cref="ModScriptRuntime"/> (ADR-069).
/// </summary>
public static class ModScriptCompiler
{
    private static readonly FrozenDictionary<string, ModScriptEventKind> s_eventKinds =
        new Dictionary<string, ModScriptEventKind>(6, StringComparer.OrdinalIgnoreCase)
        {
            ["on_world_start"] = ModScriptEventKind.OnWorldStart,
            ["on_player_join"] = ModScriptEventKind.OnPlayerJoin,
            ["on_command"] = ModScriptEventKind.OnCommand,
            ["on_monster_killed"] = ModScriptEventKind.OnMonsterKilled,
            ["on_night_start"] = ModScriptEventKind.OnNightStart,
            ["on_blood_moon_start"] = ModScriptEventKind.OnBloodMoonStart,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Parses raw JSON text from <paramref name="sourceName"/> and compiles its rules into <paramref name="destination"/>.</summary>
    internal static void ParseAndCompile(
        string modId,
        string json,
        string sourceName,
        List<CompiledModScriptRule> destination)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modId);
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(destination);

        ModScriptDocument doc;
        try
        {
            doc = JsonSerializer.Deserialize(json, ModdingJsonContext.Default.ModScriptDocument)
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
        ModScriptDocument document,
        string sourceName,
        List<CompiledModScriptRule> destination)
    {
        ArgumentNullException.ThrowIfNull(document);
        for (int i = 0; i < document.Rules.Count; i++)
        {
            destination.Add(CompileRule(modId, document.Rules[i], sourceName));
        }
    }

    private static CompiledModScriptRule CompileRule(string modId, ModScriptRule raw, string sourceName)
    {
        if (string.IsNullOrWhiteSpace(raw.Event) || !s_eventKinds.TryGetValue(raw.Event.Trim(), out ModScriptEventKind eventKind))
        {
            throw new InvalidDataException($"Mod '{modId}' declares unknown script event '{raw.Event}' in '{sourceName}'.");
        }

        string command = (raw.Command ?? string.Empty).Trim().TrimStart('/');
        if (eventKind == ModScriptEventKind.OnCommand && string.IsNullOrWhiteSpace(command))
        {
            throw new InvalidDataException($"Mod '{modId}' rule '{raw.Id}' in '{sourceName}' has event 'on_command' without a command name.");
        }

        CompiledModScriptAction[] actions = new CompiledModScriptAction[raw.Actions.Count];
        for (int i = 0; i < raw.Actions.Count; i++)
        {
            ModScriptAction a = raw.Actions[i];
            if (!ModScriptActionRegistry.TryResolve(a.Type, out ModScriptActionType actionType, out IModScriptActionExecutor? executor))
            {
                throw new InvalidDataException($"Mod '{modId}' declares unknown script action '{a.Type}' in '{sourceName}'.");
            }

            string text = a.Text ?? string.Empty;
            string target = a.Target ?? string.Empty;
            int count = actionType == ModScriptActionType.SummonMonster
                ? Math.Clamp(a.Count, 1, 20)
                : Math.Max(1, a.Count);
            float duration = float.IsFinite(a.DurationSeconds) ? MathF.Max(0.5f, a.DurationSeconds) : 10f;
            int level = Math.Max(1, a.Level);

            actions[i] = new CompiledModScriptAction(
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
        CompiledModScriptCondition condition = hasCondition
            ? CompiledModScriptCondition.Compile(raw.Condition!)
            : default;

        return new CompiledModScriptRule(
            modId,
            eventKind,
            command,
            raw.Description ?? string.Empty,
            raw.RequiredPermission ?? string.Empty,
            hasCondition,
            condition,
            actions);
    }
}
