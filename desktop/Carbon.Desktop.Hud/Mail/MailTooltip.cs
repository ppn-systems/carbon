// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>The item card of a letter's stack under the cursor, so the recipient sees its enchantments and gems.</summary>
internal sealed class MailTooltip
{
    private readonly ItemCard _card = new();

    /// <summary>Draws the card of the hovered stack.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        GameFontSet fonts,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        MailContents contents,
        MailViewState view,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse)
    {
        if (mouse is not Vector2 at || !TryGetHovered(contents, view, viewportWidth, viewportHeight, at, out ItemSlot item, out RectangleF rect))
        {
            return;
        }

        (float ox, float oy) = MailLayout.Origin(viewportWidth, viewportHeight);
        _card.Render(
            spriteBatch, geometryBatch, fonts, screenProj, world, in item, in rect, MailLayout.Window(ox, oy), viewportWidth, viewportHeight);
    }

    /// <summary>Finds the stack of the opened letter under <paramref name="mouse"/>.</summary>
    internal static bool TryGetHovered(
        MailContents contents, MailViewState view, int viewportWidth, int viewportHeight, Vector2 mouse,
        out ItemSlot item, out RectangleF rect)
    {
        if (view.Tab == MailTab.Inbox && MailLabels.Opened(contents, view) is { } opened)
        {
            (float ox, float oy) = MailLayout.Origin(viewportWidth, viewportHeight);
            for (int i = 0; i < opened.Items.Count; i++)
            {
                rect = MailLayout.DetailSlot(ox, oy, i);
                if (rect.Contains(mouse))
                {
                    item = opened.Items[i];
                    return !item.IsEmpty;
                }
            }
        }

        item = ItemSlot.Empty;
        rect = default;
        return false;
    }
}
