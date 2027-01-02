// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Common;
using Carbon.Contracts.Adventures.Bounties;

namespace Carbon.App.Hud.Activities.Bounties.Rendering;

/// <summary>What a contract pays and may pay, as the words of its gold, diamonds, ticket and minutes of training. Built when it changes.</summary>
internal sealed class BountyRewardText
{
    private readonly CachedText _gold = new();
    private readonly CachedLabel<(int Version, int Gold)> _single = new();
    private readonly CachedText _diamonds = new();
    private readonly CachedText _tickets = new();
    private readonly CachedText _minutes = new();

    /// <summary>The gold told: the range of the rank, both ends held to the most the server says it pays.</summary>
    public static (int Min, int Max) GoldRange(in BountyContractView c) =>
        (Math.Min(c.TierSpec.MinGold, c.RewardGold), Math.Min(c.TierSpec.MaxGold, c.RewardGold));

    public string Gold(in BountyContractView c)
    {
        (int min, int max) = GoldRange(in c);
        return min == max
            ? _single.Get((GameText.Current.Version, max), static k => GameText.Numbers.Compact((ulong)k.Gold))
            : _gold.Format("bounty.reward_range", TextArg.Compact("min", (ulong)min), TextArg.Compact("max", (ulong)max));
    }

    public string Diamonds(in BountyContractView c)
    {
        BountyTierSpec spec = c.TierSpec;
        return _diamonds.Format("bounty.reward_range", new TextArg("min", spec.MinDiamonds), new TextArg("max", spec.MaxDiamonds));
    }

    public string Ticket(in BountyContractView c) => _tickets.Format("bounty.reward_ticket", new TextArg("count", c.TierSpec.MaxTickets));

    public string Minutes(in BountyContractView c)
    {
        BountyTierSpec spec = c.TierSpec;
        return _minutes.Format("bounty.reward_minutes", new TextArg("min", spec.MinTrainingMinutes), new TextArg("max", spec.MaxTrainingMinutes));
    }
}
