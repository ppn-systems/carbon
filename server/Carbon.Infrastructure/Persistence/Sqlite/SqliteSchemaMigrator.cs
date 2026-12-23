// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>
/// Idempotent pure-SQLite schema migrator using <c>Microsoft.Data.Sqlite</c> with zero reflection.
/// </summary>
public sealed class SqliteSchemaMigrator : ISchemaMigrator
{
    private const string EnsureMigrationsTableSql = """
        CREATE TABLE IF NOT EXISTS schema_migrations (
            id          TEXT PRIMARY KEY,
            applied_utc TEXT NOT NULL
        );
        """;

    private const string InitialSchemaSql = """
        CREATE TABLE IF NOT EXISTS accounts (
            id                  TEXT    PRIMARY KEY,
            username            TEXT    NOT NULL,
            normalized_username TEXT    NOT NULL UNIQUE,
            password_hash       BLOB    NOT NULL,
            password_salt       BLOB    NOT NULL,
            created_at_utc      INTEGER NOT NULL,
            is_banned           INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS characters (
            id                   TEXT    PRIMARY KEY,
            account_id           TEXT    NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            name                 TEXT    NOT NULL UNIQUE,
            power                INTEGER NOT NULL DEFAULT 100,
            appearance           BLOB    NOT NULL DEFAULT X'',
            position_x           REAL    NOT NULL,
            position_y           REAL    NOT NULL,
            current_health       REAL    NOT NULL,
            max_health           REAL    NOT NULL,
            selected_hotbar_slot INTEGER NOT NULL DEFAULT 0,
            inventory_blob       BLOB    NOT NULL,
            updated_at_utc       INTEGER NOT NULL,
            potential            INTEGER NOT NULL DEFAULT 0,
            current_mana         REAL    NOT NULL DEFAULT 80.0,
            max_mana             REAL    NOT NULL DEFAULT 80.0,
            current_stamina      REAL    NOT NULL DEFAULT 100.0,
            max_stamina          REAL    NOT NULL DEFAULT 100.0,
            class_id             INTEGER NOT NULL DEFAULT 0,
            character_flags      INTEGER NOT NULL DEFAULT 1,
            skill_flags          INTEGER NOT NULL DEFAULT 0,
            progression_blob     BLOB    NOT NULL DEFAULT X'',
            gold                 INTEGER NOT NULL DEFAULT 0,
            diamonds             INTEGER NOT NULL DEFAULT 0,
            wallet_sequence      INTEGER NOT NULL DEFAULT 0,
            diamond_pity         INTEGER NOT NULL DEFAULT 0,
            needs_food           REAL    NOT NULL DEFAULT -1,
            needs_malnutrition   REAL    NOT NULL DEFAULT 0,
            needs_poison_seconds REAL    NOT NULL DEFAULT 0,
            needs_rest           REAL    NOT NULL DEFAULT -1,
            status_effects       TEXT    NOT NULL DEFAULT '',
            world_id             TEXT    NOT NULL DEFAULT 'skyhaven',
            return_world_id      TEXT    NOT NULL DEFAULT 'overworld',
            return_position_x    REAL    NOT NULL DEFAULT 0,
            return_position_y    REAL    NOT NULL DEFAULT 0,
            has_return_position  INTEGER NOT NULL DEFAULT 0
        );

        CREATE INDEX IF NOT EXISTS ix_characters_account_id ON characters(account_id);
        CREATE UNIQUE INDEX IF NOT EXISTS ux_characters_lower_name ON characters(LOWER(name));

        CREATE TABLE IF NOT EXISTS world_chunk_deltas (
            chunk_x           INTEGER NOT NULL,
            chunk_y           INTEGER NOT NULL,
            revision          INTEGER NOT NULL,
            generator_version INTEGER NOT NULL,
            payload           BLOB    NOT NULL,
            updated_at_utc    INTEGER NOT NULL,
            PRIMARY KEY (chunk_x, chunk_y)
        );
        """;

    // ADR-025: trader sales per restock epoch (stock is derived from the gameplay secret and the epoch). A separate
    // migration, not part of 0001_initial, so databases created before villages also get the table.
    private const string TraderStockSql = """
        CREATE TABLE IF NOT EXISTS trader_stock (
            trader_key        INTEGER NOT NULL PRIMARY KEY,
            epoch             INTEGER NOT NULL,
            sold              BLOB    NOT NULL,
            updated_at_utc    INTEGER NOT NULL
        );
        """;

    // ADR-026: the world's gameplay secret (one row). Server-only: never logged, never sent to clients.
    private const string GameplaySecretSql = """
        CREATE TABLE IF NOT EXISTS gameplay_secret (
            id                INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
            secret            BLOB    NOT NULL,
            created_at_utc    INTEGER NOT NULL
        );
        """;

    // ADR-037: remember-me tokens. Only the SHA-256 of a token is stored; deleting the row revokes it.
    private const string RememberTokensSql = """
        CREATE TABLE IF NOT EXISTS remember_tokens (
            token_hash        BLOB    NOT NULL PRIMARY KEY,
            account_id        TEXT    NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            created_at_utc    INTEGER NOT NULL,
            expires_at_utc    INTEGER NOT NULL
        );

        CREATE INDEX IF NOT EXISTS ix_remember_tokens_account_id ON remember_tokens(account_id);
        """;

    private readonly SqliteConnectionFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteSchemaMigrator"/> class.
    /// </summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteSchemaMigrator(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task MigrateAsync(CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteTransaction tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        SqliteCommand ensure = new(EnsureMigrationsTableSql, conn, tx);
        await using (ConfiguredAsyncDisposable ensureScope = ensure.ConfigureAwait(false))
        {
            _ = await ensure.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        bool exists;
        SqliteCommand check = new("SELECT 1 FROM schema_migrations WHERE id = @id LIMIT 1;", conn, tx);
        await using (ConfiguredAsyncDisposable checkScope = check.ConfigureAwait(false))
        {
            _ = check.Parameters.AddWithValue("@id", "0001_initial");
            object? scalar = await check.ExecuteScalarAsync(ct).ConfigureAwait(false);
            exists = scalar is not null && scalar != DBNull.Value;
        }

        if (!exists)
        {
            SqliteCommand ddl = new(InitialSchemaSql, conn, tx);
            await using (ConfiguredAsyncDisposable ddlScope = ddl.ConfigureAwait(false))
            {
                _ = await ddl.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            SqliteCommand insert = new("INSERT INTO schema_migrations (id, applied_utc) VALUES (@id, @utc);", conn, tx);
            await using ConfiguredAsyncDisposable insertScope = insert.ConfigureAwait(false);
            _ = insert.Parameters.AddWithValue("@id", "0001_initial");
            _ = insert.Parameters.AddWithValue("@utc", DateTimeOffset.UtcNow.ToString("O"));
            _ = await insert.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        // ADR-026: secret key for gameplay rolls, persisted so trader stock survives restarts.
        await ApplyDdlMigrationAsync(conn, tx, "0008_gameplay_secret", GameplaySecretSql, ct).ConfigureAwait(false);

        await ApplyDdlMigrationAsync(conn, tx, "0009_trader_stock", TraderStockSql, ct).ConfigureAwait(false);

        // ADR-037: remember-me token hashes.
        await ApplyDdlMigrationAsync(conn, tx, "0020_remember_tokens", RememberTokensSql, ct).ConfigureAwait(false);

        // ADR-046: persisted shared build/door permissions.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0025_build_permissions",
            """
            CREATE TABLE IF NOT EXISTS build_permissions (
                owner_id       INTEGER NOT NULL,
                guest_id       INTEGER NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                PRIMARY KEY (owner_id, guest_id)
            );
            """,
            ct).ConfigureAwait(false);

        await EnsureCharacterWorldColumnsAsync(conn, tx, ct).ConfigureAwait(false);

        // ADR-050: isolate persisted chunk deltas per world_id so Skyhaven doors/tiles never leak into Overworld.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0027_world_chunk_deltas_world_id",
            """
            DROP TABLE IF EXISTS world_chunk_deltas;
            CREATE TABLE world_chunk_deltas (
                world_id          TEXT    NOT NULL DEFAULT 'overworld',
                chunk_x           INTEGER NOT NULL,
                chunk_y           INTEGER NOT NULL,
                revision          INTEGER NOT NULL,
                generator_version INTEGER NOT NULL,
                payload           BLOB    NOT NULL,
                updated_at_utc    INTEGER NOT NULL,
                PRIMARY KEY (world_id, chunk_x, chunk_y)
            );
            """,
            ct).ConfigureAwait(false);

        // ADR-058: each character's chat block list and mute (chat lines are never stored).
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0028_chat_moderation",
            """
            CREATE TABLE IF NOT EXISTS chat_moderation (
                character_id    TEXT    NOT NULL PRIMARY KEY,
                blocked_names   TEXT    NOT NULL,
                muted_until_utc INTEGER NOT NULL,
                mute_level      INTEGER NOT NULL,
                updated_at_utc  INTEGER NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        // ADR-060: friend lists (one row per side) and guilds with their members (a character is in at most one guild).
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0029_friends_guilds",
            """
            CREATE TABLE IF NOT EXISTS friends (
                character_id   TEXT    NOT NULL,
                friend_id      TEXT    NOT NULL,
                friend_name    TEXT    NOT NULL,
                created_at_utc INTEGER NOT NULL,
                PRIMARY KEY (character_id, friend_id)
            );
            CREATE TABLE IF NOT EXISTS guilds (
                guild_id       TEXT    NOT NULL PRIMARY KEY,
                name           TEXT    NOT NULL,
                name_key       TEXT    NOT NULL UNIQUE,
                tag            TEXT    NOT NULL UNIQUE,
                created_at_utc INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS guild_members (
                character_id   TEXT    NOT NULL PRIMARY KEY,
                guild_id       TEXT    NOT NULL,
                character_name TEXT    NOT NULL,
                rank           INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_guild_members_guild ON guild_members (guild_id);
            """,
            ct).ConfigureAwait(false);

        // ADR-065: Config-driven RBAC role identifier per account.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0030_account_roles",
            """
            ALTER TABLE accounts ADD COLUMN role_id TEXT NOT NULL DEFAULT 'player';
            """,
            ct).ConfigureAwait(false);

        // ADR-066: Last online unix ms per character, guild notice/MOTD, and persisted guild join applications.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0031_social_hub_extensions",
            """
            ALTER TABLE characters ADD COLUMN last_online_utc INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE guilds ADD COLUMN notice TEXT NOT NULL DEFAULT '';
            CREATE TABLE IF NOT EXISTS guild_applications (
                guild_id       TEXT    NOT NULL,
                character_id   TEXT    NOT NULL,
                character_name TEXT    NOT NULL,
                created_at_utc INTEGER NOT NULL,
                PRIMARY KEY (guild_id, character_id)
            );
            CREATE INDEX IF NOT EXISTS ix_guild_applications_character ON guild_applications (character_id);
            """,
            ct).ConfigureAwait(false);

        // ADR-077: Per-character daily bounty board contract progress.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0032_character_bounties",
            """
            CREATE TABLE IF NOT EXISTS character_bounties (
                character_id   TEXT    NOT NULL,
                day_number     INTEGER NOT NULL,
                slot_index     INTEGER NOT NULL,
                state          INTEGER NOT NULL,
                progress       INTEGER NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                PRIMARY KEY (character_id, day_number, slot_index)
            );
            CREATE INDEX IF NOT EXISTS ix_character_bounties_char_day ON character_bounties (character_id, day_number);
            """,
            ct).ConfigureAwait(false);

        // ADR-079: Per-character Codex, Bestiary kills, discovered biomes/items, and Cosmetic Wardrobe.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0033_character_codex",
            """
            CREATE TABLE IF NOT EXISTS character_codex (
                character_id          TEXT    NOT NULL PRIMARY KEY,
                kills_blob            BLOB    NOT NULL,
                discovered_biome_mask INTEGER NOT NULL DEFAULT 0,
                discovered_items_blob BLOB    NOT NULL,
                updated_at_utc        INTEGER NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0034_guild_vault",
            """
            ALTER TABLE guilds ADD COLUMN vault_level INTEGER NOT NULL DEFAULT 1;
            ALTER TABLE guilds ADD COLUMN donated_gold INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE guild_members ADD COLUMN joined_at_utc INTEGER NOT NULL DEFAULT 0;
            CREATE TABLE IF NOT EXISTS guild_vault_slots (
                guild_id          TEXT    NOT NULL,
                slot              INTEGER NOT NULL,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       INTEGER NOT NULL,
                durability        REAL    NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL    NOT NULL,
                enchant_lines     INTEGER NOT NULL,
                enchant_count     INTEGER NOT NULL,
                PRIMARY KEY (guild_id, slot)
            );
            CREATE TABLE IF NOT EXISTS guild_vault_log (
                op_id          TEXT    NOT NULL PRIMARY KEY,
                guild_id       TEXT    NOT NULL,
                seq            INTEGER NOT NULL,
                character_id   TEXT    NOT NULL,
                character_name TEXT    NOT NULL,
                kind           INTEGER NOT NULL,
                item_id        INTEGER NOT NULL,
                amount         INTEGER NOT NULL,
                at_ms          INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_guild_vault_log_guild ON guild_vault_log (guild_id, seq);
            """,
            ct).ConfigureAwait(false);

        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0035_auction_house",
            """
            CREATE TABLE IF NOT EXISTS auction_listings (
                listing_id        INTEGER NOT NULL PRIMARY KEY,
                created_op        TEXT NOT NULL,
                closed_op         TEXT,
                state             INTEGER NOT NULL,
                seller_id         TEXT NOT NULL,
                seller_account    TEXT NOT NULL,
                seller_name       TEXT NOT NULL,
                category          INTEGER NOT NULL,
                tier              INTEGER NOT NULL,
                price             INTEGER NOT NULL,
                expires_at_ms     INTEGER NOT NULL,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       INTEGER NOT NULL,
                durability        REAL NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL NOT NULL,
                enchant_lines     INTEGER NOT NULL,
                enchant_count     INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_auction_listings_expiry ON auction_listings (state, expires_at_ms, listing_id);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_price ON auction_listings (state, price, listing_id);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_seller ON auction_listings (seller_id, state);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_created ON auction_listings (created_op);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_closed ON auction_listings (closed_op);
            CREATE TABLE IF NOT EXISTS auction_claims (
                listing_id        INTEGER NOT NULL PRIMARY KEY,
                character_id      TEXT NOT NULL,
                gold              INTEGER NOT NULL,
                created_at_ms     INTEGER NOT NULL,
                claimed_op        TEXT,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       INTEGER NOT NULL,
                durability        REAL NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL NOT NULL,
                enchant_lines     INTEGER NOT NULL,
                enchant_count     INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_auction_claims_owner ON auction_claims (character_id, claimed_op, created_at_ms);
            CREATE INDEX IF NOT EXISTS ix_auction_claims_op ON auction_claims (claimed_op);
            """,
            ct).ConfigureAwait(false);

        // ADR-088: One running treasure hunt per character.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0036_treasure_hunt",
            """
            CREATE TABLE IF NOT EXISTS treasure_hunts (
                character_id TEXT    NOT NULL PRIMARY KEY,
                tier         INTEGER NOT NULL,
                world_id     TEXT    NOT NULL,
                tile_x       INTEGER NOT NULL,
                tile_y       INTEGER NOT NULL,
                centre_x     INTEGER NOT NULL,
                centre_y     INTEGER NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        // ADR-095: highest cleared tower floor and the milestones paid this week.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0037_tower_progress",
            """
            CREATE TABLE IF NOT EXISTS tower_progress (
                character_id  TEXT   NOT NULL PRIMARY KEY,
                highest_floor INTEGER NOT NULL,
                week          INTEGER NOT NULL,
                claimed_mask  INTEGER NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        // ADR-097: guild renown and the fought wars, for the daily limits.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0038_guild_war",
            """
            ALTER TABLE guilds ADD COLUMN renown INTEGER NOT NULL DEFAULT 0;
            CREATE TABLE IF NOT EXISTS guild_war_results (
                war_id          TEXT NOT NULL PRIMARY KEY,
                first_guild_id  TEXT NOT NULL,
                second_guild_id TEXT NOT NULL,
                ended_at_ms     INTEGER NOT NULL,
                first_score     INTEGER NOT NULL,
                second_score    INTEGER NOT NULL,
                first_renown    INTEGER NOT NULL,
                second_renown   INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_guild_war_results_ended ON guild_war_results (ended_at_ms);
            """,
            ct).ConfigureAwait(false);

        // ADR-099 D3: items stored by column keep their socketed gems.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0039_gem_sockets",
            """
            ALTER TABLE guild_vault_slots ADD COLUMN sockets INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE auction_listings ADD COLUMN sockets INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE auction_claims ADD COLUMN sockets INTEGER NOT NULL DEFAULT 0;
            """,
            ct).ConfigureAwait(false);

        // ADR-103 D9: farm plots and their crops.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0040_farm_plots",
            """
            CREATE TABLE IF NOT EXISTS farm_plots (
                world_id      TEXT    NOT NULL,
                tile_x        INTEGER NOT NULL,
                tile_y        INTEGER NOT NULL,
                owner_id      INTEGER  NOT NULL,
                crop          INTEGER NOT NULL,
                planted_at    INTEGER  NOT NULL,
                grown_seconds INTEGER  NOT NULL,
                settled_at    INTEGER  NOT NULL,
                watered_until INTEGER  NOT NULL,
                PRIMARY KEY (world_id, tile_x, tile_y)
            );
            """,
            ct).ConfigureAwait(false);

        // ADR-104 D8: the stable and the chosen pet, saved with the bag a treat came from.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0041_character_pets",
            """
            ALTER TABLE characters ADD COLUMN pets BLOB;
            """,
            ct).ConfigureAwait(false);

        // ADR-107 D8: the quest chain is saved in the character's own row, so a reward commits with it.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0043_character_quests",
            """
            ALTER TABLE characters ADD COLUMN quests_done INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE characters ADD COLUMN quest_accepted INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE characters ADD COLUMN quest_progress INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE characters ADD COLUMN quest_hidden INTEGER NOT NULL DEFAULT 0;
            """,
            ct).ConfigureAwait(false);

        // ADR-108 D7: achievement progress and the shown title.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0044_character_achievements",
            """
            CREATE TABLE IF NOT EXISTS character_achievements (
                character_id TEXT NOT NULL PRIMARY KEY,
                counters     TEXT NOT NULL,
                earned       TEXT NOT NULL,
                title_id     TEXT NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        // ADR-110 D8: letters, the per-character counters that serialize concurrent sends, and the operation ids.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0045_mail",
            """
            CREATE TABLE IF NOT EXISTS mails (
                mail_id        BIGINT NOT NULL PRIMARY KEY,
                sender_id      TEXT NOT NULL,
                sender_name    TEXT NOT NULL,
                recipient_id   TEXT NOT NULL,
                recipient_name TEXT NOT NULL,
                body           TEXT NOT NULL,
                gold           BIGINT NOT NULL,
                items          BLOB NOT NULL,
                has_contents   INTEGER NOT NULL,
                sent_at_ms     BIGINT NOT NULL,
                expires_at_ms  BIGINT NOT NULL,
                is_read        INTEGER NOT NULL,
                returned       INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_mails_inbox ON mails (recipient_id, sent_at_ms, mail_id);
            CREATE INDEX IF NOT EXISTS ix_mails_expiry ON mails (expires_at_ms);
            CREATE TABLE IF NOT EXISTS mail_boxes (
                owner_id TEXT NOT NULL PRIMARY KEY,
                received BIGINT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS mail_send_days (
                sender_id TEXT NOT NULL,
                day       BIGINT NOT NULL,
                sent      INTEGER NOT NULL,
                PRIMARY KEY (sender_id, day)
            );
            CREATE TABLE IF NOT EXISTS mail_operations (
                operation_id TEXT NOT NULL PRIMARY KEY,
                at_ms        BIGINT NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        // ADR-106 D9: highest tier and the rewards of the day.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0042_rift_progress",
            """
            CREATE TABLE IF NOT EXISTS rift_progress (
                character_id TEXT NOT NULL PRIMARY KEY,
                best_tier    INTEGER NOT NULL,
                day          INTEGER NOT NULL,
                taken        INTEGER NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static readonly (string Name, string Ddl)[] s_characterWorldColumns =
    [
        ("world_id", "ALTER TABLE characters ADD COLUMN world_id TEXT NOT NULL DEFAULT 'skyhaven';"),
        ("return_world_id", "ALTER TABLE characters ADD COLUMN return_world_id TEXT NOT NULL DEFAULT 'overworld';"),
        ("return_position_x", "ALTER TABLE characters ADD COLUMN return_position_x REAL NOT NULL DEFAULT 0;"),
        ("return_position_y", "ALTER TABLE characters ADD COLUMN return_position_y REAL NOT NULL DEFAULT 0;"),
        ("has_return_position", "ALTER TABLE characters ADD COLUMN has_return_position INTEGER NOT NULL DEFAULT 0;"),
    ];

    private static async Task EnsureCharacterWorldColumnsAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        CancellationToken ct)
    {
        HashSet<string> existing = new(StringComparer.OrdinalIgnoreCase);
        SqliteCommand pragma = new("PRAGMA table_info(characters);", conn, tx);
        await using (ConfiguredAsyncDisposable pragmaScope = pragma.ConfigureAwait(false))
        {
            DbDataReader reader = await pragma.ExecuteReaderAsync(ct).ConfigureAwait(false);
            await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                _ = existing.Add(reader.GetString(1));
            }
        }

        for (int i = 0; i < s_characterWorldColumns.Length; i++)
        {
            (string name, string ddl) = s_characterWorldColumns[i];
            if (existing.Contains(name))
            {
                continue;
            }

#pragma warning disable CA2100 // DDL is a compile-time constant, never user input.
            SqliteCommand alter = new(ddl, conn, tx);
#pragma warning restore CA2100
            await using ConfiguredAsyncDisposable alterScope = alter.ConfigureAwait(false);
            _ = await alter.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    /// <summary>Applies an idempotent DDL migration once and records <paramref name="migrationId"/>.</summary>
    private static async Task ApplyDdlMigrationAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string migrationId,
        string ddl,
        CancellationToken ct)
    {
        SqliteCommand check = new("SELECT 1 FROM schema_migrations WHERE id = @id LIMIT 1;", conn, tx);
        await using (ConfiguredAsyncDisposable checkScope = check.ConfigureAwait(false))
        {
            _ = check.Parameters.AddWithValue("@id", migrationId);
            object? scalar = await check.ExecuteScalarAsync(ct).ConfigureAwait(false);
            if (scalar is not null && scalar != DBNull.Value)
            {
                return;
            }
        }

#pragma warning disable CA2100 // DDL is a compile-time constant, never user input.
        SqliteCommand apply = new(ddl, conn, tx);
#pragma warning restore CA2100
        await using (ConfiguredAsyncDisposable applyScope = apply.ConfigureAwait(false))
        {
            _ = await apply.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        SqliteCommand mark = new("INSERT INTO schema_migrations (id, applied_utc) VALUES (@id, @utc);", conn, tx);
        await using ConfiguredAsyncDisposable markScope = mark.ConfigureAwait(false);
        _ = mark.Parameters.AddWithValue("@id", migrationId);
        _ = mark.Parameters.AddWithValue("@utc", DateTimeOffset.UtcNow.ToString("O"));
        _ = await mark.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
