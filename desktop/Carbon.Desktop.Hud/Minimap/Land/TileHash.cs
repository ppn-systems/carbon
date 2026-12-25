// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>Chance for a map picture: a number from a place alone, never from the world seed.</summary>
internal static class TileHash
{
    public static uint At(int x, int y, int salt)
    {
        uint h = unchecked(((uint)x * 0x8DA6B343u) ^ ((uint)y * 0xD8163841u) ^ ((uint)salt * 0xCB1AB31Fu));
        h = unchecked((h ^ (h >> 13)) * 0x5BD1E995u);
        h = unchecked((h ^ (h >> 16)) * 0x27D4EB2Du);
        return h ^ (h >> 15);
    }
}
