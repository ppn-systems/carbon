// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>
/// The SQLite schema of this build (ADR-119). An empty database gets it; a database of another version is refused and
/// left as it is. To change the schema, edit <c>SchemaSql</c> and raise <see cref="Version"/>.
/// </summary>
public sealed class SqliteSchema : IDatabaseSchema
{
    /// <summary>The version a database of this build carries.</summary>
    public const int Version = 9;

    private const string SchemaSql = """
        CREATE TABLE schema_version (
            version INTEGER NOT NULL
        );

        CREATE TABLE accounts (
            id                  TEXT    PRIMARY KEY,
            username            TEXT    NOT NULL,
            normalized_username TEXT    NOT NULL UNIQUE,
            password_verifier   TEXT    NOT NULL,
            created_at_utc      INTEGER NOT NULL,
            is_banned           INTEGER NOT NULL DEFAULT 0,
            role_id             TEXT    NOT NULL DEFAULT 'player' -- ADR-065
        );

        CREATE TABLE characters (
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
            progression_blob     BLOB    NOT NULL DEFAULT X'',
            gold                 INTEGER NOT NULL DEFAULT 0,
            diamonds             INTEGER NOT NULL DEFAULT 0,
            wallet_sequence      INTEGER NOT NULL DEFAULT 0,
            diamond_pity         INTEGER NOT NULL DEFAULT 0,
            needs_food           REAL    NOT NULL DEFAULT -1,
            needs_malnutrition   REAL    NOT NULL DEFAULT 0,
            needs_rest           REAL    NOT NULL DEFAULT -1,
            status_effects       TEXT    NOT NULL DEFAULT '',
            world_id             TEXT    NOT NULL DEFAULT 'skyhaven',
            return_world_id      TEXT    NOT NULL DEFAULT 'overworld',
            return_position_x    REAL    NOT NULL DEFAULT 0,
            return_position_y    REAL    NOT NULL DEFAULT 0,
            has_return_position  INTEGER NOT NULL DEFAULT 0,
            last_online_utc      INTEGER NOT NULL DEFAULT 0, -- ADR-066
            pets                 BLOB,                       -- ADR-104 D8: saved with the bag a treat came from
            quests_done          INTEGER NOT NULL DEFAULT 0, -- ADR-107 D8: in this row, so a reward commits with it
            quest_accepted       INTEGER NOT NULL DEFAULT 0,
            quest_progress       INTEGER NOT NULL DEFAULT 0,
            quest_hidden         INTEGER NOT NULL DEFAULT 0,
            quest_id             TEXT  NOT NULL DEFAULT '',
            shrine_day           INTEGER NOT NULL DEFAULT 0, -- ADR-126 D12: the UTC day of the tiles
            shrine_tiles         TEXT,
            home_world           TEXT NOT NULL DEFAULT '', -- ADR-139: the bed slept in last, empty for none
            home_x               INTEGER NOT NULL DEFAULT 0,
            home_y               INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_characters_account_id ON characters(account_id);
        CREATE UNIQUE INDEX ux_characters_lower_name ON characters(LOWER(name));

        -- ADR-050: per world, so Skyhaven tiles never leak into the overworld.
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

        -- ADR-025: trader sales per restock epoch.
        CREATE TABLE trader_stock (
            trader_key        INTEGER NOT NULL PRIMARY KEY,
            epoch             INTEGER NOT NULL,
            sold              BLOB    NOT NULL,
            updated_at_utc    INTEGER NOT NULL
        );

        -- ADR-026: the world's gameplay secret, one row. Server-only: never logged, never sent to clients.
        CREATE TABLE gameplay_secret (
            id                INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
            secret            BLOB    NOT NULL,
            created_at_utc    INTEGER NOT NULL
        );

        -- ADR-128: what the terrain of this world grows from, one row written on the first boot.
        CREATE TABLE world_settings (
            id                INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
            seed              INTEGER NOT NULL,
            frequency         REAL    NOT NULL,
            tile_size         REAL    NOT NULL,
            created_at_utc    INTEGER NOT NULL
        );

        -- ADR-037: only the SHA-256 of a token is stored; deleting the row revokes it.
        CREATE TABLE remember_tokens (
            token_hash        BLOB    NOT NULL PRIMARY KEY,
            account_id        TEXT    NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
            created_at_utc    INTEGER NOT NULL,
            expires_at_utc    INTEGER NOT NULL
        );
        CREATE INDEX ix_remember_tokens_account_id ON remember_tokens(account_id);

        -- ADR-046: shared build and door permissions.
        CREATE TABLE build_permissions (
            owner_id       INTEGER NOT NULL,
            guest_id       INTEGER NOT NULL,
            updated_at_utc INTEGER NOT NULL,
            PRIMARY KEY (owner_id, guest_id)
        );

        -- ADR-058: block list and mute; chat lines are never stored.
        CREATE TABLE chat_moderation (
            character_id    TEXT    NOT NULL PRIMARY KEY,
            blocked_names   TEXT    NOT NULL,
            muted_until_utc INTEGER NOT NULL,
            mute_level      INTEGER NOT NULL,
            updated_at_utc  INTEGER NOT NULL
        );

        -- ADR-060: one row per side; a character is in at most one guild.
        CREATE TABLE friends (
            character_id   TEXT    NOT NULL,
            friend_id      TEXT    NOT NULL,
            friend_name    TEXT    NOT NULL,
            created_at_utc INTEGER NOT NULL,
            PRIMARY KEY (character_id, friend_id)
        );
        CREATE TABLE guilds (
            guild_id       TEXT    NOT NULL PRIMARY KEY,
            name           TEXT    NOT NULL,
            name_key       TEXT    NOT NULL UNIQUE,
            tag            TEXT    NOT NULL UNIQUE,
            created_at_utc INTEGER NOT NULL,
            notice         TEXT    NOT NULL DEFAULT '',
            vault_level    INTEGER NOT NULL DEFAULT 1,
            donated_gold   INTEGER NOT NULL DEFAULT 0,
            renown         INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE guild_members (
            character_id   TEXT    NOT NULL PRIMARY KEY,
            guild_id       TEXT    NOT NULL,
            character_name TEXT    NOT NULL,
            rank           INTEGER NOT NULL,
            joined_at_utc  INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_guild_members_guild ON guild_members (guild_id);

        -- ADR-066
        CREATE TABLE guild_applications (
            guild_id       TEXT    NOT NULL,
            character_id   TEXT    NOT NULL,
            character_name TEXT    NOT NULL,
            created_at_utc INTEGER NOT NULL,
            PRIMARY KEY (guild_id, character_id)
        );
        CREATE INDEX ix_guild_applications_character ON guild_applications (character_id);

        -- ADR-077
        CREATE TABLE character_bounties (
            character_id   TEXT    NOT NULL,
            day_number     INTEGER NOT NULL,
            slot_index     INTEGER NOT NULL,
            state          INTEGER NOT NULL,
            progress       INTEGER NOT NULL,
            updated_at_utc INTEGER NOT NULL,
            PRIMARY KEY (character_id, day_number, slot_index)
        );
        CREATE INDEX ix_character_bounties_char_day ON character_bounties (character_id, day_number);

        -- ADR-079
        CREATE TABLE character_codex (
            character_id          TEXT    NOT NULL PRIMARY KEY,
            kills_blob            BLOB    NOT NULL,
            discovered_biome_mask INTEGER NOT NULL DEFAULT 0,
            discovered_items_blob BLOB    NOT NULL,
            updated_at_utc        INTEGER NOT NULL
        );

        -- ADR-085, and ADR-099 D3 for the sockets.
        CREATE TABLE guild_vault_slots (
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
            sockets           INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (guild_id, slot)
        );
        CREATE TABLE guild_vault_log (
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
        CREATE INDEX ix_guild_vault_log_guild ON guild_vault_log (guild_id, seq);

        -- ADR-086
        CREATE TABLE auction_listings (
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
            enchant_count     INTEGER NOT NULL,
            sockets           INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_auction_listings_expiry ON auction_listings (state, expires_at_ms, listing_id);
        CREATE INDEX ix_auction_listings_price ON auction_listings (state, price, listing_id);
        CREATE INDEX ix_auction_listings_seller ON auction_listings (seller_id, state);
        CREATE INDEX ix_auction_listings_created ON auction_listings (created_op);
        CREATE INDEX ix_auction_listings_closed ON auction_listings (closed_op);
        CREATE TABLE auction_claims (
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
            enchant_count     INTEGER NOT NULL,
            sockets           INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_auction_claims_owner ON auction_claims (character_id, claimed_op, created_at_ms);
        CREATE INDEX ix_auction_claims_op ON auction_claims (claimed_op);

        -- ADR-088: one running hunt per character.
        CREATE TABLE treasure_hunts (
            character_id TEXT    NOT NULL PRIMARY KEY,
            tier         INTEGER NOT NULL,
            world_id     TEXT    NOT NULL,
            tile_x       INTEGER NOT NULL,
            tile_y       INTEGER NOT NULL,
            centre_x     INTEGER NOT NULL,
            centre_y     INTEGER NOT NULL
        );

        -- ADR-095
        CREATE TABLE tower_progress (
            character_id  TEXT   NOT NULL PRIMARY KEY,
            highest_floor INTEGER NOT NULL,
            week          INTEGER NOT NULL,
            claimed_mask  INTEGER NOT NULL
        );

        -- ADR-097
        CREATE TABLE guild_war_results (
            war_id          TEXT NOT NULL PRIMARY KEY,
            first_guild_id  TEXT NOT NULL,
            second_guild_id TEXT NOT NULL,
            ended_at_ms     INTEGER NOT NULL,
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
            owner_id      INTEGER  NOT NULL,
            crop          INTEGER NOT NULL,
            planted_at    INTEGER  NOT NULL,
            grown_seconds INTEGER  NOT NULL,
            settled_at    INTEGER  NOT NULL,
            watered_until INTEGER  NOT NULL,
            PRIMARY KEY (world_id, tile_x, tile_y)
        );

        -- ADR-108 D7
        CREATE TABLE character_achievements (
            character_id TEXT NOT NULL PRIMARY KEY,
            counters     TEXT NOT NULL,
            earned       TEXT NOT NULL,
            title_id     TEXT NOT NULL
        );

        -- ADR-110 D8: letters, the counters that serialize concurrent sends, and the operation ids.
        CREATE TABLE mails (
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
        CREATE INDEX ix_mails_inbox ON mails (recipient_id, sent_at_ms, mail_id);
        CREATE INDEX ix_mails_expiry ON mails (expires_at_ms);
        CREATE TABLE mail_boxes (
            owner_id TEXT NOT NULL PRIMARY KEY,
            received BIGINT NOT NULL
        );
        CREATE TABLE mail_send_days (
            sender_id TEXT NOT NULL,
            day       BIGINT NOT NULL,
            sent      INTEGER NOT NULL,
            PRIMARY KEY (sender_id, day)
        );
        CREATE TABLE mail_operations (
            operation_id TEXT NOT NULL PRIMARY KEY,
            at_ms        BIGINT NOT NULL
        );

        -- ADR-106 D9
        CREATE TABLE rift_progress (
            character_id TEXT NOT NULL PRIMARY KEY,
            best_tier    INTEGER NOT NULL,
            day          INTEGER NOT NULL,
            taken        INTEGER NOT NULL
        );
        """;

    // NULL: the database is empty. -1: it has tables and no version, so another build made it.
    private const string VersionSql = """
        SELECT CASE
                 WHEN EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'schema_version') THEN 1
                 WHEN EXISTS (SELECT 1 FROM sqlite_master WHERE type = 'table') THEN -1
               END;
        """;

    private readonly SqliteConnectionFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteSchema"/> class.
    /// </summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteSchema(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task EnsureAsync(CancellationToken ct = default)
    {
        // The factory's connections switch the file to WAL, which writes to it: look through a read-only one first.
        SqliteConnectionStringBuilder reader = new(_factory.ConnectionString) { Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        if (File.Exists(reader.DataSource))
        {
            SqliteConnection probe = new(reader.ConnectionString);
            await using ConfiguredAsyncDisposable probeScope = probe.ConfigureAwait(false);
            await probe.OpenAsync(ct).ConfigureAwait(false);
            _ = await this.IsCurrentAsync(probe, transaction: null, ct).ConfigureAwait(false);
        }

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        // Takes the write lock at once, so two hosts starting together cannot both find the database empty.
        SqliteTransaction tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        if (await this.IsCurrentAsync(conn, tx, ct).ConfigureAwait(false))
        {
            return;
        }

        SqliteCommand create = new(SchemaSql, conn, tx);
        await using (ConfiguredAsyncDisposable createScope = create.ConfigureAwait(false))
        {
            _ = await create.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        SqliteCommand mark = new("INSERT INTO schema_version (version) VALUES (@version);", conn, tx);
        await using (ConfiguredAsyncDisposable markScope = mark.ConfigureAwait(false))
        {
            _ = mark.Parameters.AddWithValue("@version", Version);
            _ = await mark.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Whether the database has this build's schema; <see langword="false"/> when it is empty.</summary>
    /// <exception cref="SchemaVersionException">It holds the schema of another version.</exception>
    private async Task<bool> IsCurrentAsync(SqliteConnection conn, SqliteTransaction? transaction, CancellationToken ct)
    {
        long? found = await ScalarAsync(conn, transaction, VersionSql, ct).ConfigureAwait(false);
        if (found == 1)
        {
            found = await ScalarAsync(conn, transaction, "SELECT version FROM schema_version;", ct).ConfigureAwait(false) ?? -1;
        }
        else if (found is null)
        {
            return false;
        }

        if (found == Version)
        {
            return true;
        }

        string file = Path.GetFullPath(new SqliteConnectionStringBuilder(_factory.ConnectionString).DataSource);
        throw new SchemaVersionException(
            $"The database file {file}", found < 0 ? null : found, Version,
            "give the server the path of a new database file");
    }

    private static async Task<long?> ScalarAsync(SqliteConnection conn, SqliteTransaction? transaction, string sql, CancellationToken ct)
    {
#pragma warning disable CA2100 // Every caller passes a compile-time constant.
        SqliteCommand command = new(sql, conn, transaction);
#pragma warning restore CA2100
        await using ConfiguredAsyncDisposable scope = command.ConfigureAwait(false);
        return await command.ExecuteScalarAsync(ct).ConfigureAwait(false) is long value ? value : null;
    }
}
