// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>What a menu button is for, which decides its colours (docs/art/menu-ui.md rule 1).</summary>
internal enum MenuButtonStyle
{
    /// <summary>The action of the screen: ember.</summary>
    Primary,

    /// <summary>Everything else: glass.</summary>
    Secondary,

    /// <summary>Leaves the game: glass with red text, red only under the pointer or focus.</summary>
    Quit,

    /// <summary>Destroys something: red.</summary>
    Danger,
}
