// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The characters the store still waits for, as a departure hands them over.</summary>
internal interface ICharacterDebts
{
    /// <summary>Owes the store a character that is not saved yet.</summary>
    void OweUnsaved(CharacterRecord character, bool exchanged = false);

    /// <summary>Replaces what is owed with a newer record.</summary>
    void Replace(CharacterRecord character);
}
