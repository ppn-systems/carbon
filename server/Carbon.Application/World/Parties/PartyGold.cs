// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Progression.Rewards;

namespace Carbon.Application.World.Parties;

/// <summary>Splits a monster's gold pile among the members near it (ADR-101 D5). Call under the world lock.</summary>
internal sealed class PartyGold(PartyNearby nearby, ICharacterChanges characters, BagReplicator replicator, IWorldClock clock)
{
    /// <summary>
    /// Splits a picked-up pile with the members near it: equal parts, the remainder to the picker. Returns what the picker is
    /// to be credited before their own gems; a member is credited their part with what their own pearls add (ADR-198), and
    /// one whose wallet cannot take it leaves the part to the picker.
    /// </summary>
    public long ShareLocked(PlayerState picker, Vector2 position, long amount)
    {
        PartyShare share = nearby.Collect(picker, position);
        if (share.Count < 2)
        {
            return amount;
        }

        long part = amount / share.Count;
        long kept = amount;
        KillGains whole = picker.KillGains;
        if (part <= 0L || !picker.Wallet.CanReceive(CurrencyKind.Gold, whole.Gold(amount)))
        {
            return amount;
        }

        for (int i = 0; i < share.Count; i++)
        {
            PlayerState member = share[i];
            if (member == picker)
            {
                continue;
            }

            KillGains gains = member.KillGains;
            if (!member.Wallet.TryCredit(CurrencyKind.Gold, gains.Gold(part), CurrencyReason.PartyShare, clock.CurrentTick).IsOk)
            {
                continue;
            }

            member.KillGains = gains;
            kept -= part;
            characters.MarkDirty(member, inventoryChanged: true);
            replicator.StageWallet(member);
        }

        return kept;
    }
}
