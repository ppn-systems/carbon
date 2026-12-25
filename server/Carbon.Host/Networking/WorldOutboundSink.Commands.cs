// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink : ICommandAnswerPort
{
    /// <inheritdoc/>
    public void SendCommandTree(ulong connectionId, string[] entries)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            Observe(DispatchCommandTreeAsync(conn, entries ?? [], _logger));
        }
    }

    /// <inheritdoc/>
    public void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            Observe(DispatchCommandFeedbackAsync(conn, code, isError, args ?? [], serverTick, _logger));
        }
    }

    /// <inheritdoc/>
    public ValueTask AnswerAsync(ulong connectionId, ushort sequenceId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick) =>
        this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null
            ? DispatchCommandFeedbackAsync(conn, code, isError, args ?? [], serverTick, _logger, sequenceId)
            : ValueTask.CompletedTask;

    /// <inheritdoc/>
    public void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            Observe(DispatchWorldEnvironmentAsync(conn, environment, _logger));
        }
    }

    /// <inheritdoc/>
    public void SendWorldZoneTransfer(ulong connectionId, in WorldTransferOutcome transfer)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            Observe(DispatchWorldZoneTransferAsync(conn, transfer, _logger));
        }
    }

    private static void Observe(ValueTask vt)
    {
        if (vt.IsCompletedSuccessfully)
        {
            vt.GetAwaiter().GetResult();
        }
        else
        {
            _ = vt.AsTask();
        }
    }

    private static async ValueTask DispatchCommandTreeAsync(IConnection connection, string[] entries, ILogger logger)
    {
        using PacketScope<CommandTreeSync> lease = PacketFactory<CommandTreeSync>.Acquire();
        CommandTreeSync pkt = lease.Value;
        pkt.Entries = entries;
        try
        {
            await SendSingleStreamAsync(connection, pkt, nameof(CommandTreeSync), logger).ConfigureAwait(false);
        }
        finally
        {
            pkt.Entries = [];
        }
    }

    private static async ValueTask DispatchCommandFeedbackAsync(
        IConnection connection,
        CommandFeedbackCode code,
        bool isError,
        string[] args,
        ulong serverTick,
        ILogger logger,
        ushort sequenceId = 0)
    {
        using PacketScope<CommandFeedback> lease = PacketFactory<CommandFeedback>.Acquire();
        CommandFeedback pkt = lease.Value;
        pkt.Code = code;
        pkt.IsError = isError;
        pkt.Args = args;
        pkt.ServerTick = serverTick;
        pkt.SequenceId = sequenceId;
        try
        {
            await SendSingleStreamAsync(connection, pkt, nameof(CommandFeedback), logger).ConfigureAwait(false);
        }
        finally
        {
            pkt.Args = [];
        }
    }

    private static async ValueTask DispatchWorldEnvironmentAsync(
        IConnection connection,
        WorldEnvironmentSnapshot environment,
        ILogger logger)
    {
        using PacketScope<WorldEnvironmentSync> lease = PacketFactory<WorldEnvironmentSync>.Acquire();
        WorldEnvironmentSync pkt = lease.Value;
        pkt.TimeOffsetTicks = environment.TimeOffsetTicks;
        pkt.IsTimeFrozen = environment.IsTimeFrozen;
        pkt.FrozenHour = environment.FrozenHour;
        pkt.Weather = environment.Weather;
        pkt.RainIntensity = environment.RainIntensity;
        pkt.ServerTick = environment.ServerTick;
        pkt.ActiveNightEvent = environment.ActiveNightEvent;
        pkt.NightEventPhase = environment.NightEventPhase;
        pkt.MoonPhaseOverride = environment.MoonPhaseOverride;
        pkt.ScheduleRains = environment.ScheduleRains;
        await SendSingleStreamAsync(connection, pkt, nameof(WorldEnvironmentSync), logger).ConfigureAwait(false);
    }

    private static async ValueTask DispatchWorldZoneTransferAsync(
        IConnection connection,
        WorldTransferOutcome transfer,
        ILogger logger)
    {
        using PacketScope<WorldZoneTransfer> lease = PacketFactory<WorldZoneTransfer>.Acquire();
        WorldZoneTransfer pkt = lease.Value;
        pkt.PlayerNetworkId = transfer.PlayerNetworkId;
        pkt.WorldId = transfer.WorldId;
        pkt.WorldKind = transfer.WorldKind;
        pkt.GeneratorKind = transfer.GeneratorKind;
        pkt.WorldSeed = transfer.WorldSeed;
        pkt.TileSize = transfer.TileSize;
        pkt.Frequency = transfer.Frequency;
        pkt.PositionX = transfer.PositionX;
        pkt.PositionY = transfer.PositionY;
        pkt.ServerTick = transfer.ServerTick;
        try
        {
            await SendSingleStreamAsync(connection, pkt, nameof(WorldZoneTransfer), logger).ConfigureAwait(false);
        }
        finally
        {
            pkt.WorldId = string.Empty;
            pkt.GeneratorKind = string.Empty;
        }
    }
}
