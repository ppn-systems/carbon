// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Pets.C2S;
using Carbon.Contracts.Entities.Pets.S2C;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Activities;

/// <summary>
/// Pets (ADR-104): sends intents and keeps the latest <see cref="PetsChangedEvent"/> for the HUD. Packets arrive on the network
/// thread; the HUD reads an immutable snapshot.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="clock">Client clock.</param>
internal sealed class PetSession(PacketOutbox outbox, TimeProvider? clock = null) : SessionFeature, IPetSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private PetView _current = PetView.Empty;

    /// <summary>Gets the latest stable.</summary>
    public PetView View => Volatile.Read(ref _current);

    /// <inheritdoc/>
    public bool TrySummon(byte slot)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<SummonPet>(session, p => p.Slot = slot);
        return true;
    }

    /// <inheritdoc/>
    public bool TryDismiss()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DismissPet>(session, static _ => { });
        return true;
    }

    /// <inheritdoc/>
    public bool TryFeed(byte slot, byte bagSlot)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<FeedPet>(session, p =>
        {
            p.Slot = slot;
            p.BagSlot = bagSlot;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryRelease(byte slot)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<ReleasePet>(session, p => p.Slot = slot);
        return true;
    }

    /// <summary>Takes a pushed pet state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(PetsChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        DateTimeOffset now = _clock.GetUtcNow();
        ReadOnlySpan<PetWire> pets = pkt.Pets.Span;
        PetSlotView[] slots = new PetSlotView[pets.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            PetWire pet = pets[i];
            slots[i] = new PetSlotView(
                pet.Species,
                pet.Trait,
                pet.Level,
                pet.Experience,
                pet.ExperienceToNext,
                pet.Fullness,
                pet.Health,
                pet.KnockedOutMs == 0U ? null : now.AddMilliseconds(pet.KnockedOutMs));
        }

        Volatile.Write(ref _current, new PetView(
            this.View.Serial + 1U,
            pkt.Result,
            pkt.Presence,
            pkt.ActiveSlot < slots.Length ? pkt.ActiveSlot : -1,
            pkt.ActiveNetworkId,
            pkt.HasHint ? new Vector2(pkt.HintX, pkt.HintY) : null,
            slots));
    }

    /// <summary>Forgets the stable (the world session ended).</summary>
    public void Reset() => Volatile.Write(ref _current, PetView.Empty);

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<PetsChangedEvent>(this.OnStatus));
}
