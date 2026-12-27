// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities.Pets.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Pets (ADR-104): a status on every change.</summary>
internal sealed class PetOutboundSink : IPetOutboundSink
{
    private readonly StreamSender _sender;

    public PetOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendPetsChangedEvent(ulong connectionId, in PetStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPetsChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchPetsChangedEventAsync(IConnection connection, PetStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<PetsChangedEvent> lease = PacketFactory<PetsChangedEvent>.Acquire();
            PetsChangedEvent pkt = lease.Value;
            PopulatePetsChangedEvent(pkt, in status);
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PetsChangedEvent), ex);
        }
    }

    internal static void PopulatePetsChangedEvent(PetsChangedEvent pkt, in PetStatusSnapshot status)
    {
        int count = status.Count;
        ushort[] species = new ushort[count];
        byte[] traits = new byte[count];
        byte[] levels = new byte[count];
        uint[] experience = new uint[count];
        uint[] toNext = new uint[count];
        byte[] fullness = new byte[count];
        byte[] health = new byte[count];
        uint[] knockedOut = new uint[count];
        for (int i = 0; i < count; i++)
        {
            PetSlotSnapshot slot = status.Slots[i];
            species[i] = slot.Species;
            traits[i] = (byte)slot.Trait;
            levels[i] = slot.Level;
            experience[i] = slot.Experience;
            toNext[i] = slot.ExperienceToNext;
            fullness[i] = slot.Fullness;
            health[i] = slot.Health;
            knockedOut[i] = slot.KnockedOutMs;
        }

        pkt.Result = status.Result;
        pkt.Presence = status.Presence;
        pkt.ActiveSlot = status.ActiveSlot;
        pkt.ActiveNetworkId = status.ActiveNetworkId;
        pkt.HasHint = status.HasHint;
        pkt.HintX = status.HintX;
        pkt.HintY = status.HintY;
        pkt.Species = species;
        pkt.Traits = traits;
        pkt.Levels = levels;
        pkt.Experience = experience;
        pkt.ExperienceToNext = toNext;
        pkt.Fullness = fullness;
        pkt.Health = health;
        pkt.KnockedOutMs = knockedOut;
    }
}
