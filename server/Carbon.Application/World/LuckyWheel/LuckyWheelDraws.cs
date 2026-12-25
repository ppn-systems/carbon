// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>
/// Pays and draws the spins of one world's wheel (ADR-026). The roll stream of a spin comes from the server's secret key of
/// the epoch, the tick, the player and a nonce that steps once per accepted spin. Called under the world lock.
/// </summary>
internal sealed class LuckyWheelDraws(GameplayEntropy entropy, IWorldClock clock)
{
    private ulong _nonce;

    /// <summary>Pays <paramref name="quote"/> from the draft of the bag and draws it for <paramref name="state"/>.</summary>
    public LuckyWheelOutcome PayLocked(in LuckyWheelQuote quote, in InventoryDraft bag, PlayerState state)
    {
        DeterministicRandom random = LuckyWheelRoller.CreateRandom(
            entropy.KeyAt(clock.CurrentTick), clock.CurrentTick, state.Session.PlayerNetworkId, _nonce + 1UL);
        LuckyWheelOutcome outcome = LuckyWheelPayment.Pay(in quote, in bag, state.Wallet, state.IsCreative, ref random);
        if (outcome.Refusal == LuckyWheelRefusal.None)
        {
            _nonce++;
        }

        return outcome;
    }
}
