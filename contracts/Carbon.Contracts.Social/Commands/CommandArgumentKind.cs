// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social.Commands;

/// <summary>The kinds of value an argument of a slash command takes (ADR-132).</summary>
public enum CommandArgumentKind : byte
{
    /// <summary>No value of a kind: the argument takes only its words.</summary>
    None = 0,

    /// <summary>One player, by name or a selector that picks one.</summary>
    Player,

    /// <summary>Several players: a name or any player selector.</summary>
    Players,

    /// <summary>The name of a character, without selectors.</summary>
    Name,

    /// <summary>The name of an account.</summary>
    Account,

    /// <summary>An item code.</summary>
    Item,

    /// <summary>A monster id.</summary>
    Monster,

    /// <summary>A status effect key.</summary>
    Effect,

    /// <summary>An enchantment code.</summary>
    Enchantment,

    /// <summary>A world id.</summary>
    World,

    /// <summary>Where somebody is moved to: a player or a world.</summary>
    Destination,

    /// <summary>Players or creatures, including the entity selector.</summary>
    Targets,

    /// <summary>The name of a place that can be located.</summary>
    Place,

    /// <summary>One coordinate, absolute or relative (<c>~</c>).</summary>
    Coordinate,

    /// <summary>A number.</summary>
    Number,

    /// <summary>Text to the end of the line.</summary>
    Text,
}
