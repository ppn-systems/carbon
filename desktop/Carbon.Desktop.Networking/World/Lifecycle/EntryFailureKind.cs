// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.World.Lifecycle;

/// <summary>Why an entry failed.</summary>
internal enum EntryFailureKind
{
    /// <summary>No hero was chosen.</summary>
    NoCharacter,

    /// <summary>The server's config did not arrive in time.</summary>
    ConfigTimeout,

    /// <summary>The server's config cannot be used.</summary>
    ConfigUnusable,

    /// <summary>Another hero of the account is still in the world, or a save is on its way (ADR-124 D6).</summary>
    Busy,

    /// <summary>The server's answer said no.</summary>
    Refused,

    /// <summary>The server rejected the question.</summary>
    Rejected,

    /// <summary>No answer came in time.</summary>
    NoAnswer,
}
