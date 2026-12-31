// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Rifts.C2S;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Activities;

/// <summary>
/// The client side of party rifts (ADR-106): sends commands and follows the server's <see cref="RiftChangedEvent"/>, both
/// replies and pushes.
/// </summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
internal sealed class RiftSession(Func<TcpSession?> tcp) : SessionFeature, IRiftSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Lock _gate = new();
    private RiftView _view;

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public bool TryView(ulong npcNetworkId) => this.Ask<ViewRift>(p => p.NpcNetworkId = npcNetworkId, putsResultAway: true);

    /// <inheritdoc/>
    public bool TryOpen(ulong npcNetworkId, byte tier) => this.Ask<OpenRift>(p => (p.NpcNetworkId, p.Tier) = (npcNetworkId, tier));

    /// <inheritdoc/>
    public bool TryAnswer(bool accept) => this.Ask<AnswerRift>(p => p.Accept = accept);

    /// <inheritdoc/>
    public bool TryLeave() => this.Ask<LeaveRift>(static _ => { });

    private bool Ask<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Action<TPacket> fill, bool putsResultAway = false)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        lock (_gate)
        {
            _view = _view with { Error = RiftError.None };

            // Asking the keeper again puts an old result away.
            if (putsResultAway && _view.Phase == RiftPhase.Ended)
            {
                _view = _view with { Phase = RiftPhase.None, EndReason = RiftEndReason.None };
            }
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
        return true;
    }

    /// <summary>Follows one reply or push.</summary>
    public void OnStatus(RiftChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            _view = Apply(in _view, packet);
        }
    }

    /// <summary>The state after <paramref name="packet"/>.</summary>
    internal static RiftView Apply(in RiftView view, RiftChangedEvent packet)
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

    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<RiftChangedEvent>(this.OnStatus));
}
