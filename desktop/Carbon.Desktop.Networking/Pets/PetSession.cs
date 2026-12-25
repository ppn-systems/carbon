// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Pets;

/// <summary>
/// Pets (ADR-104): sends intents and keeps the latest <see cref="PetStatus"/> for the HUD. Packets arrive on the network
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

    /// <summary>Sends one request; false while there is no session.</summary>
    public bool TrySend(PetAction action, byte slot, byte bagSlot)
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync(session, action, slot, bagSlot);
        return true;
    }

    /// <summary>Takes a pushed pet state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(PetStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        DateTimeOffset now = _clock.GetUtcNow();
        ReadOnlySpan<ushort> species = pkt.Species.Span;
        PetSlotView[] slots = new PetSlotView[species.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            uint away = At(pkt.KnockedOutMs.Span, i);
            slots[i] = new PetSlotView(
                species[i],
                (PetTrait)At(pkt.Traits.Span, i),
                At(pkt.Levels.Span, i),
                At(pkt.Experience.Span, i),
                At(pkt.ExperienceToNext.Span, i),
                At(pkt.Fullness.Span, i),
                At(pkt.Health.Span, i),
                away == 0U ? null : now.AddMilliseconds(away));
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

    private static T At<T>(ReadOnlySpan<T> values, int index)
        where T : struct => index < values.Length ? values[index] : default;

    private static async Task SendAsync(TcpSession session, PetAction action, byte slot, byte bagSlot)
    {
        try
        {
            using PacketScope<PetCommand> lease = PacketFactory<PetCommand>.Acquire();
            lease.Value.Action = action;
            lease.Value.Slot = slot;
            lease.Value.BagSlot = bagSlot;
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is handled by the session's own fault path.
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<PetStatus>(this.OnStatus));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();
}
