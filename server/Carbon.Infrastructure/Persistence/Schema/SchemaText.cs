// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Infrastructure.Persistence.Schema;

/// <summary>
/// The schema of this build, written once for both databases (ADR-167). A dialect gives the four words the two write
/// differently: an id, a large number, bytes and a yes or no. A time is Unix milliseconds in a column that ends in
/// <c>_ms</c>. To change the schema, edit this statement and raise <see cref="DatabaseSchema.Version"/>.
/// </summary>
internal static class SchemaText
{
    public static string For(SchemaDialect dialect)
    {
        string id = dialect.Id;
        string large = dialect.Large;
        string bytes = dialect.Bytes;
        string flag = dialect.Flag;
        string emptyBytes = dialect.EmptyBytes;
        return $"""
            CREATE TABLE schema_version (
                version INTEGER NOT NULL
            );

            CREATE TABLE accounts (
                id                  {id}    PRIMARY KEY,
                username            TEXT    NOT NULL,
                normalized_username TEXT    NOT NULL UNIQUE,
                password_verifier   TEXT    NOT NULL,
                created_at_ms       {large} NOT NULL,
                is_banned           {flag}  NOT NULL DEFAULT FALSE,
                role_id             TEXT    NOT NULL DEFAULT 'player' -- ADR-065
            );

            CREATE TABLE characters (
                id                   {id}    PRIMARY KEY,
                account_id           {id}    NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
                name                 TEXT    NOT NULL UNIQUE,
                power                {large} NOT NULL DEFAULT 100,
                appearance           {bytes} NOT NULL DEFAULT {emptyBytes},
                position_x           REAL    NOT NULL,
                position_y           REAL    NOT NULL,
                current_health       REAL    NOT NULL,
                max_health           REAL    NOT NULL,
                selected_hotbar_slot INTEGER NOT NULL DEFAULT 0,
                inventory_blob       {bytes} NOT NULL,
                updated_at_ms        {large} NOT NULL,
                potential            {large} NOT NULL DEFAULT 0,
                current_mana         REAL    NOT NULL DEFAULT 80.0,
                max_mana             REAL    NOT NULL DEFAULT 80.0,
                current_stamina      REAL    NOT NULL DEFAULT 100.0,
                max_stamina          REAL    NOT NULL DEFAULT 100.0,
                class_id             INTEGER NOT NULL DEFAULT 0,
                character_flags      {large} NOT NULL DEFAULT 1,
                progression_blob     {bytes} NOT NULL DEFAULT {emptyBytes},
                gold                 {large} NOT NULL DEFAULT 0,
                diamonds             {large} NOT NULL DEFAULT 0,
                wallet_sequence      {large} NOT NULL DEFAULT 0,
                diamond_pity         INTEGER NOT NULL DEFAULT 0,
                needs_food           REAL    NOT NULL DEFAULT -1,
                needs_malnutrition   REAL    NOT NULL DEFAULT 0,
                needs_rest           REAL    NOT NULL DEFAULT -1,
                status_effects       TEXT    NOT NULL DEFAULT '',
                world_id             TEXT    NOT NULL DEFAULT 'skyhaven',
                return_world_id      TEXT    NOT NULL DEFAULT 'overworld',
                return_position_x    REAL    NOT NULL DEFAULT 0,
                return_position_y    REAL    NOT NULL DEFAULT 0,
                has_return_position  {flag}  NOT NULL DEFAULT FALSE,
                last_online_ms       {large} NOT NULL DEFAULT 0, -- ADR-066
                pets                 {bytes},                          -- ADR-104 D8: saved with the bag a treat came from
                quests_done          INTEGER NOT NULL DEFAULT 0, -- ADR-107 D8: in this row, so a reward commits with it
                quest_accepted       {flag}  NOT NULL DEFAULT FALSE,
                quest_progress       {large} NOT NULL DEFAULT 0,
                quest_hidden         {flag}  NOT NULL DEFAULT FALSE,
                quest_id             TEXT    NOT NULL DEFAULT '',
                shrine_day           INTEGER NOT NULL DEFAULT 0, -- ADR-126 D12: the UTC day of the tiles
                shrine_tiles         TEXT,
                home_world           TEXT    NOT NULL DEFAULT '', -- ADR-139: the bed slept in last, empty for none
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
                revision          {large} NOT NULL,
                generator_version INTEGER NOT NULL,
                payload           {bytes} NOT NULL,
                updated_at_ms     {large} NOT NULL,
                PRIMARY KEY (world_id, chunk_x, chunk_y)
            );

            -- ADR-025: trader sales per restock epoch.
            CREATE TABLE trader_stock (
                trader_key    {large} NOT NULL PRIMARY KEY,
                epoch         {large} NOT NULL,
                sold          {bytes} NOT NULL,
                updated_at_ms {large} NOT NULL
            );

            -- ADR-026: the world's gameplay secret, one row. Server-only: never logged, never sent to clients.
            CREATE TABLE gameplay_secret (
                id            INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
                secret        {bytes} NOT NULL,
                created_at_ms {large} NOT NULL
            );

            -- ADR-128: what the terrain of this world grows from, one row written on the first boot.
            CREATE TABLE world_settings (
                id            INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
                seed          {large} NOT NULL,
                frequency     REAL    NOT NULL,
                tile_size     REAL    NOT NULL,
                created_at_ms {large} NOT NULL
            );

            -- ADR-037: only the SHA-256 of a token is stored; deleting the row revokes it.
            CREATE TABLE remember_tokens (
                token_hash    {bytes} NOT NULL PRIMARY KEY,
                account_id    {id}    NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
                created_at_ms {large} NOT NULL,
                expires_at_ms {large} NOT NULL
            );
            CREATE INDEX ix_remember_tokens_account_id ON remember_tokens(account_id);

            -- ADR-046: shared build and door permissions.
            CREATE TABLE build_permissions (
                owner_id      {large} NOT NULL,
                guest_id      {large} NOT NULL,
                updated_at_ms {large} NOT NULL,
                PRIMARY KEY (owner_id, guest_id)
            );

            -- ADR-058: block list and mute; chat lines are never stored.
            CREATE TABLE chat_moderation (
                character_id   {id}    NOT NULL PRIMARY KEY,
                blocked_names  TEXT    NOT NULL,
                muted_until_ms {large} NOT NULL,
                mute_level     INTEGER NOT NULL,
                updated_at_ms  {large} NOT NULL
            );

            -- ADR-060: one row per side; a character is in at most one guild.
            CREATE TABLE friends (
                character_id  {id}    NOT NULL,
                friend_id     {id}    NOT NULL,
                friend_name   TEXT    NOT NULL,
                created_at_ms {large} NOT NULL,
                PRIMARY KEY (character_id, friend_id)
            );
            CREATE TABLE guilds (
                guild_id      {id}    NOT NULL PRIMARY KEY,
                name          TEXT    NOT NULL,
                name_key      TEXT    NOT NULL UNIQUE,
                tag           TEXT    NOT NULL UNIQUE,
                created_at_ms {large} NOT NULL,
                notice        TEXT    NOT NULL DEFAULT '',
                vault_level   INTEGER NOT NULL DEFAULT 1,
                donated_gold  {large} NOT NULL DEFAULT 0,
                renown        INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE guild_members (
                character_id   {id}    NOT NULL PRIMARY KEY,
                guild_id       {id}    NOT NULL,
                character_name TEXT    NOT NULL,
                rank           INTEGER NOT NULL,
                joined_at_ms   {large} NOT NULL DEFAULT 0
            );
            CREATE INDEX ix_guild_members_guild ON guild_members (guild_id);

            -- ADR-066
            CREATE TABLE guild_applications (
                guild_id       {id}    NOT NULL,
                character_id   {id}    NOT NULL,
                character_name TEXT    NOT NULL,
                created_at_ms  {large} NOT NULL,
                PRIMARY KEY (guild_id, character_id)
            );
            CREATE INDEX ix_guild_applications_character ON guild_applications (character_id);

            -- ADR-077
            CREATE TABLE character_bounties (
                character_id  {id}    NOT NULL,
                day_number    INTEGER NOT NULL,
                slot_index    INTEGER NOT NULL,
                state         INTEGER NOT NULL,
                progress      INTEGER NOT NULL,
                updated_at_ms {large} NOT NULL,
                PRIMARY KEY (character_id, day_number, slot_index)
            );
            CREATE INDEX ix_character_bounties_char_day ON character_bounties (character_id, day_number);

            -- ADR-079
            CREATE TABLE character_codex (
                character_id          {id}    NOT NULL PRIMARY KEY,
                kills_blob            {bytes} NOT NULL,
                discovered_biome_mask {large} NOT NULL DEFAULT 0,
                discovered_items_blob {bytes} NOT NULL,
                updated_at_ms         {large} NOT NULL
            );

            -- ADR-085, and ADR-099 D3 for the sockets.
            CREATE TABLE guild_vault_slots (
                guild_id          {id}    NOT NULL,
                slot              INTEGER NOT NULL,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       {large} NOT NULL,
                durability        REAL    NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL    NOT NULL,
                enchant_lines     {large} NOT NULL,
                enchant_count     INTEGER NOT NULL,
                sockets           INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (guild_id, slot)
            );
            CREATE TABLE guild_vault_log (
                op_id          {id}    NOT NULL PRIMARY KEY,
                guild_id       {id}    NOT NULL,
                seq            {large} NOT NULL,
                character_id   {id}    NOT NULL,
                character_name TEXT    NOT NULL,
                kind           INTEGER NOT NULL,
                item_id        INTEGER NOT NULL,
                amount         {large} NOT NULL,
                at_ms          {large} NOT NULL
            );
            CREATE INDEX ix_guild_vault_log_guild ON guild_vault_log (guild_id, seq);

            -- ADR-086
            CREATE TABLE auction_listings (
                listing_id        {large} NOT NULL PRIMARY KEY,
                created_op        {id}    NOT NULL,
                closed_op         {id},
                state             INTEGER NOT NULL,
                seller_id         {id}    NOT NULL,
                seller_account    {id}    NOT NULL,
                seller_name       TEXT    NOT NULL,
                category          INTEGER NOT NULL,
                tier              INTEGER NOT NULL,
                price             {large} NOT NULL,
                expires_at_ms     {large} NOT NULL,
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       {large} NOT NULL,
                durability        REAL    NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL    NOT NULL,
                enchant_lines     {large} NOT NULL,
                enchant_count     INTEGER NOT NULL,
                sockets           INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX ix_auction_listings_expiry ON auction_listings (state, expires_at_ms, listing_id);
            CREATE INDEX ix_auction_listings_price ON auction_listings (state, price, listing_id);
            CREATE INDEX ix_auction_listings_seller ON auction_listings (seller_id, state);
            CREATE INDEX ix_auction_listings_created ON auction_listings (created_op);
            CREATE INDEX ix_auction_listings_closed ON auction_listings (closed_op);
            CREATE TABLE auction_claims (
                listing_id        {large} NOT NULL PRIMARY KEY,
                character_id      {id}    NOT NULL,
                gold              {large} NOT NULL,
                created_at_ms     {large} NOT NULL,
                claimed_op        {id},
                item_id           INTEGER NOT NULL,
                quantity          INTEGER NOT NULL,
                instance_id       {large} NOT NULL,
                durability        REAL    NOT NULL,
                upgrade_level     INTEGER NOT NULL,
                freshness_seconds REAL    NOT NULL,
                enchant_lines     {large} NOT NULL,
                enchant_count     INTEGER NOT NULL,
                sockets           INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX ix_auction_claims_owner ON auction_claims (character_id, claimed_op, created_at_ms);
            CREATE INDEX ix_auction_claims_op ON auction_claims (claimed_op);

            -- ADR-088: one running hunt per character.
            CREATE TABLE treasure_hunts (
                character_id {id}    NOT NULL PRIMARY KEY,
                tier         INTEGER NOT NULL,
                world_id     TEXT    NOT NULL,
                tile_x       INTEGER NOT NULL,
                tile_y       INTEGER NOT NULL,
                centre_x     INTEGER NOT NULL,
                centre_y     INTEGER NOT NULL
            );

            -- ADR-095
            CREATE TABLE tower_progress (
                character_id  {id}    NOT NULL PRIMARY KEY,
                highest_floor INTEGER NOT NULL,
                week          INTEGER NOT NULL,
                claimed_mask  INTEGER NOT NULL
            );

            -- ADR-097
            CREATE TABLE guild_war_results (
                war_id          {id}    NOT NULL PRIMARY KEY,
                first_guild_id  {id}    NOT NULL,
                second_guild_id {id}    NOT NULL,
                ended_at_ms     {large} NOT NULL,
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
                owner_id      {large} NOT NULL,
                crop          INTEGER NOT NULL,
                planted_at    {large} NOT NULL,
                grown_seconds {large} NOT NULL,
                settled_at    {large} NOT NULL,
                watered_until {large} NOT NULL,
                PRIMARY KEY (world_id, tile_x, tile_y)
            );

            -- ADR-108 D7
            CREATE TABLE character_achievements (
                character_id {id} NOT NULL PRIMARY KEY,
                counters     TEXT NOT NULL,
                earned       TEXT NOT NULL,
                title_id     TEXT NOT NULL
            );

            -- ADR-110 D8: letters, the counters that serialize concurrent sends, and the operation ids.
            CREATE TABLE mails (
                mail_id        {large} NOT NULL PRIMARY KEY,
                sender_id      {id}    NOT NULL,
                sender_name    TEXT    NOT NULL,
                recipient_id   {id}    NOT NULL,
                recipient_name TEXT    NOT NULL,
                body           TEXT    NOT NULL,
                gold           {large} NOT NULL,
                items          {bytes} NOT NULL,
                has_contents   {flag}  NOT NULL,
                sent_at_ms     {large} NOT NULL,
                expires_at_ms  {large} NOT NULL,
                is_read        {flag}  NOT NULL,
                returned       {flag}  NOT NULL
            );
            CREATE INDEX ix_mails_inbox ON mails (recipient_id, sent_at_ms, mail_id);
            CREATE INDEX ix_mails_expiry ON mails (expires_at_ms);
            CREATE TABLE mail_boxes (
                owner_id {id}    NOT NULL PRIMARY KEY,
                received {large} NOT NULL
            );
            CREATE TABLE mail_send_days (
                sender_id {id}    NOT NULL,
                day       INTEGER NOT NULL,
                sent      INTEGER NOT NULL,
                PRIMARY KEY (sender_id, day)
            );
            CREATE TABLE mail_operations (
                operation_id {id}    NOT NULL PRIMARY KEY,
                at_ms        {large} NOT NULL
            );

            -- ADR-106 D9
            CREATE TABLE rift_progress (
                character_id {id}    NOT NULL PRIMARY KEY,
                best_tier    INTEGER NOT NULL,
                day          INTEGER NOT NULL,
                taken        INTEGER NOT NULL
            );
            """;
    }
}
