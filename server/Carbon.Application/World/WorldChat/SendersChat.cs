// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World.WorldChat;

/// <summary>What the chat and the guilds ask of the world a sender is in: who is near them, and their fees.</summary>
/// <param name="chatOf">The chat of the world a connection plays in.</param>
internal sealed class SendersChat(Func<ulong, WorldChatService> chatOf) : INearbyPlayerQuery, IDiamondFeeCollector, IGoldFeeCollector
{
    /// <inheritdoc/>
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) =>
        chatOf(connectionId).CollectNearbyPlayersAsync(connectionId, radius, output);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds) =>
        chatOf(connectionId).TryChargeDiamondsAsync(connectionId, diamonds);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold) =>
        chatOf(connectionId).TryChargeGoldAsync(connectionId, gold);
}
