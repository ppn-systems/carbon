// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Maps mod script action type names to their <see cref="ModScriptActionType"/> and stateless executor strategy
/// (ADR-069).
/// </summary>
internal static class ModScriptActionRegistry
{
    private static readonly FrozenDictionary<string, ActionEntry> s_entries = BuildRegistry();

    public static bool TryResolve(string rawType, out ModScriptActionType actionType, [NotNullWhen(true)] out IModScriptActionExecutor? executor)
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
            ["announce"] = new(ModScriptActionType.Announce, new AnnounceExecutor()),
            ["reply"] = new(ModScriptActionType.Reply, new ReplyExecutor()),
            ["grant_item"] = new(ModScriptActionType.GrantItem, new GrantItemExecutor()),
            ["grant_gold"] = new(ModScriptActionType.GrantGold, new GrantGoldExecutor()),
            ["grant_xp"] = new(ModScriptActionType.GrantXp, new GrantXpExecutor()),
            ["apply_effect"] = new(ModScriptActionType.ApplyEffect, new ApplyEffectExecutor()),
            ["summon_monster"] = new(ModScriptActionType.SummonMonster, new SummonMonsterExecutor()),
            ["set_weather"] = new(ModScriptActionType.SetWeather, new SetWeatherExecutor()),
            ["set_night_event"] = new(ModScriptActionType.SetNightEvent, new SetNightEventExecutor()),
        };

        return map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private readonly record struct ActionEntry(ModScriptActionType Type, IModScriptActionExecutor Executor);

    private sealed class AnnounceExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context) =>
            context.Announce(args.WorldId, action.FormatText(in args));
    }

    private sealed class ReplyExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.Reply(args.PlayerConnectionId, action.FormatText(in args));
            }
        }
    }

    private sealed class GrantItemExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.GrantItem(args.PlayerConnectionId, action.Target, action.Count);
            }
        }
    }

    private sealed class GrantGoldExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.GrantGold(args.PlayerConnectionId, action.Amount);
            }
        }
    }

    private sealed class GrantXpExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.GrantXp(args.PlayerConnectionId, action.Amount);
            }
        }
    }

    private sealed class ApplyEffectExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context)
        {
            if (args.PlayerConnectionId != 0UL)
            {
                context.ApplyEffect(args.PlayerConnectionId, action.Target, action.DurationSeconds, action.Level);
            }
        }
    }

    private sealed class SummonMonsterExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context) =>
            context.SummonMonster(args.WorldId, args.PlayerConnectionId, action.Target, action.Count);
    }

    private sealed class SetWeatherExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context) =>
            context.SetWeather(args.WorldId, action.Target);
    }

    private sealed class SetNightEventExecutor : IModScriptActionExecutor
    {
        public void Execute(in CompiledModScriptAction action, in ModScriptEventData args, IModScriptContext context) =>
            context.SetNightEvent(args.WorldId, action.Target);
    }
}
