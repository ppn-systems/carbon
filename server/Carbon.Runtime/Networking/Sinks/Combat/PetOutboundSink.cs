// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Pets.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Runtime.Networking.Sinks.Combat;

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
        PetWire[] pets = new PetWire[status.Count];
        for (int i = 0; i < pets.Length; i++)
        {
            PetSlotSnapshot slot = status.Slots[i];
            pets[i] = new PetWire
            {
                Species = slot.Species,
                Trait = slot.Trait,
                Level = slot.Level,
                Experience = slot.Experience,
                ExperienceToNext = slot.ExperienceToNext,
                Fullness = slot.Fullness,
                Health = slot.Health,
                KnockedOutMs = slot.KnockedOutMs,
            };
        }

        pkt.Result = status.Result;
        pkt.Presence = status.Presence;
        pkt.ActiveSlot = status.ActiveSlot;
        pkt.ActiveNetworkId = status.ActiveNetworkId;
        pkt.HasHint = status.HasHint;
        pkt.HintX = status.HintX;
        pkt.HintY = status.HintY;
        pkt.Pets = pets;
    }
}
