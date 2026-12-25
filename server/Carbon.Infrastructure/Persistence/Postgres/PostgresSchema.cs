// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>
/// The PostgreSQL schema of this build (ADR-119). An empty database gets it; a database of another version is refused and
/// left as it is. To change the schema, edit <c>SchemaSql</c> and raise <see cref="Version"/>.
/// </summary>
public sealed class PostgresSchema : IDatabaseSchema
{
    /// <summary>The version a database of this build carries.</summary>
    public const int Version = 9;

    private const long SchemaAdvisoryLockId = 0x434152424F4E4442L;

    private const string SchemaSql = """
        CREATE TABLE schema_version (
            version INTEGER NOT NULL
        );

        CREATE TABLE accounts (
            id                  UUID        PRIMARY KEY,
            username            VARCHAR(32) NOT NULL,
            normalized_username VARCHAR(32) NOT NULL UNIQUE,
            password_verifier   TEXT        NOT NULL,
            created_at_utc      TIMESTAMPTZ NOT NULL,
            is_banned           BOOLEAN     NOT NULL DEFAULT FALSE,
            role_id             VARCHAR(32) NOT NULL DEFAULT 'player' -- ADR-065
        );

        CREATE TABLE characters (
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
            progression_blob     BYTEA       NOT NULL DEFAULT ''::bytea,
            gold                 BIGINT      NOT NULL DEFAULT 0,
            diamonds             BIGINT      NOT NULL DEFAULT 0,
            wallet_sequence      BIGINT      NOT NULL DEFAULT 0,
            diamond_pity         INTEGER     NOT NULL DEFAULT 0,
            needs_food           REAL        NOT NULL DEFAULT -1,
            needs_malnutrition   REAL        NOT NULL DEFAULT 0,
            needs_rest           REAL        NOT NULL DEFAULT -1,
            status_effects       TEXT        NOT NULL DEFAULT '',
            world_id             TEXT        NOT NULL DEFAULT 'skyhaven',
            return_world_id      TEXT        NOT NULL DEFAULT 'overworld',
            return_position_x    REAL        NOT NULL DEFAULT 0,
            return_position_y    REAL        NOT NULL DEFAULT 0,
            has_return_position  BOOLEAN     NOT NULL DEFAULT FALSE,
            last_online_utc      BIGINT      NOT NULL DEFAULT 0, -- ADR-066
            pets                 BYTEA,                          -- ADR-104 D8: saved with the bag a treat came from
            quests_done          INTEGER     NOT NULL DEFAULT 0, -- ADR-107 D8: in this row, so a reward commits with it
            quest_accepted       BOOLEAN     NOT NULL DEFAULT FALSE,
            quest_progress       BIGINT      NOT NULL DEFAULT 0,
            quest_hidden         BOOLEAN     NOT NULL DEFAULT FALSE,
            quest_id             TEXT     NOT NULL DEFAULT '',
            shrine_day           INTEGER     NOT NULL DEFAULT 0, -- ADR-126 D12: the UTC day of the tiles
            shrine_tiles         TEXT,
            home_world           TEXT        NOT NULL DEFAULT '', -- ADR-139: the bed slept in last, empty for none
            home_x               INTEGER     NOT NULL DEFAULT 0,
            home_y               INTEGER     NOT NULL DEFAULT 0
        );

        CREATE INDEX ix_characters_account_id ON characters(account_id);
        CREATE UNIQUE INDEX ux_characters_lower_name ON characters(LOWER(name));

        -- ADR-050: per world, so Skyhaven tiles never leak into the overworld.
        CREATE TABLE world_chunk_deltas (
            world_id          TEXT        NOT NULL DEFAULT 'overworld',
            chunk_x           INTEGER     NOT NULL,
            chunk_y           INTEGER     NOT NULL,
            revision          BIGINT      NOT NULL,
            generator_version INTEGER     NOT NULL,
            payload           BYTEA       NOT NULL,
            updated_at_utc    TIMESTAMPTZ NOT NULL,
            PRIMARY KEY (world_id, chunk_x, chunk_y)
        );

        -- ADR-025: trader sales per restock epoch.
        CREATE TABLE trader_stock (
            trader_key        BIGINT      NOT NULL PRIMARY KEY,
            epoch             BIGINT      NOT NULL,
            sold              BYTEA       NOT NULL,
            updated_at_utc    TIMESTAMPTZ NOT NULL
        );

        -- ADR-026: the world's gameplay secret, one row. Server-only: never logged, never sent to clients.
        CREATE TABLE gameplay_secret (
            id                SMALLINT    NOT NULL PRIMARY KEY CHECK (id = 1),
            secret            BYTEA       NOT NULL,
            created_at_utc    TIMESTAMPTZ NOT NULL
        );

        -- ADR-128: what the terrain of this world grows from, one row written on the first boot.
        CREATE TABLE world_settings (
            id                SMALLINT NOT NULL PRIMARY KEY CHECK (id = 1),
            seed              BIGINT NOT NULL,
            frequency         DOUBLE PRECISION NOT NULL,
            tile_size         DOUBLE PRECISION NOT NULL,
            created_at_utc    TIMESTAMPTZ NOT NULL
        );

        -- ADR-037: only the SHA-256 of a token is stored; deleting the row revokes it.
        CREATE TABLE remember_tokens (
            token_hash        BYTEA       NOT NULL PRIMARY KEY,
            account_id        UUID        NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            created_at_utc    TIMESTAMPTZ NOT NULL,
            expires_at_utc    TIMESTAMPTZ NOT NULL
        );
        CREATE INDEX ix_remember_tokens_account_id ON remember_tokens(account_id);

        -- ADR-046: shared build and door permissions.
        CREATE TABLE build_permissions (
            owner_id       BIGINT      NOT NULL,
            guest_id       BIGINT      NOT NULL,
            updated_at_utc TIMESTAMPTZ NOT NULL,
            PRIMARY KEY (owner_id, guest_id)
        );

        -- ADR-058: block list and mute; chat lines are never stored.
        CREATE TABLE chat_moderation (
            character_id    UUID     NOT NULL PRIMARY KEY,
            blocked_names   TEXT     NOT NULL,
            muted_until_utc BIGINT   NOT NULL,
            mute_level      INTEGER  NOT NULL,
            updated_at_utc  BIGINT   NOT NULL
        );

        -- ADR-060: one row per side; a character is in at most one guild.
        CREATE TABLE friends (
            character_id   UUID    NOT NULL,
            friend_id      UUID    NOT NULL,
            friend_name    TEXT    NOT NULL,
            created_at_utc BIGINT  NOT NULL,
            PRIMARY KEY (character_id, friend_id)
        );
        CREATE TABLE guilds (
            guild_id       UUID    NOT NULL PRIMARY KEY,
            name           TEXT    NOT NULL,
            name_key       TEXT    NOT NULL UNIQUE,
            tag            TEXT    NOT NULL UNIQUE,
            created_at_utc BIGINT  NOT NULL,
            notice         TEXT    NOT NULL DEFAULT '',
            vault_level    INTEGER NOT NULL DEFAULT 1,
            donated_gold   BIGINT  NOT NULL DEFAULT 0,
            renown         INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE guild_members (
            character_id   UUID    NOT NULL PRIMARY KEY,
            guild_id       UUID    NOT NULL,
            character_name TEXT    NOT NULL,
            rank           INTEGER NOT NULL,
            joined_at_utc  BIGINT  NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_guild_members_guild ON guild_members (guild_id);

        -- ADR-066
        CREATE TABLE guild_applications (
            guild_id       UUID        NOT NULL,
            character_id   UUID        NOT NULL,
            character_name VARCHAR(32) NOT NULL,
            created_at_utc BIGINT      NOT NULL,
            PRIMARY KEY (guild_id, character_id)
        );
        CREATE INDEX ix_guild_applications_character ON guild_applications (character_id);

        -- ADR-077
        CREATE TABLE character_bounties (
            character_id   UUID        NOT NULL,
            day_number     INTEGER     NOT NULL,
            slot_index     SMALLINT    NOT NULL,
            state          SMALLINT    NOT NULL,
            progress       INTEGER     NOT NULL,
            updated_at_utc TIMESTAMPTZ NOT NULL,
            PRIMARY KEY (character_id, day_number, slot_index)
        );
        CREATE INDEX ix_character_bounties_char_day ON character_bounties (character_id, day_number);

        -- ADR-079
        CREATE TABLE character_codex (
            character_id          UUID        NOT NULL PRIMARY KEY,
            kills_blob            BYTEA       NOT NULL,
            discovered_biome_mask BIGINT      NOT NULL DEFAULT 0,
            discovered_items_blob BYTEA       NOT NULL,
            updated_at_utc        TIMESTAMPTZ NOT NULL
        );

        -- ADR-085, and ADR-099 D3 for the sockets.
        CREATE TABLE guild_vault_slots (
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
            sockets           INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (guild_id, slot)
        );
        CREATE TABLE guild_vault_log (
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
        CREATE INDEX ix_guild_vault_log_guild ON guild_vault_log (guild_id, seq);

        -- ADR-086
        CREATE TABLE auction_listings (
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
            enchant_count     INTEGER NOT NULL,
            sockets           INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_auction_listings_expiry ON auction_listings (state, expires_at_ms, listing_id);
        CREATE INDEX ix_auction_listings_price ON auction_listings (state, price, listing_id);
        CREATE INDEX ix_auction_listings_seller ON auction_listings (seller_id, state);
        CREATE INDEX ix_auction_listings_created ON auction_listings (created_op);
        CREATE INDEX ix_auction_listings_closed ON auction_listings (closed_op);
        CREATE TABLE auction_claims (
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
            enchant_count     INTEGER NOT NULL,
            sockets           INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_auction_claims_owner ON auction_claims (character_id, claimed_op, created_at_ms);
        CREATE INDEX ix_auction_claims_op ON auction_claims (claimed_op);

        -- ADR-088: one running hunt per character.
        CREATE TABLE treasure_hunts (
            character_id UUID    NOT NULL PRIMARY KEY,
            tier         INTEGER NOT NULL,
            world_id     TEXT    NOT NULL,
            tile_x       INTEGER NOT NULL,
            tile_y       INTEGER NOT NULL,
            centre_x     INTEGER NOT NULL,
            centre_y     INTEGER NOT NULL
        );

        -- ADR-095
        CREATE TABLE tower_progress (
            character_id  UUID   NOT NULL PRIMARY KEY,
            highest_floor INTEGER NOT NULL,
            week          INTEGER NOT NULL,
            claimed_mask  INTEGER NOT NULL
        );

        -- ADR-097
        CREATE TABLE guild_war_results (
            war_id          UUID NOT NULL PRIMARY KEY,
            first_guild_id  UUID NOT NULL,
            second_guild_id UUID NOT NULL,
            ended_at_ms     BIGINT NOT NULL,
            first_score     INTEGER NOT NULL,
            second_score    INTEGER NOT NULL,
            first_renown    INTEGER NOT NULL,
            second_renown   INTEGER NOT NULL
        );
        CREATE INDEX ix_guild_war_results_ended ON guild_war_results (ended_at_ms);

        -- ADR-103 D9
        CREATE TABLE farm_plots (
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

        -- ADR-108 D7
        CREATE TABLE character_achievements (
            character_id UUID NOT NULL PRIMARY KEY,
            counters     TEXT NOT NULL,
            earned       TEXT NOT NULL,
            title_id     TEXT NOT NULL
        );

        -- ADR-110 D8: letters, the counters that serialize concurrent sends, and the operation ids.
        CREATE TABLE mails (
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
        CREATE INDEX ix_mails_inbox ON mails (recipient_id, sent_at_ms, mail_id);
        CREATE INDEX ix_mails_expiry ON mails (expires_at_ms);
        CREATE TABLE mail_boxes (
            owner_id UUID NOT NULL PRIMARY KEY,
            received BIGINT NOT NULL
        );
        CREATE TABLE mail_send_days (
            sender_id UUID NOT NULL,
            day       BIGINT NOT NULL,
            sent      BIGINT NOT NULL,
            PRIMARY KEY (sender_id, day)
        );
        CREATE TABLE mail_operations (
            operation_id UUID NOT NULL PRIMARY KEY,
            at_ms        BIGINT NOT NULL
        );

        -- ADR-106 D9
        CREATE TABLE rift_progress (
            character_id UUID NOT NULL PRIMARY KEY,
            best_tier    INTEGER NOT NULL,
            day          INTEGER NOT NULL,
            taken        INTEGER NOT NULL
        );
        """;

    // NULL: no table is here (those an extension brought do not count). -1: tables and no version, which another
    // program or an older build made.
    private const string VersionSql = """
        SELECT CASE
                 WHEN to_regclass('schema_version') IS NOT NULL THEN 1
                 WHEN EXISTS (
                        SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                        WHERE n.nspname = current_schema() AND c.relkind IN ('r', 'p', 'f')
                          AND NOT EXISTS (SELECT 1 FROM pg_depend d
                                          WHERE d.classid = 'pg_class'::regclass AND d.objid = c.oid AND d.deptype = 'e'))
                 THEN -1
               END;
        """;

    private readonly NpgsqlDataSource _dataSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresSchema"/> class.
    /// </summary>
    /// <param name="dataSource">PostgreSQL data source.</param>
    public PostgresSchema(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task EnsureAsync(CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        // Two servers starting together: the second waits here and then finds the schema of the first.
        NpgsqlCommand lockCmd = new("SELECT pg_advisory_xact_lock(@lock_id);", conn, tx);
        await using (ConfiguredAsyncDisposable lockScope = lockCmd.ConfigureAwait(false))
        {
            _ = lockCmd.Parameters.AddWithValue("lock_id", SchemaAdvisoryLockId);
            _ = await lockCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        long? found = await ScalarAsync(conn, tx, VersionSql, ct).ConfigureAwait(false);
        if (found == 1)
        {
            found = await ScalarAsync(conn, tx, "SELECT version FROM schema_version;", ct).ConfigureAwait(false) ?? -1;
        }
        else if (found is null)
        {
            NpgsqlCommand create = new(SchemaSql, conn, tx);
            await using (ConfiguredAsyncDisposable createScope = create.ConfigureAwait(false))
            {
                _ = await create.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            NpgsqlCommand mark = new("INSERT INTO schema_version (version) VALUES (@version);", conn, tx);
            await using (ConfiguredAsyncDisposable markScope = mark.ConfigureAwait(false))
            {
                _ = mark.Parameters.AddWithValue("version", Version);
                _ = await mark.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await tx.CommitAsync(ct).ConfigureAwait(false);
            return;
        }

        if (found != Version)
        {
            throw new SchemaVersionException(
                string.Create(CultureInfo.InvariantCulture, $"The PostgreSQL database {conn.Database} on {conn.Host}:{conn.Port}"),
                found < 0 ? null : found, Version,
                "point the server's connection string at an empty database");
        }
    }

    private static async Task<long?> ScalarAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string sql, CancellationToken ct)
    {
#pragma warning disable CA2100 // Every caller passes a compile-time constant.
        NpgsqlCommand command = new(sql, conn, tx);
#pragma warning restore CA2100
        await using ConfiguredAsyncDisposable scope = command.ConfigureAwait(false);
        return await command.ExecuteScalarAsync(ct).ConfigureAwait(false) switch
        {
            int value => value,
            long value => value,
            _ => null,
        };
    }
}
