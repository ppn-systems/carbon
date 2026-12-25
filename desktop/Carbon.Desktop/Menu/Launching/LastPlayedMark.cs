// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu.Launching;

/// <summary>Marks the world that is being opened as the last one played.</summary>
internal sealed class LastPlayedMark(ILocalWorldStore worlds, MenuNotice notice)
{
    /// <summary>
    /// Returns <paramref name="world"/> as it is stored after the mark. Only the order of the list depends on it: a world
    /// that cannot be written still opens, and the player is told.
    /// </summary>
    public LocalWorldEntry Put(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        try
        {
            return worlds.TouchLastPlayed(world.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Singleplayer] Could not write the world: {ex.Message}");
            notice.Tell(GameText.Get("singleplayer.status.save_failed"));
            return world;
        }
    }
}
