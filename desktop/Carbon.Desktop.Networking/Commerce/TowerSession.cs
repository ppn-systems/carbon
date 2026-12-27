// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Towers;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Generators;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Commerce;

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
    public bool TrySend(TowerAction action, ulong npcNetworkId, byte floor)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        lock (_gate)
        {
            _view = _view with { Error = TowerError.None };
        }

        _ = SendAsync(session, action, npcNetworkId, floor);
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
                        RewardGolds = Golds(packet.Rewards),
                        RewardItemIds = ItemIds(packet.Rewards),
                        RewardItemCounts = ItemCounts(packet.Rewards),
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

    private static int[] Golds(TowerRewardWire[] rewards)
    {
        int[] golds = new int[rewards.Length];
        for (int i = 0; i < golds.Length; i++)
        {
            golds[i] = rewards[i].Gold;
        }

        return golds;
    }

    private static ushort[] ItemIds(TowerRewardWire[] rewards)
    {
        ushort[] ids = new ushort[rewards.Length * 2];
        for (int i = 0; i < rewards.Length; i++)
        {
            ids[i * 2] = rewards[i].FirstItemId;
            ids[(i * 2) + 1] = rewards[i].SecondItemId;
        }

        return ids;
    }

    private static ushort[] ItemCounts(TowerRewardWire[] rewards)
    {
        ushort[] counts = new ushort[rewards.Length * 2];
        for (int i = 0; i < rewards.Length; i++)
        {
            counts[i * 2] = rewards[i].FirstItemCount;
            counts[(i * 2) + 1] = rewards[i].SecondItemCount;
        }

        return counts;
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

    private static async Task SendAsync(TcpSession session, TowerAction action, ulong npcNetworkId, byte floor)
    {
        try
        {
            using PacketScope<TowerCommand> lease = PacketFactory<TowerCommand>.Acquire();
            TowerCommand command = lease.Value;
            command.Action = action;
            command.NpcNetworkId = npcNetworkId;
            command.Floor = floor;
            await session.SendAsync(command, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A lost connection is reported by the session itself; the window can simply be asked again.
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<TowerChangedEvent>(this.OnStatus));
}
