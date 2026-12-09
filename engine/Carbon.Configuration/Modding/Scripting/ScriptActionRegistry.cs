// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>
/// Maps mod script action type names to their <see cref="ScriptActionKind"/> and stateless executor strategy
/// (ADR-069).
/// </summary>
internal static class ScriptActionRegistry
{
    private static readonly FrozenDictionary<string, ActionEntry> s_entries = BuildRegistry();

    public static bool TryResolve(string rawType, out ScriptActionKind actionType, [NotNullWhen(true)] out IScriptActionExecutor? executor)
    {
        if (!string.IsNullOrWhiteSpace(rawType) && s_entries.TryGetValue(rawType.Trim(), out ActionEntry entry))
        {
            actionType = entry.Type;
            executor = entry.Executor;
            return true;
        }

        actionType = default;
        executor = null;
        return false;
    }

    private static FrozenDictionary<string, ActionEntry> BuildRegistry()
    {
        Dictionary<string, ActionEntry> map = new(9, StringComparer.OrdinalIgnoreCase)
        {
            ["announce"] = new(ScriptActionKind.Announce, new AnnounceExecutor()),
            ["reply"] = new(ScriptActionKind.Reply, new ReplyExecutor()),
            ["grant_item"] = new(ScriptActionKind.GrantItem, new GrantItemExecutor()),
            ["grant_gold"] = new(ScriptActionKind.GrantGold, new GrantGoldExecutor()),
            ["grant_xp"] = new(ScriptActionKind.GrantXp, new GrantXpExecutor()),
            ["apply_effect"] = new(ScriptActionKind.ApplyEffect, new ApplyEffectExecutor()),
            ["summon_monster"] = new(ScriptActionKind.SummonMonster, new SummonMonsterExecutor()),
            ["set_weather"] = new(ScriptActionKind.SetWeather, new SetWeatherExecutor()),
            ["set_night_event"] = new(ScriptActionKind.SetNightEvent, new SetNightEventExecutor()),
        };

        return map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private readonly record struct ActionEntry(ScriptActionKind Type, IScriptActionExecutor Executor);

    private sealed class AnnounceExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context) =>
            context.Announce(args.WorldId, action.FormatText(in args));
    }

    private sealed class ReplyExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.Reply(args.PlayerConnectionId, action.FormatText(in args));
            }
        }
    }

    private sealed class GrantItemExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.GrantItem(args.PlayerConnectionId, action.Target, action.Count);
            }
        }
    }

    private sealed class GrantGoldExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.GrantGold(args.PlayerConnectionId, action.Amount);
            }
        }
    }

    private sealed class GrantXpExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.GrantXp(args.PlayerConnectionId, action.Amount);
            }
        }
    }

    private sealed class ApplyEffectExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.ApplyEffect(args.PlayerConnectionId, action.Target, action.DurationSeconds, action.Level);
            }
        }
    }

    private sealed class SummonMonsterExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context) =>
            context.SummonMonster(args.WorldId, args.PlayerConnectionId, action.Target, action.Count);
    }

    private sealed class SetWeatherExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context) =>
            context.SetWeather(args.WorldId, action.Target);
    }

    private sealed class SetNightEventExecutor : IScriptActionExecutor
    {
        public void Execute(in CompiledScriptAction action, in ScriptEvent args, IScriptContext context) =>
            context.SetNightEvent(args.WorldId, action.Target);
    }
}
