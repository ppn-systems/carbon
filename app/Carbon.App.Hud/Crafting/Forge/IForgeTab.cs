// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Hud.Common;
using Carbon.App.Ui.Controls.Layout;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Forge;

/// <summary>
/// One tab of the forge window: what it offers for the chosen piece, how it takes a press and how it is drawn under the
/// window's frame and grid.
/// </summary>
internal interface IForgeTab
{
    /// <summary>Gets whether the tab takes the whole window under the tabs, so that no piece is listed or shown.</summary>
    bool WholeWidth => false;

    /// <summary>Takes a change of the piece, the tab or the window: what was picked or playing belongs to before.</summary>
    void Forget();

    /// <summary>Advances what moves on the tab.</summary>
    void Step(float dt, in ForgeContext context, bool reduceMotion);

    /// <summary>Takes a press on the work card, and gives what it asks the server for, if anything.</summary>
    IForgeRequest? Click(Vector2 mouse, in ForgeContext context);

    /// <summary>Takes that the request <see cref="Click"/> gave went out.</summary>
    void Sent();

    /// <summary>Adds the controls that are drawn and can be pressed, in reading order.</summary>
    void CollectFocus(FocusTargets targets, in ForgeContext context);

    void DrawSkin(in ForgeFrame frame);

    void DrawGeometry(in ForgeFrame frame);

    /// <summary>Writes cells' numbers, which have a font of their own: the window writes them before its words.</summary>
    void DrawCellText(in ForgeFrame frame);

    void DrawText(in ForgeFrame frame, UiGlyphQueue signs);

    /// <summary>Gets the item whose card shows under <paramref name="mouse"/>.</summary>
    bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor);
}
