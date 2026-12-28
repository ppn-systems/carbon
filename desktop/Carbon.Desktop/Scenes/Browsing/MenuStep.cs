// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// What comes after a frame of a page: the other page of the screen, another scene, both or, by default, nothing.
/// </summary>
internal readonly record struct MenuStep(MenuPageChange Page, Func<GameScene>? Scene)
{
    /// <summary>Gets the step that shows the form.</summary>
    public static MenuStep Form => new(MenuPageChange.Form, null);

    /// <summary>Gets the step that shows the page reached from the form.</summary>
    public static MenuStep Detail => new(MenuPageChange.Detail, null);

    /// <summary>Gets the step that goes back to the form without filling it anew.</summary>
    public static MenuStep FormAgain => new(MenuPageChange.FormAgain, null);

    /// <summary>Gets the step that shows the list.</summary>
    public static MenuStep List => new(MenuPageChange.List, null);

    /// <summary>Leaves for the scene <paramref name="create"/> builds.</summary>
    public static MenuStep To(Func<GameScene> create) => new(MenuPageChange.None, create);
}
