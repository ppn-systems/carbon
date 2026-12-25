// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Commerce;

/// <summary>
/// The client side of party rifts (ADR-106): sends commands and follows the server's <see cref="RiftStatus"/>, both
/// replies and pushes.
/// </summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
internal sealed class RiftSession(Func<TcpSession?> tcp) : SessionFeature
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Lock _gate = new();
    private RiftView _view;

    /// <summary>Gets the latest state.</summary>
    public RiftView View
    {
        get
        {
            lock (_gate)
            {
                return _view;
            }
        }
    }

    /// <summary>Sends a command; the answer arrives through <see cref="OnStatus"/>.</summary>
    public bool TrySend(RiftAction action, ulong npcNetworkId, byte tier)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        lock (_gate)
        {
            _view = _view with { Error = RiftError.None };

            // Asking the keeper again puts an old result away.
            if (action == RiftAction.Query && _view.Phase == RiftPhase.Ended)
            {
                _view = _view with { Phase = RiftPhase.None, EndReason = RiftEndReason.None };
            }
        }

        _ = SendAsync(session, action, npcNetworkId, tier);
        return true;
    }

    /// <summary>Follows one reply or push.</summary>
    public void OnStatus(RiftStatus packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            _view = Apply(in _view, packet);
        }
    }

    /// <summary>The state after <paramref name="packet"/>.</summary>
    internal static RiftView Apply(in RiftView view, RiftStatus packet)
    {
        if (packet.IsReply)
        {
            if (packet.Error != RiftError.None)
            {
                return view with { Error = packet.Error };
            }

            // A bare reply carries only the player's limits, or nothing at all; offers and runs carry a phase.
            if (packet.Phase == RiftPhase.None)
            {
                return packet.MaxTier == 0
                    ? view with { Error = RiftError.None }
                    : view with
                    {
                        Error = RiftError.None,
                        HasProgress = true,
                        BestTier = packet.BestTier,
                        MaxTier = packet.MaxTier,
                        RewardsToday = packet.RewardsToday,
                    };
            }
        }

        if (packet.Phase == RiftPhase.Ended)
        {
            // An offer that closed says only why; a run that ended also says what it paid.
            return view.Phase is RiftPhase.Offer or RiftPhase.Run
                ? view with
                {
                    Phase = RiftPhase.Ended,
                    EndReason = packet.EndReason,
                    Gold = packet.Gold,
                    Shards = packet.Shards,
                    Scrolls = packet.Scrolls,
                    ItemsMailed = packet.ItemsMailed,
                    RespawnSeconds = 0,
                    Prompt = view.Phase == RiftPhase.Run ? view.Prompt + 1U : view.Prompt,
                }
                : view;
        }

        return view with
        {
            Error = RiftError.None,
            Phase = packet.Phase,
            EndReason = RiftEndReason.None,
            Tier = packet.Tier,
            Level = packet.Level,
            FirstModifier = packet.FirstModifier,
            SecondModifier = packet.SecondModifier,
            Room = packet.Room,
            MonstersLeft = packet.MonstersLeft,
            SecondsLeft = packet.SecondsLeft,
            HasProgress = view.HasProgress || packet.MaxTier != 0,
            BestTier = packet.MaxTier != 0 ? packet.BestTier : view.BestTier,
            MaxTier = packet.MaxTier != 0 ? packet.MaxTier : view.MaxTier,
            RewardsToday = packet.MaxTier != 0 ? packet.RewardsToday : view.RewardsToday,
            Gold = 0,
            Shards = 0,
            Scrolls = 0,
            ItemsMailed = false,
            SelfIndex = packet.SelfIndex,
            MemberCount = packet.MemberCount,
            AgreedMask = packet.AgreedMask,
            DownMask = packet.DownMask,
            AwayMask = packet.AwayMask,
            RespawnSeconds = packet.RespawnSeconds,
            Member0 = Keep(view.Member0, packet.Member0),
            Member1 = Keep(view.Member1, packet.Member1),
            Member2 = Keep(view.Member2, packet.Member2),
            Member3 = Keep(view.Member3, packet.Member3),
            Member4 = Keep(view.Member4, packet.Member4),
            Prompt = packet.Phase == RiftPhase.Offer && view.Phase != RiftPhase.Offer ? view.Prompt + 1U : view.Prompt,
        };
    }

    /// <summary>Forgets everything: the connection or the character is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            // The count of pop-ups stays, so a fresh offer on the next connection still reads as new.
            _view = new RiftView { Prompt = _view.Prompt };
        }
    }

    // The same name keeps the same string, so labels built from it are not rebuilt every second.
    private static string Keep(string? old, string now) => string.Equals(old, now, StringComparison.Ordinal) ? old! : now;

    private static async Task SendAsync(TcpSession session, RiftAction action, ulong npcNetworkId, byte tier)
    {
        try
        {
            using PacketScope<RiftCommand> lease = PacketFactory<RiftCommand>.Acquire();
            RiftCommand command = lease.Value;
            command.Action = action;
            command.NpcNetworkId = npcNetworkId;
            command.Tier = tier;
            await session.SendAsync(command, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A lost connection is reported by the session itself; the window can simply be asked again.
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<RiftStatus>(this.OnStatus));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();
}
