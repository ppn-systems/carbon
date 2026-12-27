// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Social.Commands;
using Carbon.Maps.Worlds;
using Microsoft.Extensions.Logging;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.Modding;

/// <summary>
/// Thread-safe server bridge implementing <see cref="IScriptContext"/> so sandboxed declarative mod scripts
/// safely dispatch notices, feedback messages, item/currency grants, effects, summons, and weather/night events
/// through the authoritative world simulation (ADR-069).
/// </summary>
public sealed class WorldScriptContext : IScriptContext
{
    private readonly IWorldAdminService _world;
    private readonly ISystemNoticeService? _notices;
    private readonly ICommandOutboundSink? _outboundSink;
    private readonly Func<ulong>? _getCurrentTick;
    private readonly ILogger? _logger;

    /// <summary>Initializes a new instance of the <see cref="WorldScriptContext"/> class.</summary>
    public WorldScriptContext(
        IWorldAdminService world,
        ISystemNoticeService? notices = null,
        ICommandOutboundSink? outboundSink = null,
        Func<ulong>? getCurrentTick = null,
        ILogger? logger = null)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _notices = notices;
        _outboundSink = outboundSink;
        _getCurrentTick = getCurrentTick;
        _logger = logger;
    }

    /// <summary>Broadcasts a server system notice (globally when <see cref="ISystemNoticeService"/> is broadcast-scoped).</summary>
    public void Announce(string worldId, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        if (_notices is not null)
        {
            _notices.Announce(message.Trim());
        }
        else if (_logger is not null && _logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("[Mod:{World}] {Message}", worldId, message);
        }
    }

    /// <inheritdoc/>
    public void Reply(ulong playerConnectionId, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        if (playerConnectionId != 0UL && _outboundSink is not null)
        {
            _outboundSink.SendCommandFeedbackEvent(
                playerConnectionId,
                CommandFeedbackCode.ModScriptMessage,
                isError: false,
                [message.Trim()],
                _getCurrentTick?.Invoke() ?? 0UL);
        }
        else if (_logger is not null && _logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("[ModReply:{ConnId}] {Message}", playerConnectionId, message);
        }
    }

    /// <inheritdoc/>
    public void GrantItem(ulong playerConnectionId, string itemCode, int count)
    {
        if (playerConnectionId == 0UL || string.IsNullOrWhiteSpace(itemCode))
        {
            return;
        }

        int clampedCount = Math.Clamp(count, ScriptActionLimits.MinItemCount, ScriptActionLimits.MaxItemCount);
        this.Observe(_world.SubmitAdminActionAsync(new WorldAdminRequest(
            WorldAdminActionKind.GiveItem,
            playerConnectionId,
            TargetConnectionId: playerConnectionId,
            StringArg0: itemCode.Trim(),
            IntArg0: clampedCount)));
    }

    /// <inheritdoc/>
    public void GrantGold(ulong playerConnectionId, int amount)
    {
        if (playerConnectionId == 0UL || amount == 0)
        {
            return;
        }

        this.Observe(_world.SubmitAdminActionAsync(new WorldAdminRequest(
            WorldAdminActionKind.ModifyGold,
            playerConnectionId,
            TargetConnectionId: playerConnectionId,
            IntArg0: amount)));
    }

    /// <inheritdoc/>
    public void GrantXp(ulong playerConnectionId, int amount)
    {
        if (playerConnectionId == 0UL || amount <= 0)
        {
            return;
        }

        this.Observe(_world.SubmitAdminActionAsync(new WorldAdminRequest(
            WorldAdminActionKind.AddExperience,
            playerConnectionId,
            TargetConnectionId: playerConnectionId,
            IntArg0: amount)));
    }

    /// <inheritdoc/>
    public void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level)
    {
        if (playerConnectionId == 0UL || string.IsNullOrWhiteSpace(effectKey))
        {
            return;
        }

        float clampedDuration = Math.Clamp(
            durationSeconds <= 0f ? ScriptActionLimits.DefaultEffectDurationSeconds : durationSeconds,
            ScriptActionLimits.MinEffectDurationSeconds,
            ScriptActionLimits.MaxEffectDurationSeconds);
        int clampedLevel = Math.Clamp(
            level <= 0 ? ScriptActionLimits.DefaultEffectLevel : level,
            ScriptActionLimits.MinEffectLevel,
            ScriptActionLimits.MaxEffectLevel);
        this.Observe(_world.SubmitAdminActionAsync(new WorldAdminRequest(
            WorldAdminActionKind.ApplyStatusEffect,
            playerConnectionId,
            TargetConnectionId: playerConnectionId,
            StringArg0: effectKey.Trim(),
            FloatArg0: clampedDuration,
            IntArg0: clampedLevel)));
    }

    /// <inheritdoc/>
    public void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count)
    {
        if (string.IsNullOrWhiteSpace(monsterId))
        {
            return;
        }

        int clampedCount = Math.Clamp(count <= 0 ? 1 : count, ScriptActionLimits.MinSummonCount, ScriptActionLimits.MaxSummonCount);
        this.Observe(_world.SubmitAdminActionAsync(
            new WorldAdminRequest(
                WorldAdminActionKind.SummonCreature,
                nearConnectionId,
                StringArg0: monsterId.Trim(),
                IntArg0: clampedCount),
            worldId: string.IsNullOrWhiteSpace(worldId) ? null : worldId));
    }

    /// <inheritdoc/>
    public void SetWeather(string worldId, string weather)
    {
        if (!WorldEnvironmentParser.TryParseWeather(weather, out WeatherKind parsed))
        {
            if (_logger is not null && _logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Mod script attempted to set unknown weather '{Weather}'.", weather);
            }

            return;
        }

        this.Observe(_world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.SetWeather, 0UL, Weather: parsed),
            worldId: string.IsNullOrWhiteSpace(worldId) ? null : worldId));
    }

    /// <inheritdoc/>
    public void SetNightEvent(string worldId, string eventName)
    {
        if (!WorldEnvironmentParser.TryParseNightEvent(eventName, out NightEventKind kind))
        {
            if (_logger is not null && _logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Mod script attempted to set unknown night event '{Event}'.", eventName);
            }

            return;
        }

        this.Observe(_world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.SetNightEvent, 0UL, IntArg0: (long)kind),
            worldId: string.IsNullOrWhiteSpace(worldId) ? null : worldId));
    }

    private void Observe(ValueTask<WorldAdminOutcome> task)
    {
        if (task.IsCompletedSuccessfully)
        {
            WorldAdminOutcome outcome = task.Result;
            if (outcome.Status != OpStatus.Ok && _logger is { } logger && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("Mod script world action failed ({Status}: {Arg0}).", outcome.Status, outcome.Arg0);
            }

            return;
        }

        _ = this.ObserveAsync(task);
    }

    private async Task ObserveAsync(ValueTask<WorldAdminOutcome> task)
    {
        try
        {
            WorldAdminOutcome outcome = await task.ConfigureAwait(false);
            if (outcome.Status != OpStatus.Ok && _logger is { } logger && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("Mod script world action failed ({Status}: {Arg0}).", outcome.Status, outcome.Arg0);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_logger is { } logger && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(ex, "Mod script world action raised an exception.");
            }
        }
    }
}
