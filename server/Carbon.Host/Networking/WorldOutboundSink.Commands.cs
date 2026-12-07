// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendCommandTree(ulong connectionId, string[] entries)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCommandTreeAsync(conn, entries ?? [], _logger);
        }
    }

    /// <inheritdoc/>
    public void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCommandFeedbackAsync(conn, code, isError, args ?? [], serverTick, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchWorldEnvironmentAsync(conn, environment, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendWorldZoneTransfer(ulong connectionId, in WorldTransferOutcome transfer)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchWorldZoneTransferAsync(conn, transfer, _logger);
        }
    }

    private static async Task DispatchCommandTreeAsync(IConnection connection, string[] entries, ILogger logger)
    {
        try
        {
            using PacketScope<CommandTreeSync> lease = PacketFactory<CommandTreeSync>.Acquire();
            CommandTreeSync pkt = lease.Value;
            pkt.Entries = entries;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CommandTreeSync), ex);
        }
    }

    private static async Task DispatchCommandFeedbackAsync(
        IConnection connection,
        CommandFeedbackCode code,
        bool isError,
        string[] args,
        ulong serverTick,
        ILogger logger)
    {
        try
        {
            using PacketScope<CommandFeedback> lease = PacketFactory<CommandFeedback>.Acquire();
            CommandFeedback pkt = lease.Value;
            pkt.Code = code;
            pkt.IsError = isError;
            pkt.Args = args;
            pkt.ServerTick = serverTick;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CommandFeedback), ex);
        }
    }

    private static async Task DispatchWorldEnvironmentAsync(
        IConnection connection,
        WorldEnvironmentSnapshot environment,
        ILogger logger)
    {
        try
        {
            using PacketScope<WorldEnvironmentSync> lease = PacketFactory<WorldEnvironmentSync>.Acquire();
            WorldEnvironmentSync pkt = lease.Value;
            pkt.TimeOffsetTicks = environment.TimeOffsetTicks;
            pkt.IsTimeFrozen = environment.IsTimeFrozen;
            pkt.FrozenHour = environment.FrozenHour;
            pkt.Weather = environment.Weather;
            pkt.RainIntensity = environment.RainIntensity;
            pkt.ServerTick = environment.ServerTick;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(WorldEnvironmentSync), ex);
        }
    }

    private static async Task DispatchWorldZoneTransferAsync(
        IConnection connection,
        WorldTransferOutcome transfer,
        ILogger logger)
    {
        try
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
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(WorldZoneTransfer), ex);
        }
    }
}
