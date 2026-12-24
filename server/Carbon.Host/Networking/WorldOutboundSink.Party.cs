// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Parties (ADR-101): a status when the roster changes and one member's vitals at most twice a second.
internal sealed partial class WorldOutboundSink : IPartyOutboundSink
{
    /// <inheritdoc/>
    public void SendPartyPing(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (this.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                _ = DispatchPartyPingAsync(conn, senderName, tileX, tileY, kind, _logger);
            }
        }
    }

    /// <inheritdoc/>
    public void SendPartyStatus(ulong connectionId, PartyStatusView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPartyStatusAsync(conn, view, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPartyVitals(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (this.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                _ = DispatchPartyVitalsAsync(conn, slot, vitals, _logger);
            }
        }
    }

    private static async Task DispatchPartyPingAsync(
        IConnection connection, string senderName, int tileX, int tileY, PartyPingKind kind, ILogger logger)
    {
        try
        {
            using PacketScope<PartyPingShown> lease = PacketFactory<PartyPingShown>.Acquire();
            PartyPingShown pkt = lease.Value;
            pkt.SenderName = senderName;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.Kind = kind;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PartyPingShown), ex);
        }
    }

    private static async Task DispatchPartyStatusAsync(IConnection connection, PartyStatusView view, ILogger logger)
    {
        try
        {
            using PacketScope<PartyStatus> lease = PacketFactory<PartyStatus>.Acquire();
            PartyStatus pkt = lease.Value;
            pkt.Names = view.Names;
            pkt.Online = view.Online;
            pkt.LeaderIndex = view.LeaderIndex;
            pkt.SelfIndex = view.SelfIndex;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PartyStatus), ex);
        }
    }

    private static async Task DispatchPartyVitalsAsync(IConnection connection, byte slot, PartyVitalsSnapshot vitals, ILogger logger)
    {
        try
        {
            using PacketScope<PartyVitals> lease = PacketFactory<PartyVitals>.Acquire();
            PartyVitals pkt = lease.Value;
            pkt.Slot = slot;
            pkt.Health = vitals.Health;
            pkt.MaxHealth = vitals.MaxHealth;
            pkt.Mana = vitals.Mana;
            pkt.MaxMana = vitals.MaxMana;
            pkt.Power = vitals.Power;
            pkt.X = vitals.X;
            pkt.Y = vitals.Y;
            pkt.WorldId = vitals.WorldId;
            pkt.IsDead = vitals.IsDead;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PartyVitals), ex);
        }
    }
}
