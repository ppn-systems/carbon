// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Seasons.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Environment;

/// <summary>Seasonal event packets (ADR-109).</summary>
[PacketHandler("Carbon.Seasons")]
public sealed class SeasonHandlers
{
    private readonly IConnectionPort<IWorldSeasonService> _seasons;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="SeasonHandlers"/> class.</summary>
    public SeasonHandlers(IConnectionPort<IWorldSeasonService> seasons, ISessionTransportRegistry transports)
    {
        _seasons = seasons ?? throw new ArgumentNullException(nameof(seasons));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x60C0</c>. Trades event tokens at the festival keeper (ADR-109).</summary>
    [PacketOpcode(AdventureOpCode.ExchangeSeasonTokens)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleExchangeSeasonTokensAsync(IPacketContext<ExchangeSeasonTokens> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.ExchangeSeasonTokens, _seasons, static (seasons, connId, req) =>
            seasons.Resolve(connId).SubmitSeasonExchangeAsync(connId, req.KeeperNetworkId, req.ItemId, req.Quantity));
}
