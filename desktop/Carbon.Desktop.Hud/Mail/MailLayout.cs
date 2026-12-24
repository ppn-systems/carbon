// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>Layout of the mail window (ADR-110), shared by drawing, hit testing and keyboard focus.</summary>
public static class MailLayout
{
    /// <summary>Window width.</summary>
    public const float PanelW = 660f;

    /// <summary>Window height.</summary>
    public const float PanelH = 600f;

    private const int Columns = PlayerInventoryLayout.HotbarCount;
    private const float Slot = 34f;
    private const float Gap = 4f;
    private const float ListTop = 80f;
    private const float Row = 56f;
    private const float BagTop = 318f;

    /// <summary>Gets the window's top-left corner, centred.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Gets the window itself.</summary>
    public static RectangleF Window(float ox, float oy) => new(ox, oy, PanelW, PanelH);

    /// <summary>Gets the close button.</summary>
    public static RectangleF CloseRect(float ox, float oy) => UiWindowFrame.CloseRect(Window(ox, oy));

    /// <summary>Gets tab <paramref name="index"/>.</summary>
    public static RectangleF TabRect(float ox, float oy, int index) => new(ox + 16f + (index * 160f), oy + 40f, 154f, 26f);

    /// <summary>Gets letter <paramref name="row"/> of the list.</summary>
    public static RectangleF LetterRect(float ox, float oy, int row) => new(ox + 16f, oy + ListTop + (row * Row), 250f, Row - 4f);

    /// <summary>Gets the card of the opened letter.</summary>
    public static RectangleF DetailRect(float ox, float oy) => new(ox + 278f, oy + ListTop, PanelW - 294f, 444f);

    /// <summary>Gets attached stack <paramref name="index"/> of the opened letter.</summary>
    public static RectangleF DetailSlot(float ox, float oy, int index) => new(ox + 292f + (index * 42f), oy + 372f, 36f, 36f);

    /// <summary>Gets the reply button, at the top right of the opened letter.</summary>
    public static RectangleF ReplyRect(float ox, float oy)
    {
        RectangleF detail = DetailRect(ox, oy);
        return new RectangleF(detail.Right - 104f, detail.Y + 8f, 92f, 26f);
    }

    /// <summary>Gets the claim button.</summary>
    public static RectangleF ClaimRect(float ox, float oy) => new(ox + 292f, oy + 480f, 168f, 30f);

    /// <summary>Gets the delete button.</summary>
    public static RectangleF DeleteRect(float ox, float oy) => new(ox + 468f, oy + 480f, 162f, 30f);

    /// <summary>Gets the previous page button.</summary>
    public static RectangleF PreviousRect(float ox, float oy) => new(ox + 16f, oy + 552f, 90f, 28f);

    /// <summary>Gets the next page button.</summary>
    public static RectangleF NextRect(float ox, float oy) => new(ox + 176f, oy + 552f, 90f, 28f);

    /// <summary>Gets the recipient box.</summary>
    public static RectangleF RecipientRect(float ox, float oy) => new(ox + 16f, oy + 96f, 300f, 28f);

    /// <summary>Gets the message box.</summary>
    public static RectangleF MessageRect(float ox, float oy) => new(ox + 16f, oy + 152f, PanelW - 32f, 28f);

    /// <summary>Gets bag slot <paramref name="index"/> (hotbar row first).</summary>
    public static RectangleF BagRect(float ox, float oy, int index) =>
        new(ox + 16f + (index % Columns * (Slot + Gap)), oy + BagTop + (index / Columns * (Slot + Gap)), Slot, Slot);

    /// <summary>Gets attached place <paramref name="index"/> of the new letter.</summary>
    public static RectangleF AttachedRect(float ox, float oy, int index) => new(ox + 388f + (index * 42f), oy + BagTop, 36f, 36f);

    /// <summary>Gets the gold box.</summary>
    public static RectangleF GoldRect(float ox, float oy) => new(ox + 388f, oy + BagTop + 68f, 256f, 28f);

    /// <summary>Gets line <paramref name="line"/> under the gold box: postage, total.</summary>
    public static RectangleF CostLine(float ox, float oy, int line) => new(ox + 388f, oy + BagTop + 104f + (line * 22f), 256f, 20f);

    /// <summary>Gets the send button.</summary>
    public static RectangleF SendRect(float ox, float oy) => new(ox + 388f, oy + BagTop + 156f, 256f, 32f);

    /// <summary>Gets whether <paramref name="point"/> is inside the window.</summary>
    public static bool Contains(Vector2 point, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return Window(ox, oy).Contains(point);
    }

    /// <summary>Gets what is at <paramref name="point"/> on <paramref name="tab"/>.</summary>
    /// <param name="point">Screen point.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    /// <param name="viewportHeight">Viewport height.</param>
    /// <param name="tab">Tab shown.</param>
    /// <param name="index">Row, slot or tab index.</param>
    /// <returns>The target.</returns>
    public static MailTarget HitTest(Vector2 point, int viewportWidth, int viewportHeight, MailTab tab, out int index)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        index = 0;
        if (CloseRect(ox, oy).Contains(point))
        {
            return MailTarget.Close;
        }

        for (int i = 0; i <= (int)MailTab.Write; i++)
        {
            if (TabRect(ox, oy, i).Contains(point))
            {
                index = i;
                return MailTarget.Tab;
            }
        }

        if (tab == MailTab.Inbox)
        {
            for (int i = 0; i < MailLimits.PageSize; i++)
            {
                if (LetterRect(ox, oy, i).Contains(point))
                {
                    index = i;
                    return MailTarget.Letter;
                }
            }

            return ClaimRect(ox, oy).Contains(point) ? MailTarget.Claim
                : DeleteRect(ox, oy).Contains(point) ? MailTarget.Delete
                : ReplyRect(ox, oy).Contains(point) ? MailTarget.Reply
                : PreviousRect(ox, oy).Contains(point) ? MailTarget.Previous
                : NextRect(ox, oy).Contains(point) ? MailTarget.Next
                : MailTarget.None;
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (BagRect(ox, oy, i).Contains(point))
            {
                index = i;
                return MailTarget.BagSlot;
            }
        }

        for (int i = 0; i < MailLimits.MaxItems; i++)
        {
            if (AttachedRect(ox, oy, i).Contains(point))
            {
                index = i;
                return MailTarget.Attached;
            }
        }

        return RecipientRect(ox, oy).Contains(point) ? MailTarget.Recipient
            : MessageRect(ox, oy).Contains(point) ? MailTarget.Message
            : GoldRect(ox, oy).Contains(point) ? MailTarget.Gold
            : SendRect(ox, oy).Contains(point) ? MailTarget.Send
            : MailTarget.None;
    }
}
