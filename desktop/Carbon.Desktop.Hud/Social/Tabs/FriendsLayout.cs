// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>Where the friends page stands: the list on the left, adding and the chosen friend on the right.</summary>
internal readonly record struct FriendsLayout(
    RectangleF ListCard,
    SocialFilterBar Filter,
    RectangleF Summary,
    RectangleF List,
    RectangleF AddCard,
    RectangleF AddInput,
    RectangleF AddButton,
    RectangleF DetailCard)
{
    private const float SummaryHeight = 20f;
    private const float AddHeight = 100f;
    private const float AddButtonWidth = 68f;
    private const float ActionHeight = 30f;

    public static FriendsLayout For(in RectangleF content)
    {
        SocialModalLayout.SplitColumns(in content, out RectangleF left, out RectangleF right);
        RectangleF inner = SocialModalLayout.Inner(in left);
        SocialFilterBar filter = SocialFilterBar.For(in inner);
        RectangleF summary = new(inner.X, filter.Search.Bottom + UiMetrics.Space2, inner.Width, SummaryHeight);
        RectangleF list = new(inner.X, summary.Bottom, inner.Width, inner.Bottom - summary.Bottom);

        RectangleF add = new(right.X, right.Y, right.Width, AddHeight);
        RectangleF addInner = SocialModalLayout.Inner(in add);
        RectangleF button = new(addInner.Right - AddButtonWidth, addInner.Bottom - UiTextField.Height, AddButtonWidth, UiTextField.Height);
        RectangleF input = new(addInner.X, button.Y, button.X - UiMetrics.Space2 - addInner.X, UiTextField.Height);
        float detailTop = add.Bottom + UiMetrics.WindowCardGap;
        return new FriendsLayout(left, filter, summary, list, add, input, button, new RectangleF(right.X, detailTop, right.Width, right.Bottom - detailTop));
    }

    /// <summary>Removing stands at the card's end, whisper and the guild invite above it and the party invite above those.</summary>
    public (RectangleF Party, RectangleF Whisper, RectangleF Guild, RectangleF Remove) Actions(bool canInviteToGuild)
    {
        RectangleF inner = SocialModalLayout.Inner(this.DetailCard);
        RectangleF remove = new(inner.X, inner.Bottom - ActionHeight, inner.Width, ActionHeight);
        float rowTop = remove.Y - UiMetrics.Space2 - ActionHeight;
        float half = MathF.Floor((inner.Width - UiMetrics.Space2) * 0.5f);
        RectangleF whisper = new(inner.X, rowTop, canInviteToGuild ? half : inner.Width, ActionHeight);
        RectangleF guild = canInviteToGuild ? new RectangleF(whisper.Right + UiMetrics.Space2, rowTop, inner.Right - whisper.Right - UiMetrics.Space2, ActionHeight) : default;
        RectangleF party = new(inner.X, rowTop - UiMetrics.Space2 - ActionHeight, inner.Width, ActionHeight);
        return (party, whisper, guild, remove);
    }
}
