// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Items.Races;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Shared character SQL statements and <see cref="DbDataReader"/> mapping used by both SQLite and PostgreSQL stores.
/// </summary>
internal static class CharacterPersistenceSql
{
    internal const string ListSql = """
        SELECT id, account_id, name, level, appearance, position_x, position_y,
               current_health, max_health, selected_hotbar_slot, inventory_blob, updated_at_utc,
               experience, current_mana, max_mana, current_stamina, max_stamina,
               class_id, character_flags, skill_flags, progression_blob,
               gold, diamonds, wallet_sequence, diamond_pity,
               needs_food, needs_malnutrition, needs_poison_seconds, needs_rest, status_effects
        FROM characters
        WHERE account_id = @account_id
        ORDER BY name ASC;
        """;

    internal const string FindSql = """
        SELECT id, account_id, name, level, appearance, position_x, position_y,
               current_health, max_health, selected_hotbar_slot, inventory_blob, updated_at_utc,
               experience, current_mana, max_mana, current_stamina, max_stamina,
               class_id, character_flags, skill_flags, progression_blob,
               gold, diamonds, wallet_sequence, diamond_pity,
               needs_food, needs_malnutrition, needs_poison_seconds, needs_rest, status_effects
        FROM characters
        WHERE id = @id
        LIMIT 1;
        """;

    internal const string InsertSql = """
        INSERT INTO characters (
            id, account_id, name, level, appearance, position_x, position_y,
            current_health, max_health, selected_hotbar_slot, inventory_blob, updated_at_utc,
            experience, current_mana, max_mana, current_stamina, max_stamina,
            class_id, character_flags, skill_flags, progression_blob,
            gold, diamonds, wallet_sequence, diamond_pity,
            needs_food, needs_malnutrition, needs_poison_seconds, needs_rest, status_effects)
        VALUES (@id, @account_id, @name, @level, @appearance, @px, @py, @hp, @max_hp, @slot, @inv, @updated, @xp, @mp, @max_mp, @stam, @max_stam, @class_id, @cflags, @sflags, @pblob, @gold, @diamonds, @wseq, @pity, @nfood, @nmal, @npoison, @nrest, @nstatus)
        ON CONFLICT (name) DO NOTHING;
        """;

    internal const string UpdateSql = """
        UPDATE characters
        SET level = @level,
            position_x = @px,
            position_y = @py,
            current_health = @hp,
            max_health = @max_hp,
            selected_hotbar_slot = @slot,
            inventory_blob = @inv,
            updated_at_utc = @updated,
            experience = @xp,
            current_mana = @mp,
            max_mana = @max_mp,
            current_stamina = @stam,
            max_stamina = @max_stam,
            class_id = @class_id,
            character_flags = @cflags,
            skill_flags = @sflags,
            progression_blob = @pblob,
            gold = @gold,
            diamonds = @diamonds,
            wallet_sequence = @wseq,
            diamond_pity = @pity,
            needs_food = @nfood,
            needs_malnutrition = @nmal,
            needs_poison_seconds = @npoison,
            needs_rest = @nrest,
            status_effects = @nstatus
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
        byte[] progBlob = await reader.IsDBNullAsync(20, ct).ConfigureAwait(false)
            ? []
            : await reader.GetFieldValueAsync<byte[]>(20, ct).ConfigureAwait(false);

        return new CharacterRecord(
            id,
            accountId,
            reader.GetString(2),
            (ushort)reader.GetInt32(3),
            CharacterLookBinaryCodec.Deserialize(appearance),
            reader.GetFloat(5),
            reader.GetFloat(6),
            reader.GetFloat(7),
            reader.GetFloat(8),
            selectedSlot,
            inv,
            updated,
            (uint)Math.Max(0L, reader.GetInt64(12)),
            reader.GetFloat(13),
            reader.GetFloat(14),
            reader.GetFloat(15),
            reader.GetFloat(16),
            (HeroArchetypeClass)(byte)Math.Clamp(rawClass, 0, 255),
            (CharacterTraits)unchecked((ulong)reader.GetInt64(18)),
            (CharacterSkillMask)unchecked((ulong)reader.GetInt64(19)),
            progBlob,
            reader.GetInt64(21),
            reader.GetInt64(22),
            unchecked((ulong)reader.GetInt64(23)),
            reader.GetInt32(24),
            reader.GetFloat(25),
            reader.GetFloat(26),
            reader.GetFloat(27),
            reader.GetFloat(28),
            reader.GetString(29));
    }
}
