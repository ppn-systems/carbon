// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Parties (ADR-101): the roster when it changes and the vitals of a member.</summary>
internal sealed class PartyOutboundSink : IPartyOutboundSink
{
    private readonly StreamSender _sender;

    public PartyOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendPartyPingedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string senderName, int tileX, int tileY, PartyPingKind kind)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (_sender.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                _ = DispatchPartyPingedEventAsync(conn, senderName, tileX, tileY, kind, _sender);
            }
        }
    }

    /// <inheritdoc/>
    public void SendPartyChangedEvent(ulong connectionId, PartyStatusView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPartyChangedEventAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPartyVitalsChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, byte slot, in PartyVitalsSnapshot vitals)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (_sender.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                _ = DispatchPartyVitalsChangedEventAsync(conn, slot, vitals, _sender);
            }
        }
    }

    private static async Task DispatchPartyPingedEventAsync(
        IConnection connection, string senderName, int tileX, int tileY, PartyPingKind kind, StreamSender sender)
    {
        try
        {
            using PacketScope<PartyPingedEvent> lease = PacketFactory<PartyPingedEvent>.Acquire();
            PartyPingedEvent pkt = lease.Value;
            pkt.SenderName = senderName;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.Kind = kind;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PartyPingedEvent), ex);
        }
    }

    private static async Task DispatchPartyChangedEventAsync(IConnection connection, PartyStatusView view, StreamSender sender)
    {
        try
        {
            using PacketScope<PartyChangedEvent> lease = PacketFactory<PartyChangedEvent>.Acquire();
            PartyChangedEvent pkt = lease.Value;
            pkt.Names = view.Names;
            pkt.Online = view.Online;
            pkt.LeaderIndex = view.LeaderIndex;
            pkt.SelfIndex = view.SelfIndex;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PartyChangedEvent), ex);
        }
    }

    private static async Task DispatchPartyVitalsChangedEventAsync(IConnection connection, byte slot, PartyVitalsSnapshot vitals, StreamSender sender)
    {
        try
        {
            using PacketScope<PartyVitalsChangedEvent> lease = PacketFactory<PartyVitalsChangedEvent>.Acquire();
            PartyVitalsChangedEvent pkt = lease.Value;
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
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PartyVitalsChangedEvent), ex);
        }
    }
}
