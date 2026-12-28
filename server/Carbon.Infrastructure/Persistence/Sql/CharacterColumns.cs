// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Data.Common;
using System.Linq;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Characters;
using Carbon.Progression.Quests;
using Carbon.Progression.Races;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>
/// The columns of <c>characters</c>, each named once: its name, the value a record writes into it and, by its place in the
/// list, where the reader finds it. Every statement over a whole character is built from this list. A parameter is named
/// like its column.
/// </summary>
internal static class CharacterColumns
{
    // Each column follows the one before it, and that order is the list: a select returns the columns in it. The first
    // three never change once inserted.
    private static readonly Column s_id = Column.First("id", static (c, db) => db.IdValue(c.Id));
    private static readonly Column s_accountId = s_id.Then("account_id", static (c, db) => db.IdValue(c.AccountId));
    private static readonly Column s_name = s_accountId.Then("name", static (c, _) => c.Name);
    private static readonly Column s_power = s_name.Then("power", static (c, _) => unchecked((long)c.Power));
    private static readonly Column s_appearance = s_power.Then("appearance", static (c, _) => CharacterLookBinaryCodec.Serialize(c.Look));
    private static readonly Column s_positionX = s_appearance.Then("position_x", static (c, _) => c.PositionX);
    private static readonly Column s_positionY = s_positionX.Then("position_y", static (c, _) => c.PositionY);
    private static readonly Column s_currentHealth = s_positionY.Then("current_health", static (c, _) => c.CurrentHealth);
    private static readonly Column s_maxHealth = s_currentHealth.Then("max_health", static (c, _) => c.MaxHealth);
    private static readonly Column s_hotbarSlot = s_maxHealth.Then("selected_hotbar_slot", static (c, _) => (int)c.SelectedHotbarSlot);
    private static readonly Column s_inventory = s_hotbarSlot.Then("inventory_blob", static (c, _) => c.InventoryBlob);
    private static readonly Column s_updatedAt = s_inventory.Then("updated_at_ms", static (c, _) => c.UpdatedAtUtc.ToUnixTimeMilliseconds());
    private static readonly Column s_potential = s_updatedAt.Then("potential", static (c, _) => unchecked((long)c.Potential));
    private static readonly Column s_currentMana = s_potential.Then("current_mana", static (c, _) => c.CurrentMana);
    private static readonly Column s_maxMana = s_currentMana.Then("max_mana", static (c, _) => c.MaxMana);
    private static readonly Column s_currentStamina = s_maxMana.Then("current_stamina", static (c, _) => c.CurrentStamina);
    private static readonly Column s_maxStamina = s_currentStamina.Then("max_stamina", static (c, _) => c.MaxStamina);
    private static readonly Column s_class = s_maxStamina.Then("class_id", static (c, _) => (int)c.Class);
    private static readonly Column s_flags = s_class.Then("character_flags", static (c, _) => unchecked((long)(ulong)c.Flags));
    private static readonly Column s_progression = s_flags.Then("progression_blob", static (c, _) => c.ProgressionBlob);
    private static readonly Column s_gold = s_progression.Then("gold", static (c, _) => c.Gold);
    private static readonly Column s_diamonds = s_gold.Then("diamonds", static (c, _) => c.Diamonds);
    private static readonly Column s_walletSequence = s_diamonds.Then("wallet_sequence", static (c, _) => unchecked((long)c.WalletSequence));
    private static readonly Column s_diamondPity = s_walletSequence.Then("diamond_pity", static (c, _) => c.DiamondPity);
    private static readonly Column s_needsFood = s_diamondPity.Then("needs_food", static (c, _) => c.NeedsFood);
    private static readonly Column s_needsMalnutrition = s_needsFood.Then("needs_malnutrition", static (c, _) => c.NeedsMalnutrition);
    private static readonly Column s_needsRest = s_needsMalnutrition.Then("needs_rest", static (c, _) => c.NeedsRest);
    private static readonly Column s_statusEffects = s_needsRest.Then("status_effects", static (c, _) => c.StatusEffects);
    private static readonly Column s_worldId = s_statusEffects.Then("world_id", static (c, _) => c.WorldId);
    private static readonly Column s_returnWorldId = s_worldId.Then("return_world_id", static (c, _) => c.ReturnWorldId);
    private static readonly Column s_returnX = s_returnWorldId.Then("return_position_x", static (c, _) => c.ReturnPositionX);
    private static readonly Column s_returnY = s_returnX.Then("return_position_y", static (c, _) => c.ReturnPositionY);
    private static readonly Column s_hasReturn = s_returnY.Then("has_return_position", static (c, _) => c.HasReturnPosition);
    private static readonly Column s_lastOnline = s_hasReturn.Then("last_online_ms", static (c, _) => c.LastOnlineUtcMs);
    private static readonly Column s_questsDone = s_lastOnline.Then("quests_done", static (c, _) => c.Quest.Completed);
    private static readonly Column s_questAccepted = s_questsDone.Then("quest_accepted", static (c, _) => c.Quest.Accepted);
    private static readonly Column s_questProgress = s_questAccepted.Then("quest_progress", static (c, _) => c.Quest.Progress);
    private static readonly Column s_questHidden = s_questProgress.Then("quest_hidden", static (c, _) => c.Quest.Hidden);
    private static readonly Column s_pets = s_questHidden.Then("pets", static (c, _) => (object?)c.Pets ?? DBNull.Value);
    private static readonly Column s_questId = s_pets.Then("quest_id", static (c, _) => c.Quest.QuestId ?? string.Empty);
    private static readonly Column s_shrineDay = s_questId.Then("shrine_day", static (c, _) => c.Shrines.Day);
    private static readonly Column s_shrineTiles = s_shrineDay.Then("shrine_tiles", static (c, _) => (object?)c.Shrines.Tiles ?? DBNull.Value);
    private static readonly Column s_homeWorld = s_shrineTiles.Then("home_world", static (c, _) => c.Home.WorldId ?? string.Empty);
    private static readonly Column s_homeX = s_homeWorld.Then("home_x", static (c, _) => c.Home.TileX);
    private static readonly Column s_homeY = s_homeX.Then("home_y", static (c, _) => c.Home.TileY);

    private static readonly Column s_lifeEnded = s_homeY.Then("life_ended_day", static (c, _) => c.LifeEndedOnDay);

    private static readonly ImmutableArray<Column> s_columns = s_lifeEnded.FromFirst();

    private const int FixedColumns = 3;

    /// <summary>The columns of a select, in the order <see cref="Read"/> takes them.</summary>
    public static string SelectList { get; } = string.Join(", ", s_columns.Select(static c => c.Name));

    /// <summary>Inserts a whole character; its parameters are <see cref="InsertRow"/>.</summary>
    public static string InsertSql { get; } =
        $"INSERT INTO characters ({SelectList}) VALUES ({string.Join(", ", s_columns.Select(static c => "@" + c.Name))}) ON CONFLICT DO NOTHING;";

    /// <summary>Updates what changes of the character <c>@id</c>; its parameters are <see cref="UpdateRows"/>.</summary>
    public static string UpdateSql { get; } =
        $"UPDATE characters SET {string.Join(", ", s_columns.Skip(FixedColumns).Select(Assignment))} WHERE id = @id;";

    /// <summary>
    /// Writes the end of the life of the character <c>@id</c> (ADR-202 D10): the day <c>@day</c> and no health. A life
    /// that has ended keeps its day.
    /// </summary>
    public static string EndLifeSql { get; } =
        $"UPDATE characters SET {s_lifeEnded.Name} = @day, {s_currentHealth.Name} = 0 WHERE id = @id AND {s_lifeEnded.Name} = 0;";

    // The end of a life is written once: a save collected before the death, or after it, leaves it as it is.
    private static string Assignment(Column column)
    {
        if (column == s_lifeEnded)
        {
            return $"{column.Name} = CASE WHEN {column.Name} > 0 THEN {column.Name} ELSE @{column.Name} END";
        }

        // Nor does such a save give health back.
        return column == s_currentHealth
            ? $"{column.Name} = CASE WHEN {s_lifeEnded.Name} > 0 THEN 0 ELSE @{column.Name} END"
            : $"{column.Name} = @{column.Name}";
    }

    /// <summary>The parameters of <see cref="InsertSql"/>.</summary>
    public static (string Name, object Value)[] InsertRow(CharacterRecord character, SqlDatabase database)
    {
        (string Name, object Value)[] row = new (string, object)[s_columns.Length];
        for (int i = 0; i < row.Length; i++)
        {
            row[i] = s_columns[i].Parameter(character, database);
        }

        return row;
    }

    /// <summary>The parameters of <see cref="UpdateSql"/>, one row for each record.</summary>
    public static (string Name, object Value)[][] UpdateRows(IReadOnlyList<CharacterRecord> characters, SqlDatabase database)
    {
        (string Name, object Value)[][] rows = new (string, object)[characters.Count][];
        for (int i = 0; i < characters.Count; i++)
        {
            (string Name, object Value)[] row = new (string, object)[1 + s_columns.Length - FixedColumns];
            row[0] = s_id.Parameter(characters[i], database);
            for (int j = FixedColumns; j < s_columns.Length; j++)
            {
                row[1 + j - FixedColumns] = s_columns[j].Parameter(characters[i], database);
            }

            rows[i] = row;
        }

        return rows;
    }

    /// <summary>Reads the row of a select over <see cref="SelectList"/>.</summary>
    public static CharacterRecord Read(DbDataReader reader) => new(
        SqlStatements.ReadId(reader, s_id.Ordinal),
        SqlStatements.ReadId(reader, s_accountId.Ordinal),
        reader.GetString(s_name.Ordinal),
        unchecked((ulong)Math.Max(0L, reader.Number(s_power.Ordinal))),
        CharacterLookBinaryCodec.Deserialize(reader.GetFieldValue<byte[]>(s_appearance.Ordinal)),
        reader.GetFloat(s_positionX.Ordinal),
        reader.GetFloat(s_positionY.Ordinal),
        reader.GetFloat(s_currentHealth.Ordinal),
        reader.GetFloat(s_maxHealth.Ordinal),
        (byte)reader.Number(s_hotbarSlot.Ordinal),
        reader.GetFieldValue<byte[]>(s_inventory.Ordinal),
        DateTimeOffset.FromUnixTimeMilliseconds(reader.Number(s_updatedAt.Ordinal)),
        unchecked((ulong)Math.Max(0L, reader.Number(s_potential.Ordinal))),
        reader.GetFloat(s_currentMana.Ordinal),
        reader.GetFloat(s_maxMana.Ordinal),
        reader.GetFloat(s_currentStamina.Ordinal),
        reader.GetFloat(s_maxStamina.Ordinal),
        (HeroArchetypeClass)(byte)Math.Clamp(reader.Number(s_class.Ordinal), 0, byte.MaxValue),
        (CharacterTraits)unchecked((ulong)reader.Number(s_flags.Ordinal)),
        reader.GetFieldValue<byte[]>(s_progression.Ordinal),
        reader.Number(s_gold.Ordinal),
        reader.Number(s_diamonds.Ordinal),
        unchecked((ulong)reader.Number(s_walletSequence.Ordinal)),
        (int)reader.Number(s_diamondPity.Ordinal),
        reader.GetFloat(s_needsFood.Ordinal),
        reader.GetFloat(s_needsMalnutrition.Ordinal),
        reader.GetFloat(s_needsRest.Ordinal),
        reader.GetString(s_statusEffects.Ordinal),
        reader.GetString(s_worldId.Ordinal),
        reader.GetString(s_returnWorldId.Ordinal),
        reader.GetFloat(s_returnX.Ordinal),
        reader.GetFloat(s_returnY.Ordinal),
        reader.GetBoolean(s_hasReturn.Ordinal),
        reader.Number(s_lastOnline.Ordinal),
        new CharacterQuest(
            (int)reader.Number(s_questsDone.Ordinal),
            reader.GetBoolean(s_questAccepted.Ordinal),
            reader.Number(s_questProgress.Ordinal),
            reader.GetBoolean(s_questHidden.Ordinal),
            reader.GetString(s_questId.Ordinal) is { Length: > 0 } questId ? questId : null),
        reader.IsDBNull(s_pets.Ordinal) ? null : reader.GetFieldValue<byte[]>(s_pets.Ordinal),
        new CharacterShrines(
            (int)reader.Number(s_shrineDay.Ordinal),
            reader.IsDBNull(s_shrineTiles.Ordinal) ? null : reader.GetString(s_shrineTiles.Ordinal)),
        reader.GetString(s_homeWorld.Ordinal) is { Length: > 0 } homeWorld
            ? new CharacterHome(homeWorld, (int)reader.Number(s_homeX.Ordinal), (int)reader.Number(s_homeY.Ordinal))
            : default,
        (int)reader.Number(s_lifeEnded.Ordinal));

    private sealed class Column
    {
        private readonly Column? _previous;
        private readonly string _parameter;
        private readonly Func<CharacterRecord, SqlDatabase, object> _value;

        private Column(Column? previous, string name, Func<CharacterRecord, SqlDatabase, object> value)
        {
            _previous = previous;
            _parameter = "@" + name;
            _value = value;
            this.Ordinal = previous is null ? 0 : previous.Ordinal + 1;
            this.Name = name;
        }

        public int Ordinal { get; }

        public string Name { get; }

        public static Column First(string name, Func<CharacterRecord, SqlDatabase, object> value) => new(null, name, value);

        public Column Then(string name, Func<CharacterRecord, SqlDatabase, object> value) => new(this, name, value);

        /// <summary>This column and every one before it, the first one first.</summary>
        public ImmutableArray<Column> FromFirst()
        {
            Column[] columns = new Column[this.Ordinal + 1];
            for (Column? column = this; column is not null; column = column._previous)
            {
                columns[column.Ordinal] = column;
            }

            return [.. columns];
        }

        public (string Name, object Value) Parameter(CharacterRecord character, SqlDatabase database) =>
            (_parameter, _value(character, database));
    }
}
