// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Items.Containers;
using Carbon.Maps.Farming;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>What a ripe crop gives: how much produce, and whether a second seed. Call under the world lock.</summary>
internal sealed class HarvestRoll
{
    private readonly FarmingOddsDocument _odds;
    private readonly GameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private ulong _nonce;

    public HarvestRoll(FarmingOddsDocument odds, GameplayEntropy entropy, IWorldClock clock)
    {
        _odds = odds;
        _entropy = entropy;
        _clock = clock;
    }

    public (ItemSlot Crops, ItemSlot Seeds) Roll(ulong playerNetworkId, uint produceId, uint seedId)
    {
        DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick)
            .CreateRandom(GameplayDomain.Farming, _clock.CurrentTick, playerNetworkId, ++_nonce);
        ItemSlot crops = new(produceId, random.NextInt(_odds.ProduceMin, _odds.ProduceMax + 1));
        ItemSlot seeds = new(seedId, random.NextInt(0, 100) < _odds.BonusSeedPercent ? 2 : 1);
        return (crops, seeds);
    }
}
