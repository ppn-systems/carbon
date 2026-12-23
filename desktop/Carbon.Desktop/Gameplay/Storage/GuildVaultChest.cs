// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Economy.Vault;
using Carbon.Maps.Worlds;

namespace Carbon.Desktop.Gameplay.Storage;

/// <summary>Which chest opens the guild vault (ADR-085 D4), read from the same embedded map the server reads.</summary>
internal static class GuildVaultChest
{
    private static readonly (int X, int Y)? s_tile = Read();

    /// <summary>Gets the guild chest's tile when <paramref name="worldId"/> has one.</summary>
    public static bool TryGet(string worldId, out int tileX, out int tileY)
    {
        (tileX, tileY) = s_tile ?? default;
        return s_tile is not null && string.Equals(worldId, GuildVaultSite.WorldId, StringComparison.OrdinalIgnoreCase);
    }

    private static (int X, int Y)? Read()
    {
        using Stream? map = typeof(HandCraftedMapCatalog).Assembly.GetManifestResourceStream("Carbon.Maps.Worlds.skyhaven.json");
        return map is null ? null : GuildVaultSite.ReadTile(map);
    }
}
