// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Desktop.Abstractions.Localization;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Carbon.Desktop.Abstractions.World.Repair;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Networking.Commerce;

/// <summary>
/// Repairing one item (ADR-028): sends <see cref="RepairItem"/>, keeps the server's <see cref="RepairItemReply"/>
/// for the repair window, and shows a localized toast when the server refuses. One request is in flight at a time.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="notify">Queues a HUD toast (thread-safe).</param>
/// <param name="began">Starts the player's own act where they stand.</param>
internal sealed class RepairSession(PacketOutbox outbox, Action<string> notify, Action<PlayerAct> began) : IRepairSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly Action<string> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly Lock _gate = new();
    private RepairOutcomeView _last;
    private uint _serial;
    private int _pending;

    /// <inheritdoc/>
    public bool IsPending => Volatile.Read(ref _pending) != 0;

    /// <inheritdoc/>
    public uint ResultSerial => Volatile.Read(ref _serial);

    /// <inheritdoc/>
    public RepairOutcomeView LastResult
    {
        get
        {
            lock (_gate)
            {
                return _last;
            }
        }
    }

    /// <summary>Gets the localized message key of a refusal (<c>[repair]</c> section).</summary>
    /// <param name="error">Server reason.</param>
    /// <param name="status">Queue or world status (used when the error is unset).</param>
    /// <returns>The key: <c>[repair]</c>, or <c>net.rate_limited</c> when the request came too fast.</returns>
    public static string ErrorKey(RepairError error, OpStatus status) => error switch
    {
        RepairError.InvalidRequest => "repair.error.invalid",
        RepairError.EmptySlot or RepairError.ItemMismatch => "repair.error.item_moved",
        RepairError.NotRepairable => "repair.error.not_repairable",
        RepairError.NotDamaged => "repair.error.not_damaged",
        RepairError.TooManySteps => "repair.error.invalid",
        RepairError.OutOfRange => "repair.error.out_of_range",
        RepairError.StationTierTooLow => "repair.error.station_tier",
        RepairError.MissingMaterials => "repair.error.materials",
        RepairError.NotEnoughGold => "repair.error.gold",
        RepairError.None when status == OpStatus.RateLimited => RequestRejections.TooFastKey,
        RepairError.None => status == OpStatus.OutOfRange ? "repair.error.out_of_range" : "repair.error.failed",
        _ => "repair.error.failed",
    };

    /// <inheritdoc/>
    public bool TryRepair(ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue)
    {
        if (steps == 0 || venue == RepairVenue.None || _outbox.Ready is not { IsConnected: true } session ||
            Interlocked.CompareExchange(ref _pending, 1, 0) != 0)
        {
            return false;
        }

        began(PlayerAct.Hammer);
        _ = this.SendAsync(session, slotIndex, expectedItemId, steps, venue);
        return true;
    }

    private async Task SendAsync(TcpSession session, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue)
    {
        RepairOutcomeView result;
        try
        {
            RequestOptions options = RequestOptions.Default.WithTimeout(4000).WithEncrypt(session.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<RepairItem> lease = PacketFactory<RepairItem>.Acquire();
            lease.Value.SlotIndex = slotIndex;
            lease.Value.ExpectedItemId = expectedItemId;
            lease.Value.Steps = steps;
            lease.Value.Venue = venue;
            using RepairItemReply reply = await session.RequestAsync<RepairItemReply>(lease.Value, options, predicate: null, CancellationToken.None).ConfigureAwait(false);
            result = new RepairOutcomeView(reply.Status, reply.Error, reply.SlotIndex, reply.Steps);
        }
        catch (RequestRejectedException ex)
        {
            result = new RepairOutcomeView(RequestRejections.StatusOf(ex, OpStatus.Invalid), RepairError.None, slotIndex, 0);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            result = new RepairOutcomeView(OpStatus.Invalid, RepairError.None, slotIndex, 0);
        }

        lock (_gate)
        {
            _last = result;
        }

        _ = Interlocked.Increment(ref _serial);
        Volatile.Write(ref _pending, 0);
        if (!result.IsOk)
        {
            _notify(GameText.Get(ErrorKey(result.Error, result.Status)));
        }
    }
}
