// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Characters;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.Identity;

/// <summary>
/// Which account is the household of a local world (ADR-204 D1, D5): the owner's, and no other. It may have several
/// heroes, except in a world of one life, and they are one owner of what is built. A server has no household.
/// </summary>
/// <param name="accounts">Where the account is read.</param>
/// <param name="door">Says whether this is a local world and which name is its owner's.</param>
/// <param name="household">Who owns as one, shared with the worlds.</param>
/// <param name="oneLife">Whether the world gives one life, which keeps one hero.</param>
public sealed class HouseholdHeroes(IAccountStore accounts, IWorldDoor door, Household household, bool oneLife)
{
    /// <summary>Gets whether the heroes of the account are the household's.</summary>
    public async Task<bool> IsHouseholdAsync(Guid accountId, CancellationToken ct = default) =>
        door.IsLocalWorld &&
        await accounts.FindStoredByIdAsync(accountId, ct).ConfigureAwait(false) is { } account &&
        door.IsOwnerName(account.Username);

    /// <summary>Gets how many heroes the account may have.</summary>
    public int Allowed(bool isHousehold) => isHousehold && !oneLife ? Household.MaxHeroes : 1;

    /// <summary>Takes the heroes of the household in, the first of them first.</summary>
    public void TakeIn(IReadOnlyList<CharacterRecord> heroes)
    {
        ArgumentNullException.ThrowIfNull(heroes);
        for (int i = 0; i < heroes.Count; i++)
        {
            if ((heroes[i].Flags & CharacterTraits.LaterHero) == 0)
            {
                household.Join(heroes[i].Id);
            }
        }

        for (int i = 0; i < heroes.Count; i++)
        {
            household.Join(heroes[i].Id);
        }
    }
}
