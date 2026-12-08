// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Contracts.Identity;

namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>
/// Client-side copies of the server's account and hero naming rules (<c>AuthService</c>, <see cref="CharacterNameRules"/>),
/// so the player sees a mistake before sending. The server stays authoritative.
/// </summary>
internal static class AccountRules
{
    public const int MinUsername = 3;
    public const int MaxUsername = 24;
    public const int MinPassword = 6;
    public const int MaxPassword = 128;
    public const int MinCharacterName = CharacterNameRules.MinLength;
    public const int MaxCharacterName = CharacterNameRules.MaxLength;

    /// <summary>Returns whether <paramref name="ch"/> may appear in a username (ASCII letters, digits, underscore).</summary>
    public static bool IsUsernameChar(char ch) => char.IsAsciiLetterOrDigit(ch) || ch == '_';

    /// <summary>Normalizes typed character name input (ASCII <c>A-Z</c> -> <c>a-z</c>; other characters unchanged).</summary>
    public static char NormalizeCharacterNameChar(char ch) => CharacterNameRules.NormalizeInputChar(ch);

    /// <summary>
    /// Returns whether <paramref name="ch"/> may appear in a character name (<see cref="CharacterNameRules"/>):
    /// lowercase ASCII <c>a-z</c> and digits <c>0-9</c> only.
    /// </summary>
    public static bool IsCharacterNameChar(char ch) => CharacterNameRules.IsAllowedChar(ch);

    /// <summary>Returns the localization key of what is wrong with a character name, or <see langword="null"/> when the server will take it.</summary>
    public static string? CharacterNameError(string? name) => CharacterNameRules.Validate(name) switch
    {
        CharacterNameValidationError.None => null,
        CharacterNameValidationError.Length => "character.name.length",
        CharacterNameValidationError.InvalidCharacters => "character.name.chars",
        _ => null,
    };
}
