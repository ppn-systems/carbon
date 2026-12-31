// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Social.Guild;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>Founding a guild: name and tag, a preview of the banner, the fee and the button.</summary>
internal sealed class SocialGuildCreatePage : ISocialPage
{
    private const float CrestTop = 22f;
    private const float MarkSide = 12f;

    private readonly CachedLabel<(string Tag, string Name)> _preview = new();
    private readonly CachedLabel<(uint Fee, long Balance, int Version)> _fee = new();

    public void Reset()
    {
    }

    public static string CreateLabel(uint gold) => gold > 0U
        ? GameText.Format("social.guild.create_cost", new TextArg("gold", gold))
        : GameText.Get("social.guild.create");

    public static bool CanAffordFee(long balance, uint fee) => fee == 0U || balance >= fee;

    public static bool ValidateCreateForm(
        string rawName, string rawTag, long balance, uint fee, out string name, out string tag, out string errorKey)
    {
        name = (rawName ?? string.Empty).Trim();
        tag = (rawTag ?? string.Empty).Trim().ToUpperInvariant();
        errorKey = !GuildNaming.IsNameLength(name.Length) ? "social.create.name_hint"
            : !GuildNaming.IsTagLength(tag.Length) ? "social.create.tag_hint"
            : !CanAffordFee(balance, fee) ? "social.create.not_enough_gold"
            : string.Empty;
        return errorKey.Length == 0;
    }

    public void Submit(ISocialSession social, SocialModalState state, long balance)
    {
        if (ValidateCreateForm(
            state.CreateNameInput.Text, state.CreateTagInput.Text, balance, social.Snapshot.CreateCostGold, out string name, out string tag, out _))
        {
            _ = social.GuildRequests.TryFound(name, tag);
        }
    }

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        SocialModalState state = frame.State;
        GuildCreateLayout layout = GuildCreateLayout.For(in content);
        if (layout.NameInput.Contains(mouse))
        {
            state.FocusInput(state.CreateNameInput);
            return true;
        }

        if (layout.TagInput.Contains(mouse))
        {
            state.FocusInput(state.CreateTagInput);
            return true;
        }

        state.BlurAllInputs();
        if (!layout.Submit.Contains(mouse))
        {
            return false;
        }

        this.Submit(frame.Social, state, frame.Balance);
        return true;
    }

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
    }

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches) => false;

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content)
    {
        SocialModalState state = frame.State;
        SocialPointer pointer = frame.Pointer;
        GuildCreateLayout layout = GuildCreateLayout.For(in content);
        UiSurface.DrawCard(spriteBatch, skin, layout.FormCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.PreviewCard);
        RectangleF name = layout.NameInput;
        UiTextField.Draw(spriteBatch, skin, name, state.CreateNameInput, pointer.Over(in name));
        RectangleF tag = layout.TagInput;
        UiTextField.Draw(spriteBatch, skin, tag, state.CreateTagInput, pointer.Over(in tag));

        bool valid = ValidateCreateForm(
            state.CreateNameInput.Text, state.CreateTagInput.Text, frame.Balance, frame.Snapshot.CreateCostGold, out _, out _, out _);
        RectangleF submit = layout.Submit;
        SocialControls.Button(spriteBatch, skin, in submit, UiButtonKind.Primary, pointer.State(in submit, valid));

        // The crest the guild will have, from the tag typed so far.
        RectangleF card = layout.PreviewCard;
        Vector2 crest = new(card.X + ((card.Width - GuildCrestPainter.Width) * 0.5f), card.Y + CrestTop);
        GuildCrestPainter.Draw(spriteBatch, skin, GuildCrest.For(state.CreateTagInput.Text), crest);
    }

    public void DrawGeometry(GeometryBatch batch, in SocialFrame frame, in RectangleF content)
    {
        GuildCreateLayout layout = GuildCreateLayout.For(in content);
        if (!CanAffordFee(frame.Balance, frame.Snapshot.CreateCostGold))
        {
            // Shape and colour: a fee the player cannot pay carries the "lacking" mark.
            UiGlyphs.DrawLacking(batch, new RectangleF(layout.Fee.X, layout.Fee.Y, MarkSide, MarkSide));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        SocialModalState state = frame.State;
        GuildCreateLayout layout = GuildCreateLayout.For(in content);
        RectangleF form = SocialModalLayout.Inner(layout.FormCard);
        SocialControls.Line(spriteBatch, fonts.Ui, GameText.Get("social.create.title"), form.X, form.Y, form.Width, UiPalette.TextPrimary, UiMetrics.TitleScale);
        SocialControls.Line(
            spriteBatch, fonts.Ui, GameText.Get("social.create.name_label"), form.X, layout.NameInput.Y - 18f, form.Width, UiPalette.TextMuted,
            UiMetrics.CaptionScale);
        UiTextField.DrawText(spriteBatch, skin, fonts.Ui, layout.NameInput, state.CreateNameInput, GameText.Get("social.create.name_placeholder"));
        SocialControls.Line(
            spriteBatch, fonts.Ui, GameText.Get("social.create.tag_label"), form.X, layout.TagInput.Y - 18f, form.Width, UiPalette.TextMuted,
            UiMetrics.CaptionScale);
        UiTextField.DrawText(spriteBatch, skin, fonts.Ui, layout.TagInput, state.CreateTagInput, GameText.Get("social.create.tag_placeholder"));

        uint fee = frame.Snapshot.CreateCostGold;
        bool valid = ValidateCreateForm(
            state.CreateNameInput.Text, state.CreateTagInput.Text, frame.Balance, fee, out string name, out string tag, out string error);
        SocialControls.Paragraph(
            spriteBatch, fonts.Ui, GameText.Get(valid ? "social.create.ready_hint" : error),
            new RectangleF(form.X, layout.TagInput.Bottom + UiMetrics.Space3, form.Width, 40f), valid ? UiPalette.SuccessText : UiPalette.TextMuted);

        RectangleF preview = SocialModalLayout.Inner(layout.PreviewCard);
        string banner = _preview.Get(
            (tag.Length > 0 ? tag : GameText.Get("social.create.tag_preview"), name.Length > 0 ? name : GameText.Get("social.create.preview_placeholder")),
            static k => $"[{k.Tag}] {k.Name}");
        RectangleF bannerRect = new(preview.X, preview.Y + 68f, preview.Width, 28f);
        UiText.DrawCenteredTruncatedText(
            spriteBatch, fonts.Ui, banner, in bannerRect, preview.Width, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.TitleScale);

        string feeLine = fee > 0U
            ? _fee.Get(
                (fee, Math.Max(0L, frame.Balance), GameText.Current.Version),
                static k => GameText.Format(
                    "social.create.fee",
                    new TextArg("gold", k.Fee),
                    new TextArg("balance", k.Balance)))
            : GameText.Get("social.create.free");
        bool affords = CanAffordFee(frame.Balance, fee);
        float indent = affords ? 0f : MarkSide + UiMetrics.Space1;
        SocialControls.Paragraph(
            spriteBatch, fonts.Ui, feeLine, new RectangleF(layout.Fee.X + indent, layout.Fee.Y, layout.Fee.Width - indent, layout.Fee.Height),
            affords ? UiPalette.SuccessText : UiPalette.DangerText);
        RectangleF submit = layout.Submit;
        UiButton.DrawLabel(spriteBatch, fonts.Ui, CreateLabel(fee), in submit, frame.Pointer.State(in submit, valid));
    }
}
