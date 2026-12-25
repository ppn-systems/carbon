// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>Result of creating a character.</summary>
/// <param name="Status">What happened; the screen that shows it makes the words.</param>
/// <param name="Reason">The server's own code for <see cref="CharacterCreationStatus.Refused"/>.</param>
public readonly record struct CharacterCreationOutcome(CharacterCreationStatus Status, string Reason = "")
{
    /// <summary>Gets a value indicating whether the character was made.</summary>
    public bool Succeeded => this.Status == CharacterCreationStatus.Created;
}
