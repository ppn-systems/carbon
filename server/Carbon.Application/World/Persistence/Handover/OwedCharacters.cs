// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// The characters that left this world and whose save it still owes: each is committed with what it exchanged items with,
/// so its bag never runs ahead of that (ADR-103 D9). Until then no other world saves it. Call under the world lock.
/// </summary>
internal sealed class OwedCharacters : ICharacterDebts
{
    private readonly FarmPlotBook? _plots;
    private readonly CharacterSaveHolds _holds;
    private readonly CharacterSaveQueue _saves;
    private readonly PlayerRegistry _players;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly UnstoredEarnings _earnings;
    private readonly Dictionary<Guid, CharacterRecord> _owed = [];

    /// <param name="plots">The plots whose unsaved rows owe a leaver, or null where plots are not stored.</param>
    /// <param name="holds">What this world alone may save.</param>
    /// <param name="saves">The records waiting to be saved.</param>
    /// <param name="players">The players in this world.</param>
    /// <param name="flusher">The batch of a world save.</param>
    /// <param name="earnings">What must be stored before a bag, else the leaver is owed here.</param>
    public OwedCharacters(
        FarmPlotBook? plots, CharacterSaveHolds holds, CharacterSaveQueue saves, PlayerRegistry players, WorldPersistenceFlusher flusher,
        UnstoredEarnings earnings)
    {
        _earnings = earnings;
        _plots = plots;
        _holds = holds;
        _saves = saves;
        _players = players;
        _flusher = flusher;
    }

    /// <summary>Gets whether any character is owed a save.</summary>
    public bool Any => _owed.Count > 0;

    /// <summary>Gets the characters that are owed a save.</summary>
    public Dictionary<Guid, CharacterRecord>.KeyCollection Ids => _owed.Keys;

    /// <summary>Set while a save that carries plots is running.</summary>
    public bool PlotsSaving { private get; set; }

    public bool Owes(Guid characterId) => _owed.ContainsKey(characterId);

    /// <summary>A record handed over again replaces the owed one; a new one is owed if plots are unsaved.</summary>
    public void HoldTransfer(CharacterRecord character)
    {
        if (this.Owes(character.Id))
        {
            _owed[character.Id] = character;
        }
        else
        {
            this.OweUnsaved(character);
        }
    }

    /// <summary>
    /// A character that leaves while plots or its earnings are unsaved, or before what it exchanged items with is saved, is
    /// saved with them, as in a flush.
    /// </summary>
    public void OweUnsaved(CharacterRecord character, bool exchanged = false)
    {
        if (exchanged || _earnings.Has(character.Id) || (_plots is not null && (_plots.HasChanges || this.PlotsSaving)))
        {
            _owed[character.Id] = character;
            _holds.Owe(character.Id);
        }
    }

    /// <summary>The character left again while still owed here: what it left with replaces the owed record.</summary>
    public void Replace(CharacterRecord character)
    {
        if (this.Owes(character.Id))
        {
            _owed[character.Id] = character;
        }
    }

    /// <summary>Call under the lock that collected the batch: an owed character in it is written as owed then, or newer.</summary>
    public void Cover(WorldPersistenceFlusher.FlushBatch batch)
    {
        foreach ((Guid id, CharacterRecord left) in _owed)
        {
            if (batch.Characters.Exists(c => c.Id == id))
            {
                batch.CoveredOwed.Add(left);
            }
        }
    }

    /// <summary>
    /// Adds the owed records to the batch by hand: their characters have left. One whose earnings were not stored waits, and
    /// so do its plots. Returns the added records.
    /// </summary>
    public List<CharacterRecord> AddTo(WorldPersistenceFlusher.FlushBatch batch, IReadOnlySet<Guid> unstored, bool holdAll)
    {
        List<CharacterRecord> added = [];
        HashSet<Guid> waiting = [];

        // A record held back for its earnings since it was collected is not written by this batch.
        _ = batch.CoveredOwed.RemoveAll(o => !batch.Characters.Exists(c => c.Id == o.Id));
        foreach ((Guid id, CharacterRecord left) in _owed)
        {
            if (holdAll || unstored.Contains(id))
            {
                _ = waiting.Add(id);
            }
            else if (batch.Characters.Find(c => c.Id == id) is not { } collected)
            {
                // What was earned since the save was collected waits too.
                if (_earnings.Has(id))
                {
                    _ = waiting.Add(id);
                    continue;
                }

                // Back in this world, the live state is the newer one.
                added.Add(_saves.TryGetPending(_players.Everyone.Values, id, out CharacterRecord? live) ? live! : left);
                batch.CoveredOwed.Add(left);
            }
            else if (ReferenceEquals(collected, left))
            {
                batch.CoveredOwed.Add(left);
            }
        }

        _flusher.HoldBackPlotsLocked(batch, waiting);
        int first = batch.Characters.Count;
        batch.Characters.AddRange(added);
        _flusher.TakeBoardsLocked(batch, first);
        return added;
    }

    /// <summary>
    /// Call once the batch is saved: an owed character is free again only if the batch wrote what is owed. A record owed
    /// after the batch was collected is newer than the one written and waits for the next save.
    /// </summary>
    public void Settle(WorldPersistenceFlusher.FlushBatch batch)
    {
        if (batch.CharactersUnsaved || batch.FarmUnsaved)
        {
            return;
        }

        foreach (CharacterRecord saved in batch.CoveredOwed)
        {
            if (_owed.TryGetValue(saved.Id, out CharacterRecord? owed) && ReferenceEquals(owed, saved))
            {
                _ = _owed.Remove(saved.Id);
                _holds.Settle(saved.Id);
            }
        }
    }
}
