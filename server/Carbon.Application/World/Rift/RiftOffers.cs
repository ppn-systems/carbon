// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.World.Rift;

/// <summary>
/// The offers there are, one per party, and which parties are setting out. Every member but <see cref="SetOutDone"/>
/// is called under <see cref="Gate"/>. No world's lock is taken and nobody travels while it is held.
/// </summary>
internal sealed class RiftOffers
{
    private readonly List<RiftOffer> _offers = [];
    private readonly HashSet<long> _settingOut = [];

    public Lock Gate { get; } = new();

    public int CountLocked => _offers.Count;

    public RiftOffer this[int index] => _offers[index];

    /// <summary>Gets whether the party has an offer or is setting out.</summary>
    public bool IsTakenLocked(long partyId)
    {
        foreach (RiftOffer offer in _offers)
        {
            if (offer.PartyId == partyId)
            {
                return true;
            }
        }

        return _settingOut.Contains(partyId);
    }

    /// <summary>
    /// The offer of the party the character is in now, if it lists them: a party they left may still list them.
    /// </summary>
    public RiftOffer? FindLocked(long partyId, Guid characterId, out int self)
    {
        foreach (RiftOffer offer in _offers)
        {
            if (offer.PartyId == partyId && (self = offer.IndexOf(characterId)) >= 0)
            {
                return offer;
            }
        }

        self = -1;
        return null;
    }

    public void AddLocked(RiftOffer offer) => _offers.Add(offer);

    public void RemoveLocked(RiftOffer offer) => _ = _offers.Remove(offer);

    /// <summary>Takes the offer out; its party is setting out until <see cref="SetOutDone"/>.</summary>
    public void SetOutLocked(RiftOffer offer)
    {
        this.RemoveLocked(offer);
        _ = _settingOut.Add(offer.PartyId);
    }

    /// <summary>The party is in its run, or stayed: it can be offered again. Takes <see cref="Gate"/>.</summary>
    public void SetOutDone(long partyId)
    {
        lock (this.Gate)
        {
            _ = _settingOut.Remove(partyId);
        }
    }
}
