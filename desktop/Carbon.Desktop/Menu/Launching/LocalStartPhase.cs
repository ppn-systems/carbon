// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Launching;

/// <summary>Where the start of a local world stands.</summary>
internal enum LocalStartPhase
{
    StartingHost,
    SigningIn,
    EnteringWorld,

    /// <summary>The hero is in the world.</summary>
    Entered,

    /// <summary>The start ended without a world.</summary>
    Failed,
}
