// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Vault;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>Which chest opens the guild vault (ADR-085 D4), read from the same embedded map the server reads.</summary>
internal static class GuildVaultChest
{
    /// <summary>Gets the guild chest's tile when <paramref name="worldId"/> has one.</summary>
    public static bool TryGet(string worldId, out int tileX, out int tileY)
    {
        bool has = GuildVaultSite.HasChest(worldId);
        (tileX, tileY) = has ? GuildVaultSite.Tile : default;
        return has;
    }
}
