// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Configuration.Modding;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Maps.Generators;
using Carbon.Primitives.Random;

namespace Carbon.Application.Commands.Handlers;

/// <summary>
/// Built-in <c>/mods</c> inspection command and dynamic slash commands registered by active <see cref="ModScriptRuntime"/> packs (ADR-069).
/// </summary>
public sealed class ModCommands
{
    private readonly Func<IReadOnlyList<ModPackEntry>>? _getLoadedMods;
    private readonly ModScriptRuntime? _modScripts;
    private readonly IModScriptContext? _modScriptContext;
    private readonly IWorldAdminService? _world;
    private readonly IOnlinePlayerRoster? _roster;
    private readonly ushort _tickRate;

    /// <summary>Initializes a new instance of the <see cref="ModCommands"/> class.</summary>
    public ModCommands(
        Func<IReadOnlyList<ModPackEntry>>? getLoadedMods,
        ModScriptRuntime? modScripts,
        IModScriptContext? modScriptContext,
        IWorldAdminService? world,
        IOnlinePlayerRoster? roster = null,
        ushort tickRate = 30)
    {
        _getLoadedMods = getLoadedMods;
        _modScripts = modScripts;
        _modScriptContext = modScriptContext;
        _world = world;
        _roster = roster;
        _tickRate = tickRate > 0 ? tickRate : (ushort)30;
    }

    /// <summary>
    /// Creates <c>/mods</c> and non-colliding <c>on_command</c> descriptors declared by community mod scripts.
    /// Built-in commands listed in <paramref name="reservedNames"/> are never shadowed by mods.
    /// </summary>
    public List<ISlashCommand> CreateCommands(ISet<string>? reservedNames = null)
    {
        List<ISlashCommand> list =
        [
            new DelegateSlashCommand(new CommandDescriptor("mods", [], "/mods", CommandPermissions.Mods), this.ExecuteModsListAsync),
        ];

        HashSet<string> claimed = reservedNames is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(reservedNames, StringComparer.OrdinalIgnoreCase);
        _ = claimed.Add("mods");

        if (_modScripts is not null && _modScriptContext is not null)
        {
            IReadOnlyList<ModScriptCommandRegistration> regs = _modScripts.RegisteredCommands;
            for (int i = 0; i < regs.Count; i++)
            {
                ModScriptCommandRegistration reg = regs[i];
                if (string.IsNullOrWhiteSpace(reg.Command) || !claimed.Add(reg.Command))
                {
                    continue;
                }

                string permission = string.IsNullOrWhiteSpace(reg.RequiredPermission)
                    ? CommandPermissions.Mods
                    : reg.RequiredPermission;
                CommandDescriptor desc = new(reg.Command, [], reg.Description, permission);
                string commandName = reg.Command;
                list.Add(new DelegateSlashCommand(desc, (inv, ct) => this.ExecuteScriptCommandAsync(commandName, inv, ct)));
            }
        }

        return list;
    }

    private Task<CommandOutcome> ExecuteModsListAsync(CommandInvocation invocation, CancellationToken ct)
    {
        _ = ct;
        _ = invocation;
        IReadOnlyList<ModPackEntry> mods = _getLoadedMods?.Invoke() ?? [];
        if (mods.Count == 0)
        {
            return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.ModList, "0", string.Empty));
        }

        string[] formatted = new string[mods.Count];
        for (int i = 0; i < mods.Count; i++)
        {
            ModManifest m = mods[i].Manifest;
            formatted[i] = $"{m.Id}@{m.Version}";
        }

        return Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.ModList,
            mods.Count.ToString(CultureInfo.InvariantCulture),
            string.Join(", ", formatted)));
    }

    private Task<CommandOutcome> ExecuteScriptCommandAsync(string commandName, CommandInvocation invocation, CancellationToken ct)
    {
        _ = ct;
        if (_modScripts is null || _modScriptContext is null)
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.UnknownCommand, commandName));
        }

        string worldId = string.Empty;
        bool isNight = false;
        bool isBloodMoon = false;
        ulong tick = 1UL;
        if (_world is not null)
        {
            WorldEnvironmentSnapshot env = _world.GetEnvironmentSnapshot();
            tick = env.ServerTick;
            float hour = WorldProgression.ComputeTimeOfDayHours(env.ServerTick, env.TimeOffsetTicks, env.IsTimeFrozen, env.FrozenHour, _tickRate);
            isNight = hour is >= 19f or < 5f;
            isBloodMoon = env.ActiveNightEvent == NightEventKind.BloodMoon && env.NightEventPhase == NightEventPhase.Active;
            IReadOnlyList<string> worldIds = _world.WorldIds;
            if (worldIds.Count > 0)
            {
                worldId = worldIds[0];
            }
        }

        string playerName = invocation.Caller.CharacterName;
        if (_roster is not null &&
            !invocation.Caller.IsConsole &&
            _roster.TryGetCharacterName(invocation.Caller.ConnectionId, out string liveName) &&
            !string.IsNullOrWhiteSpace(liveName))
        {
            playerName = liveName;
        }

        ModScriptEventData data = new(
            WorldId: worldId,
            IsNight: isNight,
            IsBloodMoon: isBloodMoon,
            PlayerConnectionId: invocation.Caller.ConnectionId,
            PlayerName: playerName,
            PlayerLevel: 1,
            CommandName: commandName,
            CommandArgs: invocation.Args);

        ReplyCapturingContext capture = new(_modScriptContext, invocation.Caller.ConnectionId);
        ulong seed = tick ^ invocation.Caller.ConnectionId;
        DeterministicRandom rng = new(seed == 0UL ? 1UL : seed);
        if (!_modScripts.TryExecuteCommand(commandName, in data, capture, ref rng, out _))
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.UnknownCommand, commandName));
        }

        if (capture.Replies.Count == 0)
        {
            return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, $"/{commandName} executed."));
        }

        CommandOutcome primary = CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, capture.Replies[0]);
        if (capture.Replies.Count == 1)
        {
            return Task.FromResult(primary);
        }

        List<CommandOutcome> extras = new(capture.Replies.Count - 1);
        for (int i = 1; i < capture.Replies.Count; i++)
        {
            extras.Add(CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, capture.Replies[i]));
        }

        return Task.FromResult(primary.WithAdditionalLines(extras));
    }

    private sealed class ReplyCapturingContext(IModScriptContext inner, ulong callerConnectionId) : IModScriptContext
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
