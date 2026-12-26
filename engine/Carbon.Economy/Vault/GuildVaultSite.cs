// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;
using Carbon.Maps.Worlds;

namespace Carbon.Economy.Vault;

/// <summary>
/// Where the guild chest stands (ADR-085 D4): the <c>guildVaultTile</c> property of the hand-crafted Skyhaven map, read
/// by the server (reach) and the client (which chest opens the vault).
/// </summary>
public static class GuildVaultSite
{
    /// <summary>World id of the map that holds the guild chest.</summary>
    public const string WorldId = "skyhaven";

    private const string MapResource = "Carbon.Maps.Worlds.skyhaven.json";

    private static readonly Lazy<(int X, int Y)> s_tile = new(ReadTile);

    /// <summary>Gets the tile of the guild chest in <see cref="WorldId"/>.</summary>
    /// <exception cref="InvalidDataException">The map names no guild chest.</exception>
    public static (int X, int Y) Tile => s_tile.Value;

    /// <summary>Gets whether the world <paramref name="worldId"/> has a guild chest.</summary>
    public static bool HasChest(string worldId) => string.Equals(worldId, WorldId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets whether the tile holds the guild chest in the world <paramref name="worldId"/>.</summary>
    public static bool IsChest(string worldId, int tileX, int tileY) => HasChest(worldId) && (tileX, tileY) == Tile;

    private static (int X, int Y) ReadTile()
    {
        using Stream map = typeof(HandCraftedMapCatalog).Assembly.GetManifestResourceStream(MapResource)
            ?? throw new InvalidDataException("The embedded Skyhaven map is missing.");
        using JsonDocument document = JsonDocument.Parse(map);
        return document.RootElement.TryGetProperty("guildVaultTile", out JsonElement tile) && tile.GetArrayLength() == 2
            ? (tile[0].GetInt32(), tile[1].GetInt32())
            : throw new InvalidDataException("The map has no guildVaultTile.");
    }
}
