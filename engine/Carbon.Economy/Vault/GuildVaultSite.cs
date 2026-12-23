// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;

namespace Carbon.Economy.Vault;

/// <summary>
/// Where the guild chest stands (ADR-085 D4): the <c>guildVaultTile</c> property of the hand-crafted Skyhaven map, read
/// by the server (reach) and the client (which chest opens the vault).
/// </summary>
public static class GuildVaultSite
{
    /// <summary>World id of the map that holds the guild chest.</summary>
    public const string WorldId = "skyhaven";

    /// <summary>Reads the guild chest tile from a map document.</summary>
    /// <param name="map">The map JSON.</param>
    /// <returns>The tile.</returns>
    /// <exception cref="InvalidDataException">The map names no guild chest.</exception>
    public static (int X, int Y) ReadTile(Stream map)
    {
        ArgumentNullException.ThrowIfNull(map);
        using JsonDocument document = JsonDocument.Parse(map);
        return document.RootElement.TryGetProperty("guildVaultTile", out JsonElement tile) && tile.GetArrayLength() == 2
            ? (tile[0].GetInt32(), tile[1].GetInt32())
            : throw new InvalidDataException("The map has no guildVaultTile.");
    }
}
