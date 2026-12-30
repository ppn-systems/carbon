// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Identity;
using Carbon.Contracts.Common.Characters;
using Carbon.Progression.Quests;
using Carbon.Progression.Races;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Identity;

/// <summary>Character and one-life persistence over <c>Nalix.Database</c> (table <c>characters</c>).</summary>
public sealed class CharacterStore
{
    private readonly CarbonDatabase _database;

    internal CharacterStore(CarbonDatabase database) => _database = database;

    /// <summary>Optional test hook invoked after <see cref="SaveBatchAsync"/> writes characters.</summary>
    internal CarbonDatabase Database => _database;

    internal Action<IReadOnlyList<CharacterRecord>>? AfterSaveBatchHook { get; set; }

    /// <summary>Lists all characters belonging to <paramref name="accountId"/> ordered by name.</summary>
    public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<CharacterRecord>>(_database.Read(accountId, static (snap, id) =>
        {
            List<CharacterRecord> list = [];
            foreach (Character row in snap.QueryIndex<Guid, Character, Guid>(Character.IndexByAccountId, id))
            {
                list.Add(ToRecord(in row));
            }

            list.Sort(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
            return list;
        }));
    }

    /// <summary>Finds a character by its identifier.</summary>
    public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read(characterId, static (snap, id) =>
            snap.TryFindByKey<Guid, Character>(id, out Character row)
                ? ToRecord(in row)
                : null));
    }

    /// <summary>Returns whether any character claims <paramref name="name"/> case-insensitively.</summary>
    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(name))
        {
            return Task.FromResult(false);
        }

        string normalized = name.ToLowerInvariant();
        return Task.FromResult(_database.Read(normalized, static (snap, norm) =>
            snap.TryFindByUniqueIndex(Character.IndexByNormalizedName, norm, out _)));
    }

    /// <summary>Inserts a new character if the case-insensitive name is unclaimed.</summary>
    public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(character);
        return _database.WriteAsync("characters", "INSERT", character, static (tx, c) =>
        {
            TableSet<Guid, Character> table = tx.Table<Guid, Character>();
            string normalized = c.Name.ToLowerInvariant();
            if (table.TryFindByUniqueIndex(Character.IndexByNormalizedName, normalized, out _) ||
                table.ContainsKey(c.Id))
            {
                return false;
            }

            _ = table.Insert(ToRow(c, normalized));
            return true;
        }, ct);
    }

    /// <summary>Updates a batch of characters in one transaction, preserving irreversible one-life death state.</summary>
    public Task SaveBatchAsync(List<CharacterRecord> characters, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(characters);
        if (characters.Count == 0)
        {
            return Task.CompletedTask;
        }

        Task write = _database.WriteAsync("characters", "UPDATE", characters, static (tx, batch) =>
            WriteBatch(tx, batch, ignoreMissing: true), ct);

        if (this.AfterSaveBatchHook is { } hook)
        {
            return this.AwaitAndNotifyAsync(write, characters, hook);
        }

        return write;
    }

    private async Task AwaitAndNotifyAsync(Task write, List<CharacterRecord> characters, Action<IReadOnlyList<CharacterRecord>> hook)
    {
        await write.ConfigureAwait(false);
        hook(characters);
    }

    /// <summary>Marks a one-life character's death day irreversibly (ADR-202 D10).</summary>
    public Task EndLifeAsync(LifeEnd life, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(life.Day, 1);
        return _database.WriteAsync("characters", "UPDATE", life, static (tx, end) =>
        {
            TableSet<Guid, Character> table = tx.Table<Guid, Character>();
            if (!table.TryFindByKey(end.CharacterId, out Character row) || row.LifeEndedDay > 0)
            {
                return;
            }

            row.LifeEndedDay = end.Day;
            row.CurrentHealth = 0f;
            _ = table.Update(in row);
        }, ct);
    }

    internal static void WriteBatch(DatabaseTransaction tx, IReadOnlyList<CharacterRecord> characters, bool ignoreMissing)
    {
        TableSet<Guid, Character> table = tx.Table<Guid, Character>();
        for (int i = 0; i < characters.Count; i++)
        {
            CharacterRecord c = characters[i];
            if (!table.TryFindByKey(c.Id, out Character existing))
            {
                if (ignoreMissing)
                {
                    continue;
                }

                throw new InvalidOperationException($"Character '{c.Id}' does not exist.");
            }

            Character updated = ToRow(c, existing.NormalizedName);
            updated.AccountId = existing.AccountId;
            updated.Name = existing.Name;
            if (existing.LifeEndedDay > 0)
            {
                updated.LifeEndedDay = existing.LifeEndedDay;
                updated.CurrentHealth = 0f;
            }

            _ = table.Update(in updated);
        }
    }

    private static Character ToRow(CharacterRecord c, string normalizedName) => new()
    {
        Id = c.Id,
        AccountId = c.AccountId,
        Name = c.Name,
        NormalizedName = normalizedName,
        Power = c.Power,
        Appearance = CharacterLookBinaryCodec.Serialize(c.Look),
        PositionX = c.PositionX,
        PositionY = c.PositionY,
        CurrentHealth = c.CurrentHealth,
        MaxHealth = c.MaxHealth,
        SelectedHotbarSlot = c.SelectedHotbarSlot,
        InventoryBlob = c.InventoryBlob,
        UpdatedAtMs = c.UpdatedAtUtc.ToUnixTimeMilliseconds(),
        Potential = c.Potential,
        CurrentMana = c.CurrentMana,
        MaxMana = c.MaxMana,
        CurrentStamina = c.CurrentStamina,
        MaxStamina = c.MaxStamina,
        ClassId = (byte)c.Class,
        CharacterFlags = (ulong)c.Flags,
        ProgressionBlob = c.ProgressionBlob,
        Gold = c.Gold,
        Diamonds = c.Diamonds,
        WalletSequence = c.WalletSequence,
        DiamondPity = c.DiamondPity,
        NeedsFood = c.NeedsFood,
        NeedsMalnutrition = c.NeedsMalnutrition,
        NeedsRest = c.NeedsRest,
        StatusEffects = c.StatusEffects,
        WorldId = c.WorldId,
        ReturnWorldId = c.ReturnWorldId,
        ReturnPositionX = c.ReturnPositionX,
        ReturnPositionY = c.ReturnPositionY,
        HasReturnPosition = c.HasReturnPosition,
        LastOnlineMs = c.LastOnlineUtcMs,
        Pets = c.Pets ?? [],
        QuestsDone = c.Quest.Completed,
        QuestAccepted = c.Quest.Accepted,
        QuestProgress = c.Quest.Progress,
        QuestHidden = c.Quest.Hidden,
        QuestId = c.Quest.QuestId ?? string.Empty,
        ShrineDay = c.Shrines.Day,
        ShrineTiles = c.Shrines.Tiles ?? string.Empty,
        HomeWorld = c.Home.WorldId ?? string.Empty,
        HomeX = c.Home.TileX,
        HomeY = c.Home.TileY,
        LifeEndedDay = c.LifeEndedOnDay,
    };

    private static CharacterRecord ToRecord(in Character row) => new(
        row.Id,
        row.AccountId,
        row.Name,
        row.Power,
        CharacterLookBinaryCodec.Deserialize(row.Appearance),
        row.PositionX,
        row.PositionY,
        row.CurrentHealth,
        row.MaxHealth,
        row.SelectedHotbarSlot,
        row.InventoryBlob,
        DateTimeOffset.FromUnixTimeMilliseconds(row.UpdatedAtMs),
        row.Potential,
        row.CurrentMana,
        row.MaxMana,
        row.CurrentStamina,
        row.MaxStamina,
        (HeroArchetypeClass)row.ClassId,
        (CharacterTraits)row.CharacterFlags,
        row.ProgressionBlob,
        row.Gold,
        row.Diamonds,
        row.WalletSequence,
        row.DiamondPity,
        row.NeedsFood,
        row.NeedsMalnutrition,
        row.NeedsRest,
        row.StatusEffects,
        row.WorldId,
        row.ReturnWorldId,
        row.ReturnPositionX,
        row.ReturnPositionY,
        row.HasReturnPosition,
        row.LastOnlineMs,
        new CharacterQuest(
            row.QuestsDone,
            row.QuestAccepted,
            row.QuestProgress,
            row.QuestHidden,
            row.QuestId.Length > 0 ? row.QuestId : null),
        row.Pets.Length > 0 ? row.Pets : null,
        new CharacterShrines(
            row.ShrineDay,
            row.ShrineTiles.Length > 0 ? row.ShrineTiles : null),
        row.HomeWorld.Length > 0 ? new CharacterHome(row.HomeWorld, row.HomeX, row.HomeY) : default,
        row.LifeEndedDay);
}
