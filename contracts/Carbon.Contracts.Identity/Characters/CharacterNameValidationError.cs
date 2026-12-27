// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Identity.Characters;

/// <summary>Validation failure reason returned by <see cref="CharacterNameRules.Validate"/>.</summary>
public enum CharacterNameValidationError : byte
{
    /// <summary>The character name satisfies all length and character constraints.</summary>
    None = 0,

    /// <summary>The character name is shorter than <see cref="CharacterNameRules.MinLength"/> or longer than <see cref="CharacterNameRules.MaxLength"/>.</summary>
    Length = 1,

    /// <summary>The character name contains characters outside lowercase ASCII <c>a-z</c> and digits <c>0-9</c>.</summary>
    InvalidCharacters = 2,
}
