// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Maps.Worlds;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.Activities;

/// <summary>
/// The client side of the challenge tower (ADR-225): sends commands and follows the server's <see cref="TowerChangedEvent"/>,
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
    public bool TryEnter(ulong npcNetworkId, ushort floor) => this.Ask<EnterTower>(p => (p.NpcNetworkId, p.Floor) = (npcNetworkId, floor));

    /// <inheritdoc/>
    public bool TryLeave() => this.Ask<LeaveTower>(static _ => { });

    /// <inheritdoc/>
    public bool TryClaimReward(ulong npcNetworkId) => this.Ask<ClaimTowerReward>(p => p.NpcNetworkId = npcNetworkId);

    /// <inheritdoc/>
    public bool TryStartNextFloor() => this.Ask<StartNextTowerFloor>(static _ => { });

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
                this.Reply(packet);
            }
            else if (packet.PaidFloor > 0)
            {
                _view = _view with
                {
                    PaidFloor = packet.PaidFloor,
                    PaidGold = packet.Gold,
                    Paid = (TowerItemWire[])[.. packet.Items],
                    PaidIsHeld = packet.IsHeld,
                    PaySerial = _view.PaySerial + 1,
                    HighestFloor = Math.Max(_view.HighestFloor, packet.PaidFloor),
                };
            }
            else if (packet.Phase == TowerPhase.Ended)
            {
                reason = packet.EndReason;
                _view = _view with { Phase = TowerPhase.None, Floor = packet.Floor, MonstersLeft = 0, SecondsLeft = 0, LimitSeconds = 0 };
            }
            else
            {
                _view = _view with
                {
                    Phase = packet.Phase,
                    Floor = packet.Floor,
                    MonstersLeft = packet.MonstersLeft,
                    SecondsLeft = packet.SecondsLeft,
                    LimitSeconds = packet.LimitSeconds,
                };
            }
        }

        if (reason != TowerEndReason.None)
        {
            _ended(reason);
        }
    }

    // Only a progress reply carries the heights, and it says all that waits; run state comes from pushes.
    private void Reply(TowerChangedEvent packet)
    {
        _view = _view with { Error = packet.Error };
        if (packet.Heights.Length == 0)
        {
            return;
        }

        _view = _view with
        {
            HasProgress = true,
            FloorSeconds = packet.LimitSeconds,
            HighestFloor = packet.HighestFloor,
            Heights = (TowerHeightWire[])[.. packet.Heights],
            ChestItems = (TowerItemWire[])[.. packet.ChestItems],
            WaitingGold = packet.Gold,
            Waiting = (TowerItemWire[])[.. packet.Items],
        };
    }

    /// <summary>Forgets the run: the player is no longer in an arena. Progress stays.</summary>
    public void LeaveArena()
    {
        lock (_gate)
        {
            _view = _view with { Phase = TowerPhase.None, Floor = 0, MonstersLeft = 0, SecondsLeft = 0, LimitSeconds = 0 };
        }
    }

    /// <summary>Leaves the arena on a journey, unless it leads to the tower.</summary>
    public void LeaveArenaUnlessTo(string? worldId)
    {
        if (!string.Equals(worldId, WorldGeneratorKinds.Tower, StringComparison.Ordinal))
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
            TowerEndReason.Died => "tower.end.died",
            TowerEndReason.TimedOut => "tower.end.timed_out",
            TowerEndReason.Disconnected => "tower.end.disconnected",
            TowerEndReason.Left or TowerEndReason.None or _ => "tower.end.left",
        };
        return HudNotice.Info(GameText.Get(key));
    }

    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<TowerChangedEvent>(this.OnStatus));
}
