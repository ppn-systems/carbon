// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Biomes;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>The client side of waystones and shrines (ADR-126): sends the commands and follows the answers.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="worldId">The world the player is in.</param>
/// <param name="notify">Queues a notice for the HUD; called from any thread.</param>
/// <param name="began">Starts the player's own act on a tile.</param>
internal sealed class TravelSession(Func<TcpSession?> tcp, Func<string> worldId, Action<HudNotice> notify, Action<PlayerAct, int, int> began) : SessionFeature
{
    private readonly Action<PlayerAct, int, int> _began = began ?? throw new ArgumentNullException(nameof(began));
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Func<string> _worldId = worldId ?? throw new ArgumentNullException(nameof(worldId));
    private readonly Action<HudNotice> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly Lock _gate = new();
    private WaystoneView _waystones;
    private ShrineView _shrines;

    /// <summary>Gets the last waystone answer.</summary>
    public WaystoneView Waystones
    {
        get
        {
            lock (_gate)
            {
                return _waystones;
            }
        }
    }

    /// <summary>Gets the shrines used today.</summary>
    public ShrineView Shrines
    {
        get
        {
            lock (_gate)
            {
                return _shrines;
            }
        }
    }

    public bool TrySendWaystoneCommand(WaystoneCommandKind kind, int tileX, int tileY, string name)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendWaystoneAsync(session, kind, tileX, tileY, name);
        return true;
    }

    public bool TryPray(int tileX, int tileY)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _began(PlayerAct.Kneel, tileX, tileY);
        _ = SendPrayAsync(session, tileX, tileY);
        return true;
    }

    /// <summary>Takes a list. A refused command keeps the entries already shown.</summary>
    public void OnWaystoneList(WaystoneList packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        WaystoneDestinationView[]? entries = null;
        if (packet.Status == OpStatus.Ok)
        {
            entries = new WaystoneDestinationView[packet.Ids.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                entries[i] = new WaystoneDestinationView(
                    packet.Ids[i],
                    packet.Names[i],
                    (WaystoneDestinationKind)packet.Kinds[i],
                    packet.WorldIds[i],
                    packet.TileXs[i],
                    packet.TileYs[i],
                    (BiomeKind)packet.Biomes[i]);
            }

            WaystoneRows.Sort(entries, _worldId(), packet.TileX, packet.TileY);
        }

        lock (_gate)
        {
            bool sameStone = packet.TileX == _waystones.TileX && packet.TileY == _waystones.TileY;
            _waystones = new WaystoneView(
                _waystones.Serial + 1U,
                packet.Status,
                packet.TileX,
                packet.TileY,
                entries ?? (sameStone ? _waystones.Entries : null));
        }
    }

    public void OnShrineStatus(ShrineStatus packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            _shrines = new ShrineView(packet.TileXs, packet.TileYs);
        }

        // The blessing itself shows with the status effects; these lines say what became of the prayer.
        switch (packet.Phase)
        {
            case ShrinePhase.Praying:
                _notify(HudNotice.Info(GameText.Get("shrine.praying")));
                break;
            case ShrinePhase.Blessed:
                _notify(HudNotice.Success(GameText.Get("shrine.blessed")));
                break;
            case ShrinePhase.Interrupted:
                _notify(HudNotice.Info(GameText.Get("shrine.interrupted")));
                break;
            case ShrinePhase.Snapshot:
            default:
                break;
        }
    }

    /// <summary>Forgets everything: the connection, the character or the world is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            // The serial stays, so the first answer of the next connection still reads as new.
            _waystones = new WaystoneView(_waystones.Serial, OpStatus.Ok, 0, 0, null);
            _shrines = default;
        }
    }

    private static async Task SendWaystoneAsync(TcpSession session, WaystoneCommandKind kind, int tileX, int tileY, string name)
    {
        try
        {
            using PacketScope<WaystoneCommand> lease = PacketFactory<WaystoneCommand>.Acquire();
            WaystoneCommand command = lease.Value;
            command.Kind = kind;
            command.TileX = tileX;
            command.TileY = tileY;
            command.Name = name;
            await session.SendAsync(command, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A lost connection is reported by the session itself; the window can simply be asked again.
        }
    }

    private static async Task SendPrayAsync(TcpSession session, int tileX, int tileY)
    {
        try
        {
            using PacketScope<ShrinePray> lease = PacketFactory<ShrinePray>.Acquire();
            ShrinePray command = lease.Value;
            command.TileX = tileX;
            command.TileY = tileY;
            await session.SendAsync(command, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // As above: the interact key can be pressed again.
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<WaystoneList>(this.OnWaystoneList));
        subscriptions.Add(tcp.On<ShrineStatus>(this.OnShrineStatus));
    }

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();
}
