// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Singleplayer.Storage;

/// <summary>Whether the local world was saved when its host stopped.</summary>
public enum LocalWorldSave : byte
{
    /// <summary>The host saved the world and ended by itself, or none was running.</summary>
    Saved,

    /// <summary>The host ended by itself with a failed save or a fault.</summary>
    NotSaved,

    /// <summary>The host did not end in time and was killed.</summary>
    Killed,
}
