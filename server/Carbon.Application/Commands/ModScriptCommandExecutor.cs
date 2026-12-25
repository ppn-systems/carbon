// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Commands;
using Carbon.Application.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Maps.Generators;
using Carbon.Primitives.Random;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.Commands;

/// <summary>
/// Executes mod-registered <c>on_command</c> rules against the caller's live world, character level, and time phase,
/// converting <see cref="IScriptMessagingPort.Reply"/> outputs into <see cref="CommandOutcome"/> lines (ADR-069).
/// </summary>
public sealed class ModScriptCommandExecutor
{
    private readonly IScriptRuntime _runtime;
    private readonly IScriptContext _context;
    private readonly ModScriptRolls _rolls;
    private readonly IWorldAdminService? _world;
    private readonly IOnlinePlayerRoster? _roster;
    private readonly ushort _tickRate;

    /// <summary>Initializes a new instance of the <see cref="ModScriptCommandExecutor"/> class.</summary>
    public ModScriptCommandExecutor(
        IScriptRuntime runtime,
        IScriptContext context,
        ModScriptRolls rolls,
        IWorldAdminService? world,
        IOnlinePlayerRoster? roster = null,
        ushort tickRate = 30)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _rolls = rolls ?? throw new ArgumentNullException(nameof(rolls));
        _world = world;
        _roster = roster;
        _tickRate = tickRate > 0 ? tickRate : (ushort)30;
    }

    /// <summary>Runs <paramref name="commandName"/> on behalf of <paramref name="invocation"/>.</summary>
    public CommandOutcome Execute(string commandName, CommandInvocation invocation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandName);
        ArgumentNullException.ThrowIfNull(invocation);

        string worldId = string.Empty;
        int playerLevel = 1;
        bool isNight = false;
        bool isBloodMoon = false;
        ulong tick = 1UL;

        if (_world is not null)
        {
            if (_world.TryGetPlayerContext(invocation.Caller.ConnectionId, out string activeWorldId, out int liveLevel))
            {
                worldId = activeWorldId;
                playerLevel = liveLevel;
            }
            else if (_world.WorldIds.Count > 0)
            {
                worldId = _world.WorldIds[0];
            }

            WorldEnvironmentSnapshot env = _world.GetEnvironmentSnapshot(string.IsNullOrWhiteSpace(worldId) ? null : worldId);
            tick = env.ServerTick;
            float hour = WorldProgression.ComputeTimeOfDayHours(env.ServerTick, env.TimeOffsetTicks, env.IsTimeFrozen, env.FrozenHour, _tickRate);
            isNight = WorldProgression.IsNightHour(hour);
            isBloodMoon = env.ActiveNightEvent == NightEventKind.BloodMoon && env.NightEventPhase == NightEventPhase.Active;
        }

        string playerName = invocation.Caller.CharacterName;
        if (_roster is not null &&
            !invocation.Caller.IsConsole &&
            _roster.TryGetCharacterName(invocation.Caller.ConnectionId, out string liveName) &&
            !string.IsNullOrWhiteSpace(liveName))
        {
            playerName = liveName;
        }

        ScriptEvent data = new(
            WorldId: worldId,
            IsNight: isNight,
            IsBloodMoon: isBloodMoon,
            PlayerConnectionId: invocation.Caller.ConnectionId,
            PlayerName: playerName,
            PlayerLevel: playerLevel,
            CommandName: commandName,
            CommandArgs: invocation.Args);

        ReplyInterceptingContext capture = new(_context, invocation.Caller.ConnectionId);
        DeterministicRandom rng = ModScriptRolls.CreateRandom(_rolls.KeyAt(tick), tick, invocation.Caller.ConnectionId, _rolls.NextDraw());
        ScriptCommandStatus status = _runtime.ExecuteCommand(
            commandName,
            in data,
            capture,
            ref rng,
            required => invocation.Caller.HasPermission(ModScriptSlashCommand.PermissionNodeOf(required)));
        if (status == ScriptCommandStatus.Unknown)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.UnknownCommand, commandName);
        }

        if (status == ScriptCommandStatus.Refused)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, commandName);
        }

        if (capture.Replies.Count == 0)
        {
            return CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, $"/{commandName} executed.");
        }

        CommandOutcome primary = CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, capture.Replies[0]);
        if (capture.Replies.Count == 1)
        {
            return primary;
        }

        List<CommandOutcome> extras = new(capture.Replies.Count - 1);
        for (int i = 1; i < capture.Replies.Count; i++)
        {
            extras.Add(CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, capture.Replies[i]));
        }

        return primary.WithAdditionalLines(extras);
    }

    private sealed class ReplyInterceptingContext(IScriptContext inner, ulong callerConnectionId) : IScriptContext
    {
        public List<string> Replies { get; } = [];

        public void Announce(string worldId, string message) => inner.Announce(worldId, message);

        public void Reply(ulong playerConnectionId, string message)
        {
            if (playerConnectionId == callerConnectionId || callerConnectionId == 0UL)
            {
                this.Replies.Add(message);
                return;
            }

            inner.Reply(playerConnectionId, message);
        }

        public void GrantItem(ulong playerConnectionId, string itemCode, int count) => inner.GrantItem(playerConnectionId, itemCode, count);

        public void GrantGold(ulong playerConnectionId, int amount) => inner.GrantGold(playerConnectionId, amount);

        public void GrantXp(ulong playerConnectionId, int amount) => inner.GrantXp(playerConnectionId, amount);

        public void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level) => inner.ApplyEffect(playerConnectionId, effectKey, durationSeconds, level);

        public void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count) => inner.SummonMonster(worldId, nearConnectionId, monsterId, count);

        public void SetWeather(string worldId, string weather) => inner.SetWeather(worldId, weather);

        public void SetNightEvent(string worldId, string eventName) => inner.SetNightEvent(worldId, eventName);
    }
}
