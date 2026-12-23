// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>
/// Idempotent pure-SQL schema migrator for PostgreSQL protected by a transaction advisory lock.
/// </summary>
public sealed class PostgresSchemaMigrator : ISchemaMigrator
{
    private const long MigrationAdvisoryLockId = 0x434152424F4E4442L;

    private const string EnsureMigrationsTableSql = """
        CREATE TABLE IF NOT EXISTS schema_migrations (
            id          TEXT        PRIMARY KEY,
            applied_utc TIMESTAMPTZ NOT NULL DEFAULT now()
        );
        """;

    private const string InitialSchemaSql = """
        CREATE TABLE IF NOT EXISTS accounts (
            id                  UUID        PRIMARY KEY,
            username            VARCHAR(32) NOT NULL,
            normalized_username VARCHAR(32) NOT NULL UNIQUE,
            password_hash       BYTEA       NOT NULL,
            password_salt       BYTEA       NOT NULL,
            created_at_utc      TIMESTAMPTZ NOT NULL,
            is_banned           BOOLEAN     NOT NULL DEFAULT FALSE
        );

        CREATE TABLE IF NOT EXISTS characters (
            id                   UUID        PRIMARY KEY,
            account_id           UUID        NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            name                 VARCHAR(32) NOT NULL UNIQUE,
            power                BIGINT      NOT NULL DEFAULT 100,
            appearance           BYTEA       NOT NULL DEFAULT '\x'::bytea,
            position_x           REAL        NOT NULL,
            position_y           REAL        NOT NULL,
            current_health       REAL        NOT NULL,
            max_health           REAL        NOT NULL,
            selected_hotbar_slot SMALLINT    NOT NULL DEFAULT 0,
            inventory_blob       BYTEA       NOT NULL,
            updated_at_utc       TIMESTAMPTZ NOT NULL,
            potential            BIGINT      NOT NULL DEFAULT 0,
            current_mana         REAL        NOT NULL DEFAULT 80.0,
            max_mana             REAL        NOT NULL DEFAULT 80.0,
            current_stamina      REAL        NOT NULL DEFAULT 100.0,
            max_stamina          REAL        NOT NULL DEFAULT 100.0,
            class_id             SMALLINT    NOT NULL DEFAULT 0,
            character_flags      BIGINT      NOT NULL DEFAULT 1,
            skill_flags          BIGINT      NOT NULL DEFAULT 0,
            progression_blob     BYTEA       NOT NULL DEFAULT ''::bytea,
            gold                 BIGINT      NOT NULL DEFAULT 0,
            diamonds             BIGINT      NOT NULL DEFAULT 0,
            wallet_sequence      BIGINT      NOT NULL DEFAULT 0,
            diamond_pity         INTEGER     NOT NULL DEFAULT 0,
            needs_food           REAL        NOT NULL DEFAULT -1,
            needs_malnutrition   REAL        NOT NULL DEFAULT 0,
            needs_poison_seconds REAL        NOT NULL DEFAULT 0,
            needs_rest           REAL        NOT NULL DEFAULT -1,
            status_effects       TEXT        NOT NULL DEFAULT '',
            world_id             TEXT        NOT NULL DEFAULT 'skyhaven',
            return_world_id      TEXT        NOT NULL DEFAULT 'overworld',
            return_position_x    REAL        NOT NULL DEFAULT 0,
            return_position_y    REAL        NOT NULL DEFAULT 0,
            has_return_position  BOOLEAN     NOT NULL DEFAULT FALSE
        );

        CREATE INDEX IF NOT EXISTS ix_characters_account_id ON characters(account_id);
        CREATE UNIQUE INDEX IF NOT EXISTS ux_characters_lower_name ON characters(LOWER(name));

        CREATE TABLE IF NOT EXISTS world_chunk_deltas (
            chunk_x           INTEGER     NOT NULL,
            chunk_y           INTEGER     NOT NULL,
            revision          BIGINT      NOT NULL,
            generator_version INTEGER     NOT NULL,
            payload           BYTEA       NOT NULL,
            updated_at_utc    TIMESTAMPTZ NOT NULL,
            PRIMARY KEY (chunk_x, chunk_y)
        );
        """;

    // ADR-025: trader sales per restock epoch (stock is derived from the gameplay secret and the epoch). A separate
    // migration, not part of 0001_initial, so databases created before villages also get the table.
    private const string TraderStockSql = """
        CREATE TABLE IF NOT EXISTS trader_stock (
            trader_key        BIGINT      NOT NULL PRIMARY KEY,
            epoch             BIGINT      NOT NULL,
            sold              BYTEA       NOT NULL,
            updated_at_utc    TIMESTAMPTZ NOT NULL
        );
        """;

    // ADR-026: the world's gameplay secret (one row). Server-only: never logged, never sent to clients.
    private const string GameplaySecretSql = """
        CREATE TABLE IF NOT EXISTS gameplay_secret (
            id                SMALLINT    NOT NULL PRIMARY KEY CHECK (id = 1),
            secret            BYTEA       NOT NULL,
            created_at_utc    TIMESTAMPTZ NOT NULL
        );
        """;

    // ADR-037: remember-me tokens. Only the SHA-256 of a token is stored; deleting the row revokes it.
    private const string RememberTokensSql = """
        CREATE TABLE IF NOT EXISTS remember_tokens (
            token_hash        BYTEA       NOT NULL PRIMARY KEY,
            account_id        UUID        NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            created_at_utc    TIMESTAMPTZ NOT NULL,
            expires_at_utc    TIMESTAMPTZ NOT NULL
        );

        CREATE INDEX IF NOT EXISTS ix_remember_tokens_account_id ON remember_tokens(account_id);
        """;

    private readonly NpgsqlDataSource _dataSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresSchemaMigrator"/> class.
    /// </summary>
    /// <param name="dataSource">PostgreSQL data source.</param>
    public PostgresSchemaMigrator(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task MigrateAsync(CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        NpgsqlCommand lockCmd = new("SELECT pg_advisory_xact_lock(@lock_id);", conn, tx);
        await using (ConfiguredAsyncDisposable lockScope = lockCmd.ConfigureAwait(false))
        {
            _ = lockCmd.Parameters.AddWithValue("lock_id", MigrationAdvisoryLockId);
            _ = await lockCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        NpgsqlCommand ensureCmd = new(EnsureMigrationsTableSql, conn, tx);
        await using (ConfiguredAsyncDisposable ensureScope = ensureCmd.ConfigureAwait(false))
        {
            _ = await ensureCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        bool alreadyApplied;
        NpgsqlCommand checkCmd = new("SELECT EXISTS (SELECT 1 FROM schema_migrations WHERE id = @id);", conn, tx);
        await using (ConfiguredAsyncDisposable checkScope = checkCmd.ConfigureAwait(false))
        {
            _ = checkCmd.Parameters.AddWithValue("id", "0001_initial");
            object? scalar = await checkCmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
            alreadyApplied = scalar is true;
        }

        if (!alreadyApplied)
        {
            NpgsqlCommand schemaCmd = new(InitialSchemaSql, conn, tx);
            await using (ConfiguredAsyncDisposable schemaScope = schemaCmd.ConfigureAwait(false))
            {
                _ = await schemaCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            NpgsqlCommand markCmd = new("INSERT INTO schema_migrations (id) VALUES (@id);", conn, tx);
            await using ConfiguredAsyncDisposable markScope = markCmd.ConfigureAwait(false);
            _ = markCmd.Parameters.AddWithValue("id", "0001_initial");
            _ = await markCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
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
                owner_id       BIGINT      NOT NULL,
                guest_id       BIGINT      NOT NULL,
                updated_at_utc TIMESTAMPTZ NOT NULL,
                PRIMARY KEY (owner_id, guest_id)
            );
            """,
            ct).ConfigureAwait(false);

        // Widen characters.experience from 32-bit INTEGER to 64-bit BIGINT to match uint range without truncation.
        // 0001_initial no longer creates the column, so only a database that still has it is altered.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0026_character_experience_bigint",
            """
            DO $$
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = current_schema() AND table_name = 'characters' AND column_name = 'experience') THEN
                    ALTER TABLE characters ALTER COLUMN experience TYPE BIGINT;
                END IF;
            END $$;
            """,
            ct).ConfigureAwait(false);

        // ADR-050: isolate persisted chunk deltas per world_id so Skyhaven doors/tiles never leak into Overworld.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0027_world_chunk_deltas_world_id",
            """
            ALTER TABLE world_chunk_deltas ADD COLUMN IF NOT EXISTS world_id TEXT NOT NULL DEFAULT 'overworld';
            ALTER TABLE world_chunk_deltas DROP CONSTRAINT IF EXISTS world_chunk_deltas_pkey;
            ALTER TABLE world_chunk_deltas ADD PRIMARY KEY (world_id, chunk_x, chunk_y);
            """,
            ct).ConfigureAwait(false);

        // ADR-058: each character's chat block list and mute (chat lines are never stored).
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0028_chat_moderation",
            """
            CREATE TABLE IF NOT EXISTS chat_moderation (
                character_id    UUID     NOT NULL PRIMARY KEY,
                blocked_names   TEXT     NOT NULL,
                muted_until_utc BIGINT   NOT NULL,
                mute_level      INTEGER  NOT NULL,
                updated_at_utc  BIGINT   NOT NULL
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
                character_id   UUID    NOT NULL,
                friend_id      UUID    NOT NULL,
                friend_name    TEXT    NOT NULL,
                created_at_utc BIGINT  NOT NULL,
                PRIMARY KEY (character_id, friend_id)
            );
            CREATE TABLE IF NOT EXISTS guilds (
                guild_id       UUID    NOT NULL PRIMARY KEY,
                name           TEXT    NOT NULL,
                name_key       TEXT    NOT NULL UNIQUE,
                tag            TEXT    NOT NULL UNIQUE,
                created_at_utc BIGINT  NOT NULL
            );
            CREATE TABLE IF NOT EXISTS guild_members (
                character_id   UUID    NOT NULL PRIMARY KEY,
                guild_id       UUID    NOT NULL,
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
            ALTER TABLE accounts ADD COLUMN IF NOT EXISTS role_id VARCHAR(32) NOT NULL DEFAULT 'player';
            """,
            ct).ConfigureAwait(false);

        // ADR-066: Last online unix ms per character, guild notice/MOTD, and persisted guild join applications.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0031_social_hub_extensions",
            """
            ALTER TABLE characters ADD COLUMN IF NOT EXISTS last_online_utc BIGINT NOT NULL DEFAULT 0;
            ALTER TABLE guilds ADD COLUMN IF NOT EXISTS notice TEXT NOT NULL DEFAULT '';
            CREATE TABLE IF NOT EXISTS guild_applications (
                guild_id       UUID        NOT NULL,
                character_id   UUID        NOT NULL,
                character_name VARCHAR(32) NOT NULL,
                created_at_utc BIGINT      NOT NULL,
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
                character_id   UUID        NOT NULL,
                day_number     INTEGER     NOT NULL,
                slot_index     SMALLINT    NOT NULL,
                state          SMALLINT    NOT NULL,
                progress       INTEGER     NOT NULL,
                updated_at_utc TIMESTAMPTZ NOT NULL,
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
                character_id          UUID        NOT NULL PRIMARY KEY,
                kills_blob            BYTEA       NOT NULL,
                discovered_biome_mask BIGINT      NOT NULL DEFAULT 0,
                discovered_items_blob BYTEA       NOT NULL,
                updated_at_utc        TIMESTAMPTZ NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0034_guild_vault",
            """
            ALTER TABLE guilds ADD COLUMN IF NOT EXISTS vault_level INTEGER NOT NULL DEFAULT 1;
            ALTER TABLE guilds ADD COLUMN IF NOT EXISTS donated_gold BIGINT NOT NULL DEFAULT 0;
            ALTER TABLE guild_members ADD COLUMN IF NOT EXISTS joined_at_utc BIGINT NOT NULL DEFAULT 0;
            CREATE TABLE IF NOT EXISTS guild_vault_slots (
                guild_id          UUID    NOT NULL,
                slot              INTEGER NOT NULL,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       BIGINT NOT NULL,
                durability        REAL    NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL    NOT NULL,
                enchant_lines     BIGINT NOT NULL,
                enchant_count     INTEGER NOT NULL,
                PRIMARY KEY (guild_id, slot)
            );
            CREATE TABLE IF NOT EXISTS guild_vault_log (
                op_id          UUID    NOT NULL PRIMARY KEY,
                guild_id       UUID    NOT NULL,
                seq            BIGINT NOT NULL,
                character_id   UUID    NOT NULL,
                character_name TEXT    NOT NULL,
                kind           INTEGER NOT NULL,
                item_id        INTEGER NOT NULL,
                amount         BIGINT NOT NULL,
                at_ms          BIGINT NOT NULL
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
                listing_id        BIGINT NOT NULL PRIMARY KEY,
                created_op        UUID NOT NULL,
                closed_op         UUID,
                state             INTEGER NOT NULL,
                seller_id         UUID NOT NULL,
                seller_account    UUID NOT NULL,
                seller_name       TEXT NOT NULL,
                category          INTEGER NOT NULL,
                tier              INTEGER NOT NULL,
                price             BIGINT NOT NULL,
                expires_at_ms     BIGINT NOT NULL,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       BIGINT NOT NULL,
                durability        REAL NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL NOT NULL,
                enchant_lines     BIGINT NOT NULL,
                enchant_count     INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_auction_listings_expiry ON auction_listings (state, expires_at_ms, listing_id);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_price ON auction_listings (state, price, listing_id);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_seller ON auction_listings (seller_id, state);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_created ON auction_listings (created_op);
            CREATE INDEX IF NOT EXISTS ix_auction_listings_closed ON auction_listings (closed_op);
            CREATE TABLE IF NOT EXISTS auction_claims (
                listing_id        BIGINT NOT NULL PRIMARY KEY,
                character_id      UUID NOT NULL,
                gold              BIGINT NOT NULL,
                created_at_ms     BIGINT NOT NULL,
                claimed_op        UUID,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       BIGINT NOT NULL,
                durability        REAL NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL NOT NULL,
                enchant_lines     BIGINT NOT NULL,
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
                character_id UUID    NOT NULL PRIMARY KEY,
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
                character_id  UUID   NOT NULL PRIMARY KEY,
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
            ALTER TABLE guilds ADD COLUMN IF NOT EXISTS renown INTEGER NOT NULL DEFAULT 0;
            CREATE TABLE IF NOT EXISTS guild_war_results (
                war_id          UUID NOT NULL PRIMARY KEY,
                first_guild_id  UUID NOT NULL,
                second_guild_id UUID NOT NULL,
                ended_at_ms     BIGINT NOT NULL,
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
                owner_id      BIGINT  NOT NULL,
                crop          INTEGER NOT NULL,
                planted_at    BIGINT  NOT NULL,
                grown_seconds BIGINT  NOT NULL,
                settled_at    BIGINT  NOT NULL,
                watered_until BIGINT  NOT NULL,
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
            ALTER TABLE characters ADD COLUMN IF NOT EXISTS pets BYTEA;
            """,
            ct).ConfigureAwait(false);

        // ADR-107 D8: the quest chain is saved in the character's own row, so a reward commits with it.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0043_character_quests",
            """
            ALTER TABLE characters ADD COLUMN quests_done INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE characters ADD COLUMN quest_accepted BOOLEAN NOT NULL DEFAULT FALSE;
            ALTER TABLE characters ADD COLUMN quest_progress BIGINT NOT NULL DEFAULT 0;
            ALTER TABLE characters ADD COLUMN quest_hidden BOOLEAN NOT NULL DEFAULT FALSE;
            """,
            ct).ConfigureAwait(false);

        // ADR-108 D7: achievement progress and the shown title.
        await ApplyDdlMigrationAsync(
            conn,
            tx,
            "0044_character_achievements",
            """
            CREATE TABLE IF NOT EXISTS character_achievements (
                character_id UUID NOT NULL PRIMARY KEY,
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
                sender_id      UUID NOT NULL,
                sender_name    TEXT NOT NULL,
                recipient_id   UUID NOT NULL,
                recipient_name TEXT NOT NULL,
                body           TEXT NOT NULL,
                gold           BIGINT NOT NULL,
                items          BYTEA NOT NULL,
                has_contents   BIGINT NOT NULL,
                sent_at_ms     BIGINT NOT NULL,
                expires_at_ms  BIGINT NOT NULL,
                is_read        BIGINT NOT NULL,
                returned       BIGINT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_mails_inbox ON mails (recipient_id, sent_at_ms, mail_id);
            CREATE INDEX IF NOT EXISTS ix_mails_expiry ON mails (expires_at_ms);
            CREATE TABLE IF NOT EXISTS mail_boxes (
                owner_id UUID NOT NULL PRIMARY KEY,
                received BIGINT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS mail_send_days (
                sender_id UUID NOT NULL,
                day       BIGINT NOT NULL,
                sent      BIGINT NOT NULL,
                PRIMARY KEY (sender_id, day)
            );
            CREATE TABLE IF NOT EXISTS mail_operations (
                operation_id UUID NOT NULL PRIMARY KEY,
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
                character_id UUID NOT NULL PRIMARY KEY,
                best_tier    INTEGER NOT NULL,
                day          INTEGER NOT NULL,
                taken        INTEGER NOT NULL
            );
            """,
            ct).ConfigureAwait(false);

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Applies an idempotent DDL migration once and records <paramref name="migrationId"/>.</summary>
    private static async Task ApplyDdlMigrationAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        string migrationId,
        string ddl,
        CancellationToken ct)
    {
        NpgsqlCommand check = new("SELECT EXISTS (SELECT 1 FROM schema_migrations WHERE id = @id);", conn, tx);
        await using (ConfiguredAsyncDisposable checkScope = check.ConfigureAwait(false))
        {
            _ = check.Parameters.AddWithValue("id", migrationId);
            if (await check.ExecuteScalarAsync(ct).ConfigureAwait(false) is true)
            {
                return;
            }
        }

#pragma warning disable CA2100 // DDL is a compile-time constant, never user input.
        NpgsqlCommand apply = new(ddl, conn, tx);
#pragma warning restore CA2100
        await using (ConfiguredAsyncDisposable applyScope = apply.ConfigureAwait(false))
        {
            _ = await apply.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        NpgsqlCommand mark = new("INSERT INTO schema_migrations (id) VALUES (@id);", conn, tx);
        await using ConfiguredAsyncDisposable markScope = mark.ConfigureAwait(false);
        _ = mark.Parameters.AddWithValue("id", migrationId);
        _ = await mark.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
