// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift.Offers;

/// <summary>
/// The offers there are, one per group, and which groups are setting out. Every member but <see cref="SetOutDone"/>
/// is called under <see cref="Gate"/>. No world's lock is taken and nobody travels while it is held.
/// </summary>
internal sealed class RiftOffers
{
    private readonly List<RiftOffer> _offers = [];
    // A group setting out, and who opened its rift.
    private readonly Dictionary<RiftGroup, Guid> _settingOut = [];

    public Lock Gate { get; } = new();

    public int CountLocked => _offers.Count;

    public RiftOffer this[int index] => _offers[index];

    /// <summary>
    /// Gets whether the group, or the one who opens, has an offer or is setting out: nobody opens two at a time.
    /// </summary>
    public bool IsTakenLocked(RiftGroup group, Guid opener)
    {
        foreach (RiftOffer offer in _offers)
        {
            if (offer.Group == group || offer.LeaderId == opener)
            {
                return true;
            }
        }

        foreach (KeyValuePair<RiftGroup, Guid> going in _settingOut)
        {
            if (going.Key == group || going.Value == opener)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The offer that lists the character and is theirs now: that of the party they are in, or their own for one. A party
    /// they left may still list them.
    /// </summary>
    public RiftOffer? FindLocked(Guid characterId, long? partyNow, out int self)
    {
        RiftOffer? own = null;
        int place = -1;
        foreach (RiftOffer offer in _offers)
        {
            int index = offer.Group.Includes(characterId, partyNow) ? offer.IndexOf(characterId) : -1;
            if (index < 0)
            {
                continue;
            }

            (own, place) = (offer, index);
            if (!offer.Group.IsOfOne)
            {
                break;
            }
        }

        self = place;
        return own;
    }

    public void AddLocked(RiftOffer offer) => _offers.Add(offer);

    public void RemoveLocked(RiftOffer offer) => _ = _offers.Remove(offer);

    /// <summary>Takes the offer out; its group is setting out until <see cref="SetOutDone"/>.</summary>
    public void SetOutLocked(RiftOffer offer)
    {
        this.RemoveLocked(offer);
        _settingOut[offer.Group] = offer.LeaderId;
    }

    /// <summary>The group is in its run, or stayed: it can be offered again. Takes <see cref="Gate"/>.</summary>
    public void SetOutDone(RiftGroup group)
    {
        lock (this.Gate)
        {
            _ = _settingOut.Remove(group);
        }
    }
}
