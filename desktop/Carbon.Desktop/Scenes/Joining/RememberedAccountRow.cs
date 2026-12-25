// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>The other account remembered for this server, above the sign-in: continue as it, or forget it.</summary>
internal sealed class RememberedAccountRow
{
    public const float Height = 54f;
    private const float ForgetWidth = 110f;

    private RectangleF _divider;

    public MenuButton ContinueButton { get; } = new(string.Empty, MenuButtonStyle.Secondary);

    public MenuButton ForgetButton { get; } = new(GameText.Get("server_join.clear_saved"), MenuButtonStyle.Secondary);

    public void Place(float x, float y, float width)
    {
        this.ContinueButton.Bounds = new RectangleF(x, y, width - ForgetWidth - 10f, 36f);
        this.ForgetButton.Bounds = new RectangleF(x + width - ForgetWidth, y, ForgetWidth, 36f);
        _divider = new RectangleF(x, this.ContinueButton.Bounds.Bottom + 9f, width, 1f);
    }

    public void Clear()
    {
        this.ContinueButton.Bounds = default;
        this.ForgetButton.Bounds = default;
        _divider = default;
    }

    public void SyncFocus(ServerJoinFocus focus)
    {
        this.ContinueButton.IsFocused = focus == ServerJoinFocus.Continue;
        this.ForgetButton.IsFocused = focus == ServerJoinFocus.Forget;
    }

    public JoinCardAction Update(in JoinCardInput input, ServerJoinFocus focus, bool busy, bool continuing)
    {
        this.ContinueButton.IsEnabled = !busy;
        this.ContinueButton.IsBusy = busy && continuing;
        this.ForgetButton.IsEnabled = !busy;
        if (!busy && (this.ContinueButton.Update(input.Pointer, input.LeftDown, input.LeftPressed, input.Dt) ||
            (input.Activate && focus == ServerJoinFocus.Continue)))
        {
            return JoinCardAction.ContinueAs;
        }

        return !busy && (this.ForgetButton.Update(input.Pointer, input.LeftDown, input.LeftPressed, input.Dt) ||
            (input.Activate && focus == ServerJoinFocus.Forget))
            ? JoinCardAction.Forget
            : JoinCardAction.None;
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        this.ContinueButton.DrawSkin(spriteBatch, skin);
        this.ForgetButton.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        this.ContinueButton.DrawOverlay(geometry);
        this.ForgetButton.DrawOverlay(geometry);
        geometry.FillRectangle(in _divider, MenuPalette.Divider);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        this.ContinueButton.DrawText(spriteBatch, font);
        this.ForgetButton.DrawText(spriteBatch, font);
    }
}
