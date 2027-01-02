// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Hud.Common;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Codex;

/// <summary>
/// One tab of the codex: what it shows, where it is hit and which rows its wheel moves. The window draws the passes in the
/// order skin, shapes, text, overlay.
/// </summary>
internal interface ICodexPage
{
    void Prepare(in CodexFrame frame);

    void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame);

    void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
    }

    void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame);

    /// <summary>Draws what lies over the whole page, such as an item card; runs outside any batch.</summary>
    void DrawOverlay(SpriteBatch spriteBatch, GeometryBatch geometryBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
    }

    void HandleClick(Vector2 point, in CodexModalLayout layout, CodexModalState state);

    /// <summary>Moves what the wheel is over at <paramref name="point"/>; a positive count shows later rows.</summary>
    void Scroll(int rows, Vector2 point, in CodexModalLayout layout, CodexModalState state);

    /// <summary>Follows a held scroll bar.</summary>
    void Drag(Vector2 point, bool down, in CodexModalLayout layout, CodexModalState state)
    {
    }

    /// <summary>Scrolls the page's wall when the keyboard steps past the rows shown; see <c>CodexCellGrid.TryFollow</c>.</summary>
    bool TryFollowFocus(in RectangleF focused, bool backwards, in CodexModalLayout modal, CodexModalState state, out RectangleF next)
    {
        next = default;
        return false;
    }

    void CollectFocus(FocusTargets targets, in CodexModalLayout layout, CodexModalState state);
}
