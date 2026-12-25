// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>Where the invitations page stands: the offers to the player on the left, applications to the guild on the right.</summary>
internal readonly record struct InvitesLayout(RectangleF OffersCard, RectangleF Offers, RectangleF ApplicationsCard, RectangleF Applications)
{
    private const float HeaderHeight = 24f;
    private const float ButtonWidth = 66f;
    private const float ButtonHeight = 26f;

    public static InvitesLayout For(in RectangleF content)
    {
        SocialModalLayout.SplitColumns(in content, out RectangleF left, out RectangleF right);
        return new InvitesLayout(left, ListIn(in left), right, ListIn(in right));
    }

    /// <summary>Accept and decline at the right end of an offer's row.</summary>
    public static (RectangleF Accept, RectangleF Decline) Answers(in RectangleF row)
    {
        float top = row.Y + ((row.Height - ButtonHeight) * 0.5f);
        RectangleF decline = new(row.Right - UiMetrics.Space2 - ButtonWidth, top, ButtonWidth, ButtonHeight);
        return (new RectangleF(decline.X - UiMetrics.Space1 - ButtonWidth, top, ButtonWidth, ButtonHeight), decline);
    }

    private static RectangleF ListIn(in RectangleF card)
    {
        RectangleF inner = SocialModalLayout.Inner(in card);
        return new RectangleF(inner.X, inner.Y + HeaderHeight, inner.Width, inner.Height - HeaderHeight);
    }
}
