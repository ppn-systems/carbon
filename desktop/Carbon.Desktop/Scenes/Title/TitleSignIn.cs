// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Scenes.Title;

/// <summary>How the automatic sign-in of the title stands this frame.</summary>
internal enum TitleSignIn
{
    /// <summary>None is running, or it has not ended.</summary>
    None,

    /// <summary>It succeeded and the world was entered.</summary>
    Entered,

    /// <summary>It failed.</summary>
    Failed,
}
