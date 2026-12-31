// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Adventures.Seasons.C2S;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Economy.Seasons;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Activities;

/// <summary>The seasonal event (ADR-109): what the server says runs, its fireworks, and the keeper's exchange.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="items">The synced items, which the festival goods refer to.</param>
/// <param name="time">The clock the fireworks fly on; the machine's when omitted.</param>
internal sealed class SeasonSession(Func<TcpSession?> tcp, SyncedItemCatalog items, TimeProvider? time = null) : SessionFeature, ISeasonSession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly FireworkShow _fireworks = new(time ?? TimeProvider.System);
    private readonly Lock _gate = new();
    private SeasonView _season;
    private int _generation; // moves when the season is replaced or forgotten, so that a late answer finds it
    private FestivalCatalog? _festivals;

    /// <summary>Gets the running season.</summary>
    public SeasonView View
    {
        get
        {
            lock (_gate)
            {
                return _season;
            }
        }
    }

    /// <summary>Gets the festival goods.</summary>
    public FestivalCatalog Festivals => _festivals ?? FestivalCatalog.Embedded;

    /// <summary>Copies the fireworks still in the air.</summary>
    public int CopyFireworks(Span<FireworkView> destination) => _fireworks.Copy(destination);

    /// <summary>Adds a firework somebody lit.</summary>
    public void AddFirework(Vector2 position, byte firework) => _fireworks.Add(position, firework);

    /// <summary>Asks the keeper for <paramref name="quantity"/> of an item; the answer shows in <see cref="View"/>.</summary>
    public bool TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity = 1)
    {
        int asked;
        lock (_gate)
        {
            if (_season.Season == SeasonKind.None || keeperNetworkId == 0UL)
            {
                return false;
            }

            asked = _generation;
        }

        _ = this.SendExchangeAsync(asked, keeperNetworkId, itemId, quantity);
        return true;
    }

    /// <summary>Follows the server's season.</summary>
    public void OnStatus(SeasonChangedEvent packet)
    {
        lock (_gate)
        {
            if (packet.Season != _season.Season || packet.EndsAtUnixMs / 1000L != _season.EndsAtUnixSeconds)
            {
                _generation++;
            }

            _season = new SeasonView(packet.Season, packet.EndsAtUnixMs / 1000L, null, _season.Answer);
        }
    }

    /// <summary>Forgets the season and its fireworks.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _generation++;
            _season = default;
        }

        _fireworks.Clear();
    }

    /// <inheritdoc/>
    public override void OnConfigApplied(ConfigCatalog catalog)
    {
        if (!catalog.TryGet(FestivalCatalog.DocumentName, out ConfigCatalogEntry? entry))
        {
            return;
        }

        try
        {
            _festivals = FestivalCatalog.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span), _items.Rules.ItemCatalog);
        }
        catch (InvalidDataException)
        {
            // The previous goods stay.
        }
    }

    private async Task SendExchangeAsync(int asked, ulong keeperNetworkId, ushort itemId, ushort quantity)
    {
        using PacketScope<ExchangeSeasonTokens> lease = PacketFactory<ExchangeSeasonTokens>.Acquire();
        lease.Value.KeeperNetworkId = keeperNetworkId;
        lease.Value.ItemId = itemId;
        lease.Value.Quantity = quantity;
        OpStatus status = await MutationRequests.SendAsync(_tcp(), lease.Value, MutationReplies.ExchangeSeasonTokens).ConfigureAwait(false);
        string key = status switch
        {
            OpStatus.Ok => "season.shop.done",
            OpStatus.Conflict or OpStatus.InventoryFull => "season.shop.no_room",
            OpStatus.OutOfRange => "season.shop.too_far",
            OpStatus.RateLimited => RequestRejections.TooFastKey,
            OpStatus.NotFound => "season.shop.closed",
            OpStatus.Forbidden or OpStatus.Invalid or OpStatus.EnhancementFailed or _ => "season.shop.failed",
        };
        lock (_gate)
        {
            if (asked == _generation)
            {
                _season = _season with { MessageKey = key, Answer = _season.Answer + 1 };
            }
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<SeasonChangedEvent>(this.OnStatus));
}
