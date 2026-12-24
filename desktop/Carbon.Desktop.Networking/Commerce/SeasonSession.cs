// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Networking.Session;
using Carbon.Economy.Seasons;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Commerce;

/// <summary>The seasonal event (ADR-109): what the server says runs, its fireworks, and the keeper's exchange.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="items">The synced items, which the festival goods refer to.</param>
internal sealed class SeasonSession(Func<TcpSession?> tcp, SyncedItemCatalog items)
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly FireworkShow _fireworks = new(TimeProvider.System);
    private SeasonView _season;
    private FestivalCatalog? _festivals;

    /// <summary>Gets the running season.</summary>
    public SeasonView View => _season;

    /// <summary>Gets the festival goods.</summary>
    public FestivalCatalog Festivals => _festivals ?? FestivalCatalog.Embedded;

    /// <summary>Copies the fireworks still in the air.</summary>
    public int CopyFireworks(Span<FireworkView> destination) => _fireworks.Copy(destination);

    /// <summary>Adds a firework somebody lit.</summary>
    public void AddFirework(Vector2 position, byte firework) => _fireworks.Add(position, firework);

    /// <summary>Asks the keeper for <paramref name="quantity"/> of an item; the answer shows in <see cref="View"/>.</summary>
    public bool TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity = 1)
    {
        if (_season.Season == SeasonKind.None || keeperNetworkId == 0UL)
        {
            return false;
        }

        _ = this.SendExchangeAsync(keeperNetworkId, itemId, quantity);
        return true;
    }

    /// <summary>Follows the server's season.</summary>
    public void OnStatus(SeasonStatus packet) =>
        _season = new SeasonView(packet.Season, packet.EndsAtUnixSeconds, null, _season.Answer);

    /// <summary>Forgets the season and its fireworks.</summary>
    public void Reset()
    {
        _season = default;
        _fireworks.Clear();
    }

    /// <summary>Takes the festival goods of a new catalog.</summary>
    public void ApplyConfig(ConfigCatalog catalog)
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

    private async Task SendExchangeAsync(ulong keeperNetworkId, ushort itemId, ushort quantity)
    {
        using PacketScope<SeasonExchange> lease = PacketFactory<SeasonExchange>.Acquire();
        lease.Value.KeeperNetworkId = keeperNetworkId;
        lease.Value.ItemId = itemId;
        lease.Value.Quantity = quantity;
        OpStatus status = await MutationRequests.SendAsync(_tcp(), lease.Value, MutationReplies.SeasonExchange).ConfigureAwait(false);
        string key = status switch
        {
            OpStatus.Ok => "season.shop.done",
            OpStatus.Conflict or OpStatus.InventoryFull => "season.shop.no_room",
            OpStatus.OutOfRange => "season.shop.too_far",
            OpStatus.RateLimited => RequestRejections.TooFastKey,
            OpStatus.NotFound => "season.shop.closed",
            OpStatus.Forbidden or OpStatus.Invalid or OpStatus.EnhancementFailed or _ => "season.shop.failed",
        };
        _season = _season with { MessageKey = key, Answer = _season.Answer + 1 };
    }
}
