// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Progression.Races;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>
/// The columns of <c>characters</c>, each named once: its name, the value a record writes into it and, by its place in the
/// list, where the reader finds it. Every statement over a whole character is built from this list. A parameter is named
/// like its column.
/// </summary>
internal static class CharacterColumns
{
    private static readonly List<Column> s_columns = [];

    // The declaration order is the list: a select returns the columns in it. The first three never change once inserted.
    private static readonly Column s_id = Define("id", static (c, db) => db.IdValue(c.Id));
    private static readonly Column s_accountId = Define("account_id", static (c, db) => db.IdValue(c.AccountId));
    private static readonly Column s_name = Define("name", static (c, _) => c.Name);
    private static readonly Column s_power = Define("power", static (c, _) => unchecked((long)c.Power));
    private static readonly Column s_appearance = Define("appearance", static (c, _) => CharacterLookBinaryCodec.Serialize(c.Look));
    private static readonly Column s_positionX = Define("position_x", static (c, _) => c.PositionX);
    private static readonly Column s_positionY = Define("position_y", static (c, _) => c.PositionY);
    private static readonly Column s_currentHealth = Define("current_health", static (c, _) => c.CurrentHealth);
    private static readonly Column s_maxHealth = Define("max_health", static (c, _) => c.MaxHealth);
    private static readonly Column s_hotbarSlot = Define("selected_hotbar_slot", static (c, _) => (short)c.SelectedHotbarSlot);
    private static readonly Column s_inventory = Define("inventory_blob", static (c, _) => c.InventoryBlob);
    private static readonly Column s_updatedAt = Define("updated_at_utc", static (c, db) => db.TimeValue(c.UpdatedAtUtc));
    private static readonly Column s_potential = Define("potential", static (c, _) => unchecked((long)c.Potential));
    private static readonly Column s_currentMana = Define("current_mana", static (c, _) => c.CurrentMana);
    private static readonly Column s_maxMana = Define("max_mana", static (c, _) => c.MaxMana);
    private static readonly Column s_currentStamina = Define("current_stamina", static (c, _) => c.CurrentStamina);
    private static readonly Column s_maxStamina = Define("max_stamina", static (c, _) => c.MaxStamina);
    private static readonly Column s_class = Define("class_id", static (c, _) => (short)c.Class);
    private static readonly Column s_flags = Define("character_flags", static (c, _) => unchecked((long)(ulong)c.Flags));
    private static readonly Column s_progression = Define("progression_blob", static (c, _) => c.ProgressionBlob);
    private static readonly Column s_gold = Define("gold", static (c, _) => c.Gold);
    private static readonly Column s_diamonds = Define("diamonds", static (c, _) => c.Diamonds);
    private static readonly Column s_walletSequence = Define("wallet_sequence", static (c, _) => unchecked((long)c.WalletSequence));
    private static readonly Column s_diamondPity = Define("diamond_pity", static (c, _) => c.DiamondPity);
    private static readonly Column s_needsFood = Define("needs_food", static (c, _) => c.NeedsFood);
    private static readonly Column s_needsMalnutrition = Define("needs_malnutrition", static (c, _) => c.NeedsMalnutrition);
    private static readonly Column s_needsRest = Define("needs_rest", static (c, _) => c.NeedsRest);
    private static readonly Column s_statusEffects = Define("status_effects", static (c, _) => c.StatusEffects);
    private static readonly Column s_worldId = Define("world_id", static (c, _) => c.WorldId);
    private static readonly Column s_returnWorldId = Define("return_world_id", static (c, _) => c.ReturnWorldId);
    private static readonly Column s_returnX = Define("return_position_x", static (c, _) => c.ReturnPositionX);
    private static readonly Column s_returnY = Define("return_position_y", static (c, _) => c.ReturnPositionY);
    private static readonly Column s_hasReturn = Define("has_return_position", static (c, _) => c.HasReturnPosition);
    private static readonly Column s_lastOnline = Define("last_online_utc", static (c, _) => c.LastOnlineUtcMs);
    private static readonly Column s_questsDone = Define("quests_done", static (c, _) => c.Quest.Completed);
    private static readonly Column s_questAccepted = Define("quest_accepted", static (c, _) => c.Quest.Accepted);
    private static readonly Column s_questProgress = Define("quest_progress", static (c, _) => c.Quest.Progress);
    private static readonly Column s_questHidden = Define("quest_hidden", static (c, _) => c.Quest.Hidden);
    private static readonly Column s_pets = Define("pets", static (c, _) => (object?)c.Pets ?? DBNull.Value);
    private static readonly Column s_questId = Define("quest_id", static (c, _) => c.Quest.QuestId ?? string.Empty);
    private static readonly Column s_shrineDay = Define("shrine_day", static (c, _) => c.Shrines.Day);
    private static readonly Column s_shrineTiles = Define("shrine_tiles", static (c, _) => (object?)c.Shrines.Tiles ?? DBNull.Value);

    private const int FixedColumns = 3;

    /// <summary>The columns of a select, in the order <see cref="Read"/> takes them.</summary>
    public static string SelectList { get; } = string.Join(", ", s_columns.Select(static c => c.Name));

    /// <summary>Inserts a whole character; its parameters are <see cref="InsertRow"/>.</summary>
    public static string InsertSql { get; } =
        $"INSERT INTO characters ({SelectList}) VALUES ({string.Join(", ", s_columns.Select(static c => "@" + c.Name))}) ON CONFLICT DO NOTHING;";

    /// <summary>Updates what changes of the character <c>@id</c>; its parameters are <see cref="UpdateRows"/>.</summary>
    public static string UpdateSql { get; } =
        $"UPDATE characters SET {string.Join(", ", s_columns.Skip(FixedColumns).Select(static c => c.Name + " = @" + c.Name))} WHERE id = @id;";

    /// <summary>The parameters of <see cref="InsertSql"/>.</summary>
    public static (string Name, object Value)[] InsertRow(CharacterRecord character, SqlDatabase database)
    {
        (string Name, object Value)[] row = new (string, object)[s_columns.Count];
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
            (string Name, object Value)[] row = new (string, object)[1 + s_columns.Count - FixedColumns];
            row[0] = s_id.Parameter(characters[i], database);
            for (int j = FixedColumns; j < s_columns.Count; j++)
            {
                row[1 + j - FixedColumns] = s_columns[j].Parameter(characters[i], database);
            }

            rows[i] = row;
        }

        return rows;
    }

    /// <summary>Reads the row of a select over <see cref="SelectList"/>.</summary>
    public static CharacterRecord Read(DbDataReader reader, SqlDatabase database) => new(
        SqlStatements.ReadId(reader, s_id.Ordinal),
        SqlStatements.ReadId(reader, s_accountId.Ordinal),
        reader.GetString(s_name.Ordinal),
        unchecked((ulong)Math.Max(0L, reader.GetInt64(s_power.Ordinal))),
        CharacterLookBinaryCodec.Deserialize(reader.GetFieldValue<byte[]>(s_appearance.Ordinal)),
        reader.GetFloat(s_positionX.Ordinal),
        reader.GetFloat(s_positionY.Ordinal),
        reader.GetFloat(s_currentHealth.Ordinal),
        reader.GetFloat(s_maxHealth.Ordinal),
        (byte)SmallNumber(reader, s_hotbarSlot),
        reader.GetFieldValue<byte[]>(s_inventory.Ordinal),
        database.ReadTime(reader, s_updatedAt.Ordinal),
        unchecked((ulong)Math.Max(0L, reader.GetInt64(s_potential.Ordinal))),
        reader.GetFloat(s_currentMana.Ordinal),
        reader.GetFloat(s_maxMana.Ordinal),
        reader.GetFloat(s_currentStamina.Ordinal),
        reader.GetFloat(s_maxStamina.Ordinal),
        (HeroArchetypeClass)(byte)Math.Clamp(SmallNumber(reader, s_class), 0, byte.MaxValue),
        (CharacterTraits)unchecked((ulong)reader.GetInt64(s_flags.Ordinal)),
        reader.GetFieldValue<byte[]>(s_progression.Ordinal),
        reader.GetInt64(s_gold.Ordinal),
        reader.GetInt64(s_diamonds.Ordinal),
        unchecked((ulong)reader.GetInt64(s_walletSequence.Ordinal)),
        reader.GetInt32(s_diamondPity.Ordinal),
        reader.GetFloat(s_needsFood.Ordinal),
        reader.GetFloat(s_needsMalnutrition.Ordinal),
        reader.GetFloat(s_needsRest.Ordinal),
        reader.GetString(s_statusEffects.Ordinal),
        reader.GetString(s_worldId.Ordinal),
        reader.GetString(s_returnWorldId.Ordinal),
        reader.GetFloat(s_returnX.Ordinal),
        reader.GetFloat(s_returnY.Ordinal),
        reader.GetBoolean(s_hasReturn.Ordinal),
        reader.GetInt64(s_lastOnline.Ordinal),
        new CharacterQuest(
            reader.GetInt32(s_questsDone.Ordinal),
            reader.GetBoolean(s_questAccepted.Ordinal),
            reader.GetInt64(s_questProgress.Ordinal),
            reader.GetBoolean(s_questHidden.Ordinal),
            reader.GetString(s_questId.Ordinal) is { Length: > 0 } questId ? questId : null),
        reader.IsDBNull(s_pets.Ordinal) ? null : reader.GetFieldValue<byte[]>(s_pets.Ordinal),
        new CharacterShrines(
            reader.GetInt32(s_shrineDay.Ordinal),
            reader.IsDBNull(s_shrineTiles.Ordinal) ? null : reader.GetString(s_shrineTiles.Ordinal)));

    // SMALLINT on PostgreSQL, which reads as Int16 only, and INTEGER on SQLite.
    private static int SmallNumber(DbDataReader reader, Column column) =>
        Convert.ToInt32(reader.GetValue(column.Ordinal), CultureInfo.InvariantCulture);

    private static Column Define(string name, Func<CharacterRecord, SqlDatabase, object> value)
    {
        Column column = new(s_columns.Count, name, value);
        s_columns.Add(column);
        return column;
    }

    private sealed record Column(int Ordinal, string Name, Func<CharacterRecord, SqlDatabase, object> Value)
    {
        private readonly string _parameter = "@" + Name;

        public (string Name, object Value) Parameter(CharacterRecord character, SqlDatabase database) =>
            (_parameter, this.Value(character, database));
    }
}
