// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>A failure with no card of its own: Retry or Back.</summary>
internal sealed class FailedJoinCard : JoinCard
{
    private RectangleF _subtitle;

    public FailedJoinCard(JoinState state, JoinCardFrame frame)
        : base(state, frame)
    {
    }

    public override string Title => GameText.Get("server_join.error.connection_failed");

    public override float ContentHeight => 118f;

    public override void Place(float panelX, float x, float y, float width)
    {
        _subtitle = new RectangleF(x, y + 6f, width, 24f);
        float half = MathF.Floor((width - 12f) * 0.5f);
        this.Frame.PrimaryButton.Bounds = new RectangleF(x, y + 48f, half, 40f);
        this.Frame.BackButton.Bounds = new RectangleF(x + half + 12f, y + 48f, width - half - 12f, 40f);
    }

    public override void Open() => this.Frame.PrimaryButton.Text = GameText.Get("server_join.retry");

    public override JoinCardAction Update(in JoinCardInput input)
    {
        bool busy = this.State.Busy;
        this.Frame.PrimaryButton.IsEnabled = !busy;
        bool retry = input.Activate && this.Form.Focus == ServerJoinFocus.Submit;
        return !busy && (this.Frame.PrimaryButton.Update(input.Pointer, input.LeftDown, input.LeftPressed, input.Dt) || retry)
            ? JoinCardAction.Retry
            : JoinCardAction.None;
    }

    public override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => this.Frame.PrimaryButton.DrawSkin(spriteBatch, skin);

    public override void DrawGeometry(GeometryBatch geometry, BitmapFont font, float elapsed) => this.Frame.PrimaryButton.DrawOverlay(geometry);

    public override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        UiText.DrawCenteredText(spriteBatch, font, this.Title, in _subtitle, MenuPalette.ErrorText, UiPalette.TextOutline, 1f);
        this.Frame.PrimaryButton.DrawText(spriteBatch, font);
    }
}
