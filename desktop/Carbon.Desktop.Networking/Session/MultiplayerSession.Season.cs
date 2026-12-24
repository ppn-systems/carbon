// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Economy.Seasons;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Networking.Session;

/// <summary>The seasonal event (ADR-109): what the server says runs, and the keeper's exchange.</summary>
public sealed partial class MultiplayerSession
{
    private readonly FireworkShow _fireworks = new(TimeProvider.System);

    /// <inheritdoc/>
    public int CopyFireworks(Span<FireworkView> destination) => _fireworks.Copy(destination);

    private SeasonView _season;
    private FestivalCatalog? _festivals;

    /// <inheritdoc/>
    public SeasonView Season => _season;

    /// <inheritdoc/>
    public FestivalCatalog Festivals => _festivals ?? FestivalCatalog.Embedded;

    /// <inheritdoc/>
    public bool TrySeasonExchange(ulong keeperNetworkId, ushort itemId)
    {
        if (_season.Season == SeasonKind.None || keeperNetworkId == 0UL)
        {
            return false;
        }

        _ = this.SendSeasonExchangeAsync(keeperNetworkId, itemId);
        return true;
    }

    private void OnSeasonStatus(SeasonStatus packet) =>
        _season = new SeasonView(packet.Season, packet.EndsAtUnixSeconds, null);

    private void ResetSeason()
    {
        _season = default;
        _fireworks.Clear();
    }

    private void ApplyFestivals(Carbon.Configuration.Catalog.ConfigCatalog catalog)
    {
        if (!catalog.TryGet(FestivalCatalog.DocumentName, out Carbon.Configuration.Catalog.ConfigCatalogEntry? entry))
        {
            return;
        }

        try
        {
            _festivals = FestivalCatalog.LoadFromJson(System.Text.Encoding.UTF8.GetString(entry.Utf8.Span), _gameData.Items.Rules.ItemCatalog);
        }
        catch (System.IO.InvalidDataException)
        {
            // The previous goods stay.
        }
    }

    private async Task SendSeasonExchangeAsync(ulong keeperNetworkId, ushort itemId)
    {
        using PacketScope<SeasonExchange> lease = PacketFactory<SeasonExchange>.Acquire();
        lease.Value.KeeperNetworkId = keeperNetworkId;
        lease.Value.ItemId = itemId;
        lease.Value.Quantity = 1;
        OpStatus status = await this.RequestFishingAsync(lease.Value, MutationReplies.SeasonExchange).ConfigureAwait(false);
        string key = status switch
        {
            OpStatus.Ok => "season.shop.done",
            OpStatus.Conflict or OpStatus.InventoryFull => "season.shop.no_room",
            OpStatus.OutOfRange => "season.shop.too_far",
            OpStatus.RateLimited => RequestRejections.TooFastKey,
            OpStatus.NotFound => "season.shop.closed",
            OpStatus.Forbidden or OpStatus.Invalid or OpStatus.EnhancementFailed or _ => "season.shop.failed",
        };
        _season = _season with { MessageKey = key };
    }
}
