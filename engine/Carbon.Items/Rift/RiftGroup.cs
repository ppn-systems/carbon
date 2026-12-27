// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Rift;

/// <summary>
/// Whose rift an offer or a run is (ADR-189 D4): a party, or one character. A rift for one stays that character's own:
/// nothing that happens to a party ends it or adds to it. The default value is nobody's and is never made.
/// </summary>
public readonly record struct RiftGroup
{
    private readonly long _partyId;
    private readonly Guid _characterId;

    private RiftGroup(long partyId, Guid characterId) => (_partyId, _characterId) = (partyId, characterId);

    /// <summary>Gets whether it is a rift for one.</summary>
    public bool IsOfOne => _characterId != Guid.Empty;

    /// <summary>The rift of a party.</summary>
    public static RiftGroup OfParty(long partyId) => new(partyId, Guid.Empty);

    /// <summary>The rift of one character.</summary>
    public static RiftGroup OfOne(Guid characterId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(characterId, Guid.Empty);
        return new RiftGroup(0L, characterId);
    }

    /// <summary>
    /// Gets whether someone may open a rift (ADR-189 D1): anyone in no party, and in a party only its leader. The server
    /// decides by it and the client shows it.
    /// </summary>
    public static bool MayOpen(bool inParty, bool leads) => !inParty || leads;

    /// <summary>
    /// Gets whose rift is opened (ADR-189 D1): the party's when two or more of it were asked, otherwise the opener's own.
    /// </summary>
    /// <param name="opener">Who opens: someone in no party, or the leader of one.</param>
    /// <param name="partyId">The opener's party, or <see langword="null"/>.</param>
    /// <param name="asked">How many are asked, the opener included.</param>
    public static RiftGroup For(Guid opener, long? partyId, int asked) =>
        partyId is { } party && asked >= RiftRules.PartyAgreed ? OfParty(party) : OfOne(opener);

    /// <summary>Gets the party, when the rift is a party's.</summary>
    public bool TryGetParty(out long partyId)
    {
        partyId = _partyId;
        return !this.IsOfOne;
    }

    /// <summary>Gets whether the character, in the party they are in now, belongs to it.</summary>
    public bool Includes(Guid characterId, long? partyNow) => this.IsOfOne ? _characterId == characterId : partyNow == _partyId;

    /// <summary>
    /// Gets whether someone whose offer for one still waits has joined a party since they opened it, which ends the
    /// offer (ADR-189 D4). Leaving a party is not joining one.
    /// </summary>
    public static bool HasJoinedAParty(long? partyAtOpening, long? partyNow) => partyNow is { } party && party != partyAtOpening;

    /// <inheritdoc/>
    public override string ToString() => this.IsOfOne ? $"character {_characterId}" : $"party {_partyId}";
}
