// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Items.Harvesting;

namespace Carbon.Application.World.Props;

/// <summary>What breaking a prop brings the one who broke it: saving, the harvest counted, experience.</summary>
internal sealed class PropHarvestReward
{
    private readonly Action<PlayerState> _save;
    private readonly Action<PlayerState> _countHarvest;
    private readonly Action<PlayerState, uint> _grantExperience;

    /// <summary>Initializes a new instance of the <see cref="PropHarvestReward"/> class.</summary>
    /// <param name="save">Has the character saved together with the chunk that no longer holds the prop.</param>
    /// <param name="countHarvest">Counts a harvest towards the achievements (ADR-108).</param>
    /// <param name="grantExperience">Grants experience.</param>
    public PropHarvestReward(Action<PlayerState> save, Action<PlayerState> countHarvest, Action<PlayerState, uint> grantExperience)
    {
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _countHarvest = countHarvest ?? throw new ArgumentNullException(nameof(countHarvest));
        _grantExperience = grantExperience ?? throw new ArgumentNullException(nameof(grantExperience));
    }

    /// <summary>A prop broke, before anything of it is on the ground.</summary>
    public void Broke(PlayerState state, in BrokenProp prop)
    {
        _save(state);
        if (PropYield.IsHarvest(in prop))
        {
            _countHarvest(state);
        }
    }

    /// <summary>Grants the experience of what the prop yielded, if any.</summary>
    public void Earn(PlayerState state, uint experience)
    {
        if (experience > 0U)
        {
            _grantExperience(state, experience);
        }
    }
}
