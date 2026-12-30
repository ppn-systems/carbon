// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Fishing;
using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Fishing;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The client side of fishing (ADR-083): one action casts at the pointed water tile or reels the line in, and the view
/// follows the server's pushes. A refusal and a line that came back empty are reported as a locale key; a catch is said by
/// the gain itself. The contest after a strike is played here at once and its steps sent (ADR-208), and the client decides
/// nothing about the catch.
/// </summary>
/// <param name="sendCast">Sends a cast and returns the server's answer.</param>
/// <param name="sendReel">Sends a reel and returns the server's answer.</param>
/// <param name="sendPlay">Sends steps of a contest and returns the server's answer.</param>
/// <param name="refused">Shows the notice for a locale key.</param>
/// <param name="bag">Copies the bag, to tell a catch that could not fit; <see langword="null"/> says nothing about it.</param>
/// <param name="maxStack">Largest stack of an item.</param>
internal sealed class FishingSession(
    Func<int, int, Task<OpStatus>> sendCast,
    Func<Task<OpStatus>> sendReel,
    Func<ushort, byte, ulong, Task<OpStatus>> sendPlay,
    Action<string> refused,
    Func<ItemSlot[]>? bag = null,
    Func<uint, int>? maxStack = null) : SessionFeature, IFishingSession
{
    private const string OutOfReachKey = "fishing.out_of_reach";
    private const string RefusedKey = "fishing.refused";
    private const string MissedKey = "fishing.missed";
    private const string CancelledKey = "fishing.cancelled";
    private const string LostKey = "fishing.lost";
    internal const string BagFullKey = "fishing.bag_full";

    private readonly Func<int, int, Task<OpStatus>> _sendCast = sendCast ?? throw new ArgumentNullException(nameof(sendCast));
    private readonly Func<Task<OpStatus>> _sendReel = sendReel ?? throw new ArgumentNullException(nameof(sendReel));
    private readonly Func<ushort, byte, ulong, Task<OpStatus>> _sendPlay = sendPlay ?? throw new ArgumentNullException(nameof(sendPlay));
    private readonly Action<string> _refused = refused ?? throw new ArgumentNullException(nameof(refused));
    private readonly Lock _gate = new();
    private FishingView _view;
    private ItemSlot[]? _bagAtBite;
    private FishFightPlay? _play;

    /// <summary>Gets the line in the water, or how the last cast ended.</summary>
    public FishingView View
    {
        get
        {
            lock (_gate)
            {
                return _view;
            }
        }
    }

    /// <inheritdoc/>
    public FishFightView Fight
    {
        get
        {
            lock (_gate)
            {
                return _play?.View ?? default;
            }
        }
    }

    /// <summary>Gets whether a contest runs, in which the primary action drives the zone and does nothing else.</summary>
    public bool IsFighting
    {
        get
        {
            lock (_gate)
            {
                return _play is not null || _view.Phase == FishingPhase.Fighting;
            }
        }
    }

    /// <summary>
    /// The primary action with a rod in hand: reels a line that is out, else casts at <paramref name="aim"/> when it
    /// points at water.
    /// </summary>
    /// <returns><see langword="false"/> when there is nothing to fish, so the action stays an ordinary swing.</returns>
    public bool TryAct(Vector2 aim, ChunkWorld2D world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (this.IsFighting)
        {
            return true;
        }

        if (this.View.IsActive)
        {
            _ = this.ReportAsync(_sendReel());
            return true;
        }

        float tileSize = world.TileSize;
        int tileX = (int)MathF.Floor(aim.X / tileSize);
        int tileY = (int)MathF.Floor(aim.Y / tileSize);
        if (world.Water.GetWaterTierAt(new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize)) == WaterDepthTier.Dry)
        {
            return false;
        }

        _ = this.ReportAsync(_sendCast(tileX, tileY));
        return true;
    }

    /// <summary>Follows the server's push about the own cast.</summary>
    public void OnStatus(FishingChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        FishingView next = new(
            packet.Phase, packet.TileX, packet.TileY, packet.ItemId, packet.IsPerfect,
            packet.WeightGrams, packet.Size, packet.IsRecord, packet.BaitId);

        // The bag as it was before the catch: the slot changes may arrive on either side of the Caught push.
        if (packet.Phase == FishingPhase.Bite)
        {
            _bagAtBite = bag?.Invoke();
        }

        bool wasOut;
        lock (_gate)
        {
            wasOut = _view.IsActive;
            _view = next;
            if (packet.Phase != FishingPhase.Fighting)
            {
                _play = null;
            }
        }

        string? ended = packet.Phase switch
        {
            FishingPhase.Missed => MissedKey,
            FishingPhase.Lost => LostKey,
            FishingPhase.Cancelled => CancelledKey,
            FishingPhase.Caught when !this.FitsTheBag(packet.ItemId, FishSizes.Pieces(packet.Size)) => BagFullKey,
            FishingPhase.None or FishingPhase.Waiting or FishingPhase.Bite or FishingPhase.Caught or FishingPhase.Fighting or _ => null,
        };
        if (wasOut && ended is not null)
        {
            _refused(ended);
        }
    }

    /// <summary>Takes up the contest the server started; its first step is the next frame's.</summary>
    public void OnFight(FishFightStartedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        FishFightPlay play = new(FishFightPlay.Read(packet));
        lock (_gate)
        {
            _play = play;
        }
    }

    /// <inheritdoc/>
    public void Advance(float seconds, bool held)
    {
        FishFightPlay? play;
        ushort first;
        byte count;
        ulong bits;
        lock (_gate)
        {
            play = _play;
            if (play is null || !play.TryTakeBatch(play.Advance(seconds, held), out first, out count, out bits))
            {
                return;
            }
        }

        _ = this.PlayAsync(play, first, count, bits);
    }

    // Refused steps are sent again. Without a contest on the server the status push says how it ended.
    private async Task PlayAsync(FishFightPlay play, ushort first, byte count, ulong held)
    {
        OpStatus status = await _sendPlay(first, count, held).ConfigureAwait(false);
        if (status is OpStatus.Conflict or OpStatus.Invalid or OpStatus.RateLimited)
        {
            lock (_gate)
            {
                play.Rewind(first);
            }
        }
    }

    // With a full bag the server drops the fish at the fisher's feet (ADR-083 D7), so no gain says it.
    private bool FitsTheBag(uint fishId, int pieces)
    {
        if (_bagAtBite is not { } slots || maxStack is null)
        {
            return true;
        }

        ItemSlot fish = new(fishId, pieces);
        return StackTransfer.HasRoom(slots.AsSpan(0, Math.Min(slots.Length, PlayerInventoryLayout.BagLimit)), in fish, maxStack(fishId));
    }

    /// <summary>Forgets the line: the world it was cast in is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _view = default;
            _play = null;
        }
    }

    // A second click while the first is in flight (Conflict) and a reel of a line that just ended (NotFound) say nothing.
    private async Task ReportAsync(Task<OpStatus> sent)
    {
        string? key = await sent.ConfigureAwait(false) switch
        {
            OpStatus.Ok or OpStatus.Conflict or OpStatus.NotFound => null,
            OpStatus.OutOfRange => OutOfReachKey,
            OpStatus.RateLimited => RequestRejections.TooFastKey,
            OpStatus.Forbidden or OpStatus.Invalid or OpStatus.EnhancementFailed or OpStatus.InventoryFull or _ => RefusedKey,
        };
        if (key is not null)
        {
            _refused(key);
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<FishingChangedEvent>(this.OnStatus));
        subscriptions.Add(tcp.On<FishFightStartedEvent>(this.OnFight));
    }
}
