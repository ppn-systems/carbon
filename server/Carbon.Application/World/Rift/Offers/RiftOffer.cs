// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift.Offers;

/// <summary>
/// A rift offered to a party or to one character and not yet started (ADR-106 D1, D5, ADR-189): who was asked, what each answered and what it comes
/// to. It needs no world and no lock of its own; call it under the lock of the offers.
/// </summary>
internal sealed class RiftOffer
{
    private readonly RiftCandidate[] _members;
    private RiftVerdict _verdict;

    public RiftOffer(
        RiftGroup group, Guid leaderId, int tier, (RiftModifier First, RiftModifier Second) rules, ulong expiresTick,
        IReadOnlyList<RiftCandidate> members, long? partyAtOpening)
    {
        this.Group = group;
        this.PartyAtOpening = partyAtOpening;
        this.LeaderId = leaderId;
        this.Tier = tier;
        (this.First, this.Second) = rules;
        this.ExpiresTick = expiresTick;
        _members = [.. members];
    }

    /// <summary>Gets whose rift it is.</summary>
    public RiftGroup Group { get; }

    /// <summary>Gets the party the opener was in when they opened it, or <see langword="null"/>.</summary>
    public long? PartyAtOpening { get; }

    public Guid LeaderId { get; }

    public int Tier { get; }

    public RiftModifier First { get; }

    public RiftModifier Second { get; }

    public ulong ExpiresTick { get; }

    /// <summary>Gets how many were asked, the leader included.</summary>
    public int Count => _members.Length;

    public RiftCandidate this[int index] => _members[index];

    /// <summary>Gets where the character stands among those asked, or -1.</summary>
    public int IndexOf(Guid characterId)
    {
        for (int i = 0; i < _members.Length; i++)
        {
            if (_members[i].CharacterId == characterId)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The member is in Skyhaven on this connection, or gone (0). Another one than they agreed on has to agree again.</summary>
    public void Seen(Guid characterId, ulong connectionId)
    {
        int i = this.IndexOf(characterId);
        if (i < 0)
        {
            return;
        }

        RiftCandidate member = _members[i];
        ulong agreedOn = member.AgreedOn == connectionId ? member.AgreedOn : 0UL;
        _members[i] = member with { ConnectionId = connectionId, AgreedOn = agreedOn };
    }

    public void Agree(Guid characterId, ulong connectionId)
    {
        int i = this.IndexOf(characterId);
        if (i >= 0)
        {
            _members[i] = _members[i] with { ConnectionId = connectionId, AgreedOn = connectionId, HasDeclined = false };
        }
    }

    /// <summary>The leader's no calls the offer off; a member's counts as their answer.</summary>
    public void Decline(Guid characterId, ulong connectionId)
    {
        int i = this.IndexOf(characterId);
        if (i < 0)
        {
            return;
        }

        if (characterId == this.LeaderId)
        {
            this.CallOff(RiftEndReason.Cancelled);
            return;
        }

        _members[i] = _members[i] with { ConnectionId = connectionId, AgreedOn = 0UL, HasDeclined = true };
    }

    /// <summary>Ends the offer for a reason from outside; a verdict that stands is not changed.</summary>
    public void CallOff(RiftEndReason reason)
    {
        if (_verdict.Decision == RiftDecision.Wait)
        {
            _verdict = new RiftVerdict(RiftDecision.Over, reason);
        }
    }

    /// <summary>
    /// Gets what the offer comes to at this tick: it starts when four have agreed, or when everyone who can still answer
    /// has, or when the time is up, with as many agreed as <see cref="RiftRules.AgreedNeeded"/>. A verdict other than to
    /// wait stands for good.
    /// </summary>
    public RiftVerdict Judge(ulong now)
    {
        if (_verdict.Decision != RiftDecision.Wait)
        {
            return _verdict;
        }

        int agreed = 0;
        bool allAnswered = true;
        foreach (RiftCandidate member in _members)
        {
            agreed += member.HasAgreed ? 1 : 0;

            // A member who was asked and is gone has answered; the leader was not asked, and one alone is its leader.
            allAnswered &= member.HasAgreed || member.HasDeclined || (member.ConnectionId == 0UL && member.CharacterId != this.LeaderId);
        }

        bool closed = allAnswered || now >= this.ExpiresTick;
        if (agreed >= RiftRules.MaxMembers || (closed && agreed >= RiftRules.AgreedNeeded(_members.Length)))
        {
            _verdict = new RiftVerdict(RiftDecision.Start);
        }
        else if (closed)
        {
            _verdict = new RiftVerdict(RiftDecision.Over, RiftEndReason.Cancelled);
        }

        return _verdict;
    }
}
