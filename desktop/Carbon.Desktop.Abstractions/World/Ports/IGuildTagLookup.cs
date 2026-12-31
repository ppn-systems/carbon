// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>Says which guild a player belongs to, for what is written over them.</summary>
public interface IGuildTagLookup
{
    /// <summary>Gets the guild tag of a player, empty for none.</summary>
    /// <param name="playerName">The player's name.</param>
    string GetGuildTag(string playerName);
}
