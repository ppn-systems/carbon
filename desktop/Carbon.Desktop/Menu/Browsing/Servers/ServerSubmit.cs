// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Browsing.Servers;

/// <summary>Where submitting the server form leads.</summary>
internal enum ServerSubmit : byte
{
    /// <summary>The form stays.</summary>
    Refused = 0,

    /// <summary>To the chosen server.</summary>
    Join = 1,

    /// <summary>Back to the list, with the server saved.</summary>
    Saved = 2,
}
