// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>"Connecting" and "Entering the world": nothing to do but wait, or go back.</summary>
internal sealed class WaitingJoinCard : JoinCard
{
    private RectangleF _subtitle;

    public WaitingJoinCard(JoinState state, JoinCardFrame frame)
        : base(state, frame)
    {
    }

    public override string Title => GameText.Get(
        this.State.Display.Step == ServerJoinMode.EnteringWorld ? "server_join.entering_world" : "server_join.connecting");

    public override float ContentHeight => 116f;

    public override void Place(float panelX, float x, float y, float width)
    {
        _subtitle = new RectangleF(x, y + 6f, width, 24f);
        this.Frame.PrimaryButton.Bounds = default;
        this.Frame.BackButton.Bounds = new RectangleF(MathF.Floor(panelX + ((JoinCardFrame.PanelWidth - 180f) * 0.5f)), y + 48f, 180f, 38f);
    }

    public override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font) =>
        UiText.DrawCenteredText(spriteBatch, font, this.Title, in _subtitle, UiPalette.TextWarm, UiPalette.TextOutline, 1f);
}
