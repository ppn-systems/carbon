// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>What happened to the choice of a character name.</summary>
public enum CharacterCreationStatus
{
    /// <summary>The server refused for a reason with no value of its own; see <see cref="CharacterCreationOutcome.Reason"/>.</summary>
    Refused = 0,

    /// <summary>The character was made.</summary>
    Created,

    /// <summary>The name has a length no character can have.</summary>
    NameLength,

    /// <summary>The name holds characters that are not allowed.</summary>
    InvalidName,

    /// <summary>The name is taken, or the account has no slot left.</summary>
    NameTaken,

    /// <summary>Too many requests; try again later.</summary>
    TooFast,

    /// <summary>The server did not answer; try again.</summary>
    NoAnswer,
}
