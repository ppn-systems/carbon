// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Carbon.Maps.Building.Structures;

/// <summary>
/// The one rule of whose a built thing is (ADR-204 D5): the heroes of one household are one owner, everybody else owns as
/// themselves. What a member builds, plants, locks or sleeps in is recorded under the owner id of the first member, so
/// that what stood before the household grew is the household's too, and every check of ownership stays a comparison of
/// two ids. A household nobody joined changes nothing. Thread-safe; asking it allocates nothing.
/// </summary>
public sealed class Household
{
    /// <summary>The most heroes of one household.</summary>
    public const int MaxHeroes = 5;

    private readonly ConcurrentDictionary<Guid, byte> _members = new();
    private readonly Lock _gate = new();
    private ulong _ownerId;

    /// <summary>Takes a hero into the household. The first to join gives it its owner id, so join the oldest first.</summary>
    /// <param name="characterId">The hero.</param>
    public void Join(Guid characterId)
    {
        lock (_gate)
        {
            if (_members.IsEmpty)
            {
                _ownerId = StructureOwners.OwnerIdOf(characterId);
            }

            _members[characterId] = 0;
        }
    }

    /// <summary>Gets whether the hero has joined.</summary>
    /// <param name="characterId">The hero.</param>
    public bool Includes(Guid characterId) => _members.ContainsKey(characterId);

    /// <summary>Gets the owner id under which the hero owns: the household's for a member, else the hero's own.</summary>
    /// <param name="characterId">The hero.</param>
    public ulong OwnerOf(Guid characterId) =>
        _members.ContainsKey(characterId) ? _ownerId : StructureOwners.OwnerIdOf(characterId);
}
