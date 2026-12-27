// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;
using Carbon.Maps.Props;

namespace Carbon.Application.World.Props;

/// <summary>
/// One blow on a prop, whether the tick's swing or the harvest key deals it: the strike, the worn slot and news of a prop
/// that took damage. Call under the world lock.
/// </summary>
internal sealed class PropBlow(PropStrikeService strikes, PropChangeNotice notice, BagReplicator replicator)
{
    /// <summary>A prop that took no damage is not told: the caller decides whether it is.</summary>
    public PropStrikeOutcome Deal(PlayerState state, int tileX, int tileY, in MapProp existing, in ItemSlot held)
    {
        PropStrikeOutcome strike = strikes.Strike(state, tileX, tileY, in existing, in held, out ItemSlot? toolWear);
        if (toolWear is not null)
        {
            replicator.StageSlot(state, state.Session.SelectedHotbarSlot);
        }

        if (strike.Damaged)
        {
            notice.Tell(tileX, tileY, strike.Prop.Destructibility.CurrentDurability, strike.Prop.Destructibility.IsDestroyed, strike.Prop.GrowthStage);
        }

        return strike;
    }
}
