// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Progression.Races;
using Microsoft.Data.Sqlite;
using Npgsql;
using NpgsqlTypes;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Shared character SQL statements, parameter binding, and <see cref="DbDataReader"/> mapping used by both SQLite and PostgreSQL stores.
/// </summary>
internal static class CharacterStoreSql
{
    internal const string ListSql = """
        SELECT id, account_id, name, power, appearance, position_x, position_y,
               current_health, max_health, selected_hotbar_slot, inventory_blob, updated_at_utc,
               potential, current_mana, max_mana, current_stamina, max_stamina,
               class_id, character_flags, progression_blob,
               gold, diamonds, wallet_sequence, diamond_pity,
               needs_food, needs_malnutrition, needs_rest, status_effects,
               world_id, return_world_id, return_position_x, return_position_y, has_return_position, last_online_utc,
               quests_done, quest_accepted, quest_progress, quest_hidden, pets, quest_id,
               shrine_day, shrine_tiles
        FROM characters
        WHERE account_id = @account_id
        ORDER BY name ASC;
        """;

    internal const string FindSql = """
        SELECT id, account_id, name, power, appearance, position_x, position_y,
               current_health, max_health, selected_hotbar_slot, inventory_blob, updated_at_utc,
               potential, current_mana, max_mana, current_stamina, max_stamina,
               class_id, character_flags, progression_blob,
               gold, diamonds, wallet_sequence, diamond_pity,
               needs_food, needs_malnutrition, needs_rest, status_effects,
               world_id, return_world_id, return_position_x, return_position_y, has_return_position, last_online_utc,
               quests_done, quest_accepted, quest_progress, quest_hidden, pets, quest_id,
               shrine_day, shrine_tiles
        FROM characters
        WHERE id = @id
        LIMIT 1;
        """;

    internal const string ExistsByNameSql = """
        SELECT 1
        FROM characters
        WHERE LOWER(name) = LOWER(@name)
        LIMIT 1;
        """;

    internal const string InsertSql = """
        INSERT INTO characters (
            id, account_id, name, power, appearance, position_x, position_y,
            current_health, max_health, selected_hotbar_slot, inventory_blob, updated_at_utc,
            potential, current_mana, max_mana, current_stamina, max_stamina,
            class_id, character_flags, progression_blob,
            gold, diamonds, wallet_sequence, diamond_pity,
            needs_food, needs_malnutrition, needs_rest, status_effects,
            world_id, return_world_id, return_position_x, return_position_y, has_return_position, last_online_utc,
            quests_done, quest_accepted, quest_progress, quest_hidden, pets, quest_id, shrine_day, shrine_tiles)
        VALUES (@id, @account_id, @name, @power, @appearance, @px, @py, @hp, @max_hp, @slot, @inv, @updated, @potential, @mp, @max_mp, @stam, @max_stam, @class_id, @cflags, @pblob, @gold, @diamonds, @wseq, @pity, @nfood, @nmal, @nrest, @nstatus, @world_id, @rworld_id, @rpx, @rpy, @has_ret, @last_online_utc, @q_done, @q_accepted, @q_progress, @q_hidden, @pets, @q_id, @sh_day, @sh_tiles)
        ON CONFLICT DO NOTHING;
        """;

    internal const string UpdateSql = """
        UPDATE characters
        SET power = @power,
            appearance = @appearance,
            position_x = @px,
            position_y = @py,
            current_health = @hp,
            max_health = @max_hp,
            selected_hotbar_slot = @slot,
            inventory_blob = @inv,
            updated_at_utc = @updated,
            potential = @potential,
            current_mana = @mp,
            max_mana = @max_mp,
            current_stamina = @stam,
            max_stamina = @max_stam,
            class_id = @class_id,
            character_flags = @cflags,
            progression_blob = @pblob,
            gold = @gold,
            diamonds = @diamonds,
            wallet_sequence = @wseq,
            diamond_pity = @pity,
            needs_food = @nfood,
            needs_malnutrition = @nmal,
            needs_rest = @nrest,
            status_effects = @nstatus,
            world_id = @world_id,
            return_world_id = @rworld_id,
            return_position_x = @rpx,
            return_position_y = @rpy,
            has_return_position = @has_ret,
            last_online_utc = @last_online_utc,
            quests_done = @q_done,
            quest_accepted = @q_accepted,
            quest_progress = @q_progress,
            quest_hidden = @q_hidden,
            pets = @pets,
            quest_id = @q_id,
            shrine_day = @sh_day,
            shrine_tiles = @sh_tiles
        WHERE id = @id;
        """;

    internal static async Task<CharacterRecord> ReadRecordAsync(DbDataReader reader, bool isSqlite, CancellationToken ct)
    {
        Guid id = isSqlite ? Guid.Parse(reader.GetString(0)) : reader.GetGuid(0);
        Guid accountId = isSqlite ? Guid.Parse(reader.GetString(1)) : reader.GetGuid(1);
        byte[] appearance = await reader.GetFieldValueAsync<byte[]>(4, ct).ConfigureAwait(false);
        byte selectedSlot = isSqlite ? (byte)reader.GetInt32(9) : (byte)reader.GetInt16(9);
        byte[] inv = await reader.GetFieldValueAsync<byte[]>(10, ct).ConfigureAwait(false);
        DateTimeOffset updated = isSqlite
            ? DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(11))
            : await reader.GetFieldValueAsync<DateTimeOffset>(11, ct).ConfigureAwait(false);
        int rawClass = isSqlite ? reader.GetInt32(17) : reader.GetInt16(17);
        byte[] progBlob = await reader.IsDBNullAsync(19, ct).ConfigureAwait(false)
            ? []
            : await reader.GetFieldValueAsync<byte[]>(19, ct).ConfigureAwait(false);

        return new CharacterRecord(
            id,
            accountId,
            reader.GetString(2),
            unchecked((ulong)Math.Max(0L, reader.GetInt64(3))),
            CharacterLookBinaryCodec.Deserialize(appearance),
            reader.GetFloat(5),
            reader.GetFloat(6),
            reader.GetFloat(7),
            reader.GetFloat(8),
            selectedSlot,
            inv,
            updated,
            unchecked((ulong)Math.Max(0L, reader.GetInt64(12))),
            reader.GetFloat(13),
            reader.GetFloat(14),
            reader.GetFloat(15),
            reader.GetFloat(16),
            (HeroArchetypeClass)(byte)Math.Clamp(rawClass, 0, 255),
            (CharacterTraits)unchecked((ulong)reader.GetInt64(18)),
            progBlob,
            reader.GetInt64(20),
            reader.GetInt64(21),
            unchecked((ulong)reader.GetInt64(22)),
            reader.GetInt32(23),
            reader.GetFloat(24),
            reader.GetFloat(25),
            reader.GetFloat(26),
            reader.GetString(27),
            reader.GetString(28),
            reader.GetString(29),
            reader.GetFloat(30),
            reader.GetFloat(31),
            isSqlite ? reader.GetInt32(32) != 0 : reader.GetBoolean(32),
            reader.GetInt64(33),
            new CharacterQuest(
                reader.GetInt32(34),
                isSqlite ? reader.GetInt32(35) != 0 : reader.GetBoolean(35),
                reader.GetInt64(36),
                isSqlite ? reader.GetInt32(37) != 0 : reader.GetBoolean(37),
                reader.GetString(39) is { Length: > 0 } questId ? questId : null),
            await reader.IsDBNullAsync(38, ct).ConfigureAwait(false) ? null : await reader.GetFieldValueAsync<byte[]>(38, ct).ConfigureAwait(false),
            new CharacterShrines(
                reader.GetInt32(40),
                await reader.IsDBNullAsync(41, ct).ConfigureAwait(false) ? null : reader.GetString(41)));
    }

    internal static void AddPostgresMutableParameters(NpgsqlParameterCollection parameters, CharacterRecord c)
    {
        _ = parameters.Add(new NpgsqlParameter("power", NpgsqlDbType.Bigint) { Value = unchecked((long)c.Power) });
        _ = parameters.Add(new NpgsqlParameter("appearance", NpgsqlDbType.Bytea) { Value = CharacterLookBinaryCodec.Serialize(c.Look) });
        _ = parameters.Add(new NpgsqlParameter("px", NpgsqlDbType.Real) { Value = c.PositionX });
        _ = parameters.Add(new NpgsqlParameter("py", NpgsqlDbType.Real) { Value = c.PositionY });
        _ = parameters.Add(new NpgsqlParameter("hp", NpgsqlDbType.Real) { Value = c.CurrentHealth });
        _ = parameters.Add(new NpgsqlParameter("max_hp", NpgsqlDbType.Real) { Value = c.MaxHealth });
        _ = parameters.Add(new NpgsqlParameter("slot", NpgsqlDbType.Smallint) { Value = (short)c.SelectedHotbarSlot });
        _ = parameters.Add(new NpgsqlParameter("inv", NpgsqlDbType.Bytea) { Value = c.InventoryBlob });
        _ = parameters.Add(new NpgsqlParameter("updated", NpgsqlDbType.TimestampTz) { Value = c.UpdatedAtUtc });
        _ = parameters.Add(new NpgsqlParameter("potential", NpgsqlDbType.Bigint) { Value = unchecked((long)c.Potential) });
        _ = parameters.Add(new NpgsqlParameter("mp", NpgsqlDbType.Real) { Value = c.CurrentMana });
        _ = parameters.Add(new NpgsqlParameter("max_mp", NpgsqlDbType.Real) { Value = c.MaxMana });
        _ = parameters.Add(new NpgsqlParameter("stam", NpgsqlDbType.Real) { Value = c.CurrentStamina });
        _ = parameters.Add(new NpgsqlParameter("max_stam", NpgsqlDbType.Real) { Value = c.MaxStamina });
        _ = parameters.Add(new NpgsqlParameter("class_id", NpgsqlDbType.Smallint) { Value = (short)c.Class });
        _ = parameters.Add(new NpgsqlParameter("cflags", NpgsqlDbType.Bigint) { Value = unchecked((long)(ulong)c.Flags) });
        _ = parameters.Add(new NpgsqlParameter("pblob", NpgsqlDbType.Bytea) { Value = c.ProgressionBlob ?? [] });
        _ = parameters.Add(new NpgsqlParameter("gold", NpgsqlDbType.Bigint) { Value = c.Gold });
        _ = parameters.Add(new NpgsqlParameter("diamonds", NpgsqlDbType.Bigint) { Value = c.Diamonds });
        _ = parameters.Add(new NpgsqlParameter("wseq", NpgsqlDbType.Bigint) { Value = unchecked((long)c.WalletSequence) });
        _ = parameters.Add(new NpgsqlParameter("pity", NpgsqlDbType.Integer) { Value = c.DiamondPity });
        _ = parameters.Add(new NpgsqlParameter("nfood", NpgsqlDbType.Real) { Value = c.NeedsFood });
        _ = parameters.Add(new NpgsqlParameter("nmal", NpgsqlDbType.Real) { Value = c.NeedsMalnutrition });
        _ = parameters.Add(new NpgsqlParameter("nrest", NpgsqlDbType.Real) { Value = c.NeedsRest });
        _ = parameters.Add(new NpgsqlParameter("nstatus", NpgsqlDbType.Text) { Value = c.StatusEffects ?? string.Empty });
        _ = parameters.Add(new NpgsqlParameter("world_id", NpgsqlDbType.Text) { Value = c.WorldId ?? "skyhaven" });
        _ = parameters.Add(new NpgsqlParameter("rworld_id", NpgsqlDbType.Text) { Value = c.ReturnWorldId ?? "overworld" });
        _ = parameters.Add(new NpgsqlParameter("rpx", NpgsqlDbType.Real) { Value = c.ReturnPositionX });
        _ = parameters.Add(new NpgsqlParameter("rpy", NpgsqlDbType.Real) { Value = c.ReturnPositionY });
        _ = parameters.Add(new NpgsqlParameter("has_ret", NpgsqlDbType.Boolean) { Value = c.HasReturnPosition });
        _ = parameters.Add(new NpgsqlParameter("last_online_utc", NpgsqlDbType.Bigint) { Value = c.LastOnlineUtcMs });
        _ = parameters.Add(new NpgsqlParameter("q_done", NpgsqlDbType.Integer) { Value = c.Quest.Completed });
        _ = parameters.Add(new NpgsqlParameter("q_accepted", NpgsqlDbType.Boolean) { Value = c.Quest.Accepted });
        _ = parameters.Add(new NpgsqlParameter("q_progress", NpgsqlDbType.Bigint) { Value = c.Quest.Progress });
        _ = parameters.Add(new NpgsqlParameter("q_hidden", NpgsqlDbType.Boolean) { Value = c.Quest.Hidden });
        _ = parameters.Add(new NpgsqlParameter("q_id", NpgsqlDbType.Text) { Value = c.Quest.QuestId ?? string.Empty });
        _ = parameters.Add(new NpgsqlParameter("pets", NpgsqlDbType.Bytea) { Value = (object?)c.Pets ?? DBNull.Value });
        _ = parameters.Add(new NpgsqlParameter("sh_day", NpgsqlDbType.Integer) { Value = c.Shrines.Day });
        _ = parameters.Add(new NpgsqlParameter("sh_tiles", NpgsqlDbType.Text) { Value = (object?)c.Shrines.Tiles ?? DBNull.Value });
    }

    internal static SqliteMutableParameters CreateSqliteMutableParameters(SqliteParameterCollection parameters) =>
        new(parameters);

    internal static void AddSqliteInsertParameters(SqliteParameterCollection parameters, CharacterRecord c)
    {
        _ = parameters.Add("@id", SqliteType.Text).Value = c.Id.ToString("D");
        _ = parameters.Add("@account_id", SqliteType.Text).Value = c.AccountId.ToString("D");
        _ = parameters.Add("@name", SqliteType.Text).Value = c.Name;
        SqliteMutableParameters mutable = new(parameters);
        mutable.Bind(c);
    }

    internal readonly struct SqliteMutableParameters(SqliteParameterCollection parameters)
    {
        private readonly SqliteParameter _power = parameters.Add("@power", SqliteType.Integer);
        private readonly SqliteParameter _appearance = parameters.Add("@appearance", SqliteType.Blob);
        private readonly SqliteParameter _px = parameters.Add("@px", SqliteType.Real);
        private readonly SqliteParameter _py = parameters.Add("@py", SqliteType.Real);
        private readonly SqliteParameter _hp = parameters.Add("@hp", SqliteType.Real);
        private readonly SqliteParameter _maxHp = parameters.Add("@max_hp", SqliteType.Real);
        private readonly SqliteParameter _slot = parameters.Add("@slot", SqliteType.Integer);
        private readonly SqliteParameter _inv = parameters.Add("@inv", SqliteType.Blob);
        private readonly SqliteParameter _updated = parameters.Add("@updated", SqliteType.Integer);
        private readonly SqliteParameter _potential = parameters.Add("@potential", SqliteType.Integer);
        private readonly SqliteParameter _mp = parameters.Add("@mp", SqliteType.Real);
        private readonly SqliteParameter _maxMp = parameters.Add("@max_mp", SqliteType.Real);
        private readonly SqliteParameter _stam = parameters.Add("@stam", SqliteType.Real);
        private readonly SqliteParameter _maxStam = parameters.Add("@max_stam", SqliteType.Real);
        private readonly SqliteParameter _classId = parameters.Add("@class_id", SqliteType.Integer);
        private readonly SqliteParameter _cflags = parameters.Add("@cflags", SqliteType.Integer);
        private readonly SqliteParameter _pblob = parameters.Add("@pblob", SqliteType.Blob);
        private readonly SqliteParameter _gold = parameters.Add("@gold", SqliteType.Integer);
        private readonly SqliteParameter _diamonds = parameters.Add("@diamonds", SqliteType.Integer);
        private readonly SqliteParameter _wseq = parameters.Add("@wseq", SqliteType.Integer);
        private readonly SqliteParameter _pity = parameters.Add("@pity", SqliteType.Integer);
        private readonly SqliteParameter _needsFood = parameters.Add("@nfood", SqliteType.Real);
        private readonly SqliteParameter _needsMal = parameters.Add("@nmal", SqliteType.Real);
        private readonly SqliteParameter _needsRest = parameters.Add("@nrest", SqliteType.Real);
        private readonly SqliteParameter _status = parameters.Add("@nstatus", SqliteType.Text);
        private readonly SqliteParameter _worldId = parameters.Add("@world_id", SqliteType.Text);
        private readonly SqliteParameter _returnWorldId = parameters.Add("@rworld_id", SqliteType.Text);
        private readonly SqliteParameter _returnPx = parameters.Add("@rpx", SqliteType.Real);
        private readonly SqliteParameter _returnPy = parameters.Add("@rpy", SqliteType.Real);
        private readonly SqliteParameter _hasReturn = parameters.Add("@has_ret", SqliteType.Integer);
        private readonly SqliteParameter _lastOnlineUtc = parameters.Add("@last_online_utc", SqliteType.Integer);
        private readonly SqliteParameter _questsDone = parameters.Add("@q_done", SqliteType.Integer);
        private readonly SqliteParameter _questAccepted = parameters.Add("@q_accepted", SqliteType.Integer);
        private readonly SqliteParameter _questProgress = parameters.Add("@q_progress", SqliteType.Integer);
        private readonly SqliteParameter _questHidden = parameters.Add("@q_hidden", SqliteType.Integer);
        private readonly SqliteParameter _questId = parameters.Add("@q_id", SqliteType.Text);
        private readonly SqliteParameter _pets = parameters.Add("@pets", SqliteType.Blob);
        private readonly SqliteParameter _shrineDay = parameters.Add("@sh_day", SqliteType.Integer);
        private readonly SqliteParameter _shrineTiles = parameters.Add("@sh_tiles", SqliteType.Text);

        public void Bind(CharacterRecord c)
        {
            _power.Value = unchecked((long)c.Power);
            _appearance.Value = CharacterLookBinaryCodec.Serialize(c.Look);
            _px.Value = c.PositionX;
            _py.Value = c.PositionY;
            _hp.Value = c.CurrentHealth;
            _maxHp.Value = c.MaxHealth;
            _slot.Value = (int)c.SelectedHotbarSlot;
            _inv.Value = c.InventoryBlob;
            _updated.Value = c.UpdatedAtUtc.ToUnixTimeMilliseconds();
            _potential.Value = unchecked((long)c.Potential);
            _mp.Value = c.CurrentMana;
            _maxMp.Value = c.MaxMana;
            _stam.Value = c.CurrentStamina;
            _maxStam.Value = c.MaxStamina;
            _classId.Value = (int)c.Class;
            _cflags.Value = unchecked((long)(ulong)c.Flags);
            _pblob.Value = c.ProgressionBlob ?? [];
            _gold.Value = c.Gold;
            _diamonds.Value = c.Diamonds;
            _wseq.Value = unchecked((long)c.WalletSequence);
            _pity.Value = c.DiamondPity;
            _needsFood.Value = c.NeedsFood;
            _needsMal.Value = c.NeedsMalnutrition;
            _needsRest.Value = c.NeedsRest;
            _status.Value = c.StatusEffects ?? string.Empty;
            _worldId.Value = c.WorldId ?? "skyhaven";
            _returnWorldId.Value = c.ReturnWorldId ?? "overworld";
            _returnPx.Value = c.ReturnPositionX;
            _returnPy.Value = c.ReturnPositionY;
            _hasReturn.Value = c.HasReturnPosition ? 1 : 0;
            _lastOnlineUtc.Value = c.LastOnlineUtcMs;
            _questsDone.Value = c.Quest.Completed;
            _questAccepted.Value = c.Quest.Accepted ? 1 : 0;
            _questProgress.Value = c.Quest.Progress;
            _questHidden.Value = c.Quest.Hidden ? 1 : 0;
            _questId.Value = c.Quest.QuestId ?? string.Empty;
            _pets.Value = (object?)c.Pets ?? DBNull.Value;
            _shrineDay.Value = c.Shrines.Day;
            _shrineTiles.Value = (object?)c.Shrines.Tiles ?? DBNull.Value;
        }
    }
}
