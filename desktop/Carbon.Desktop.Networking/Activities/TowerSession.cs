// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Maps.Generators;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Activities;

/// <summary>
/// The client side of the challenge tower (ADR-095): sends commands and follows the server's <see cref="TowerChangedEvent"/>,
/// both replies and run pushes.
/// </summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="ended">Told why a run ended.</param>
internal sealed class TowerSession(Func<TcpSession?> tcp, Action<TowerEndReason> ended) : SessionFeature, ITowerSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Action<TowerEndReason> _ended = ended ?? throw new ArgumentNullException(nameof(ended));
    private readonly Lock _gate = new();
    private TowerView _view;

    /// <inheritdoc/>
    public TowerView View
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
    public bool TryView(ulong npcNetworkId) => this.Ask<ViewTower>(p => p.NpcNetworkId = npcNetworkId);

    /// <inheritdoc/>
    public bool TryEnter(ulong npcNetworkId, byte floor) => this.Ask<EnterTower>(p => (p.NpcNetworkId, p.Floor) = (npcNetworkId, floor));

    /// <inheritdoc/>
    public bool TryLeave() => this.Ask<LeaveTower>(static _ => { });

    /// <inheritdoc/>
    public bool TryClaimReward(ulong npcNetworkId, byte floor) => this.Ask<ClaimTowerReward>(p => (p.NpcNetworkId, p.Floor) = (npcNetworkId, floor));

    private bool Ask<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Action<TPacket> fill)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        lock (_gate)
        {
            _view = _view with { Error = TowerError.None };
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
        return true;
    }

    /// <summary>Follows one reply or push.</summary>
    public void OnStatus(TowerChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        TowerEndReason reason = TowerEndReason.None;
        lock (_gate)
        {
            if (packet.IsReply)
            {
                _view = _view with { Error = packet.Error };

                // Only a progress reply carries the rewards; run state comes from pushes.
                if (packet.Error == TowerError.None && packet.Rewards.Length > 0)
                {
                    _view = _view with
                    {
                        HasProgress = true,
                        HighestFloor = packet.HighestFloor,
                        ClaimedMask = packet.ClaimedMask,
                        Rewards = (TowerRewardWire[])[.. packet.Rewards],
                    };
                }
            }
            else if (packet.Phase == TowerPhase.Ended)
            {
                reason = packet.EndReason;
                _view = _view with { Phase = TowerPhase.None, Floor = packet.Floor, MonstersLeft = 0, SecondsLeft = 0 };
            }
            else
            {
                _view = _view with
                {
                    Phase = packet.Phase,
                    Floor = packet.Floor,
                    MonstersLeft = packet.MonstersLeft,
                    SecondsLeft = packet.SecondsLeft,
                };
            }
        }

        if (reason != TowerEndReason.None)
        {
            _ended(reason);
        }
    }

    /// <summary>Forgets the run: the player is no longer in an arena. Progress stays.</summary>
    public void LeaveArena()
    {
        lock (_gate)
        {
            _view = _view with { Phase = TowerPhase.None, Floor = 0, MonstersLeft = 0, SecondsLeft = 0 };
        }
    }

    /// <summary>Leaves the arena on a journey, unless it leads to the tower.</summary>
    public void LeaveArenaUnlessTo(string? worldId)
    {
        if (!string.Equals(worldId, WorldGeneratorFactory.TowerKind, StringComparison.Ordinal))
        {
            this.LeaveArena();
        }
    }

    /// <summary>Forgets the run and the progress: the connection or the character is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _view = default;
        }
    }

    /// <summary>The notice that says why a run ended.</summary>
    public static HudNotice NoticeFor(TowerEndReason reason)
    {
        string key = reason switch
        {
            TowerEndReason.Completed => "tower.end.completed",
            TowerEndReason.Died => "tower.end.died",
            TowerEndReason.TimedOut => "tower.end.timed_out",
            TowerEndReason.Disconnected => "tower.end.disconnected",
            TowerEndReason.Left or TowerEndReason.None or _ => "tower.end.left",
        };
        return reason == TowerEndReason.Completed ? HudNotice.Success(GameText.Get(key)) : HudNotice.Info(GameText.Get(key));
    }

    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<TowerChangedEvent>(this.OnStatus));
}
