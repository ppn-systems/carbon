// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Shrines.C2S;
using Carbon.Contracts.Maps.Shrines.S2C;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.C2S;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Maps.Biomes;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.World.Lifecycle;

/// <summary>The client side of waystones and shrines (ADR-126): sends the commands and follows the answers.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="worldId">The world the player is in.</param>
/// <param name="notify">Queues a notice for the HUD; called from any thread.</param>
/// <param name="began">Starts the player's own act on a tile.</param>
internal sealed class TravelSession(Func<TcpSession?> tcp, Func<string> worldId, Action<HudNotice> notify, Action<PlayerAct, int, int> began) : SessionFeature, ITravelSession
{
    private readonly Action<PlayerAct, int, int> _began = began ?? throw new ArgumentNullException(nameof(began));
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly Func<string> _worldId = worldId ?? throw new ArgumentNullException(nameof(worldId));
    private readonly Action<HudNotice> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly Lock _gate = new();
    private WaystoneView _waystones;
    private ShrineView _shrines;
    private JourneyView _journey;

    /// <inheritdoc/>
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

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public JourneyView Journey
    {
        get
        {
            lock (_gate)
            {
                return _journey;
            }
        }
    }

    /// <inheritdoc/>
    public bool TryListWaystones(int tileX, int tileY) => this.Ask<ListWaystones>(p => (p.TileX, p.TileY) = (tileX, tileY));

    /// <inheritdoc/>
    public bool TryRenameWaystone(int tileX, int tileY, string name) =>
        this.Ask<RenameWaystone>(p => (p.TileX, p.TileY, p.Name) = (tileX, tileY, name));

    private bool Ask<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Action<TPacket> fill)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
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
    public void OnListWaystonesReply(ListWaystonesReply packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        WaystoneDestinationView[]? entries = null;
        if (packet.Status == OpStatus.Ok)
        {
            entries = new WaystoneDestinationView[packet.Destinations.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                WaystoneWire row = packet.Destinations[i];
                entries[i] = new WaystoneDestinationView(row.Id, row.Name, row.Kind, row.WorldId, row.TileX, row.TileY, (BiomeKind)row.Biome);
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

    public void OnShrineChangedEvent(ShrineChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            _shrines = new ShrineView(packet.Used);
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

    /// <summary>Takes the news of the player's own journey; a refused or broken one says why.</summary>
    public void OnJourneyChangedEvent(JourneyChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            _journey = packet.Phase == JourneyPhase.Begun
                ? new JourneyView(_journey.Serial + 1U, true, packet.Kind, packet.Goal, packet.GoalId, packet.Milliseconds)
                // A second asking is refused while the first one runs on.
                : packet.Stop == JourneyStop.Busy ? _journey : _journey with { Preparing = false };
        }

        if (packet.Phase is JourneyPhase.Broken or JourneyPhase.Refused)
        {
            _notify(JourneyNotices.Of(packet.Phase, packet.Stop, packet.Milliseconds));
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
            _journey = new JourneyView(_journey.Serial, false, default, default, 0UL, 0U);
        }
    }

    /// <summary>
    /// Forgets the journey being prepared: the hero was moved to another world, whether or not by that journey. The
    /// waystones and shrines stay.
    /// </summary>
    public void ForgetPreparation()
    {
        lock (_gate)
        {
            _journey = _journey with { Preparing = false };
        }
    }

    private static async Task SendPrayAsync(TcpSession session, int tileX, int tileY)
    {
        try
        {
            using PacketScope<PrayAtShrine> lease = PacketFactory<PrayAtShrine>.Acquire();
            PrayAtShrine command = lease.Value;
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
        subscriptions.Add(tcp.On<ListWaystonesReply>(this.OnListWaystonesReply));
        subscriptions.Add(tcp.On<ShrineChangedEvent>(this.OnShrineChangedEvent));
        subscriptions.Add(tcp.On<JourneyChangedEvent>(this.OnJourneyChangedEvent));
    }
}
