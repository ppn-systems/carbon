// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>Where founding a guild stands: the form on the left, the preview, the fee and the button on the right.</summary>
internal readonly record struct GuildCreateLayout(
    RectangleF FormCard,
    RectangleF NameInput,
    RectangleF TagInput,
    RectangleF PreviewCard,
    RectangleF Fee,
    RectangleF Submit)
{
    private const float NameTop = 46f;
    private const float FieldGap = 30f;
    private const float FeeTop = 128f;
    private const float SubmitHeight = 34f;

    public static GuildCreateLayout For(in RectangleF body)
    {
        SocialModalLayout.SplitColumns(in body, out RectangleF left, out RectangleF right);
        RectangleF form = SocialModalLayout.Inner(in left);
        RectangleF name = new(form.X, form.Y + NameTop, form.Width, UiTextField.Height);
        RectangleF tag = new(form.X, name.Bottom + FieldGap, form.Width, UiTextField.Height);
        RectangleF preview = SocialModalLayout.Inner(in right);
        RectangleF fee = new(preview.X, preview.Y + FeeTop, preview.Width, 40f);
        RectangleF submit = new(preview.X, preview.Bottom - SubmitHeight, preview.Width, SubmitHeight);
        return new GuildCreateLayout(left, name, tag, right, fee, submit);
    }
}
