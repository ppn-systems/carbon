// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Combat.War;

/// <summary>Who signed up to fight in one war, per side and in order.</summary>
public sealed class GuildWarSignUpSheet
{
    private readonly GuildWar _war;
    private readonly List<Guid>[] _sides = [new(GuildWarRules.MaxPerSide), new(GuildWarRules.MaxPerSide)];

    private readonly ReadOnlyCollection<Guid>[] _views;

    internal GuildWarSignUpSheet(GuildWar war)
    {
        _war = war;
        _views = [_sides[0].AsReadOnly(), _sides[1].AsReadOnly()];
    }

    /// <summary>Gets the characters of a side, in the order they signed up.</summary>
    public ReadOnlyCollection<Guid> Of(int side) => _views[side];

    /// <summary>Gets whether a character is on the list of a side.</summary>
    public bool Contains(int side, Guid characterId) => _sides[side].Contains(characterId);

    /// <summary>
    /// Signs a member up while the sign-up is open. <paramref name="refusal"/> stays <see cref="GuildWarResult.None"/> for
    /// a character who is already on the list.
    /// </summary>
    /// <returns><see langword="true"/> when the list changed.</returns>
    public bool Add(int side, Guid characterId, long joinedUnixSeconds, long nowUnixSeconds, out GuildWarResult refusal)
    {
        refusal = GuildWarResult.None;
        if (_war.Phase != GuildWarPhase.SignUp)
        {
            refusal = GuildWarResult.NotFound;
        }
        else if (_sides[side].Contains(characterId))
        {
            return false;
        }
        else if (!GuildWarRules.HasWaited(joinedUnixSeconds, nowUnixSeconds))
        {
            refusal = GuildWarResult.TooNew;
        }
        else if (_sides[side].Count >= GuildWarRules.MaxPerSide)
        {
            refusal = GuildWarResult.TeamFull;
        }
        else
        {
            _sides[side].Add(characterId);
            return true;
        }

        return false;
    }

    /// <summary>Takes a name back while the sign-up is open.</summary>
    public bool Withdraw(int side, Guid characterId) => _war.Phase == GuildWarPhase.SignUp && _sides[side].Remove(characterId);

    /// <summary>Strikes a character off at any time: they left the guild, went offline or walked off the field.</summary>
    public bool StrikeOff(int side, Guid characterId) => _sides[side].Remove(characterId);

    // The first of the list are on their way; the rest are left over.
    internal void Field(int side, int keep, GuildWarTravellers travellers, List<Guid> surplus)
    {
        List<Guid> signedUp = _sides[side];
        for (int i = 0; i < signedUp.Count; i++)
        {
            if (i < keep)
            {
                travellers.Expect(signedUp[i], side);
            }
            else
            {
                surplus.Add(signedUp[i]);
            }
        }

        signedUp.RemoveRange(keep, signedUp.Count - keep);
    }
}
