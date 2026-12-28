// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>Which page of a list screen comes next.</summary>
internal enum MenuPageChange : byte
{
    None = 0,
    List = 1,
    Form = 2,

    /// <summary>The page reached from the form.</summary>
    Detail = 3,

    /// <summary>Back to the form, as it was left.</summary>
    FormAgain = 4,
}
