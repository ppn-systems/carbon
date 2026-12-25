// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>Who is signing in, with the button to be somebody else.</summary>
internal sealed class IdentityStrip
{
    private const float ChangeWidth = 104f;

    private readonly CachedText _line = new();
    private RectangleF _inset;

    public MenuButton ChangeNameButton { get; } = new(GameText.Get("server_join.change_name"), MenuButtonStyle.Secondary);

    public void Place(float x, float y, float width)
    {
        _inset = new RectangleF(x, y, width - ChangeWidth - 10f, 34f);
        this.ChangeNameButton.Bounds = new RectangleF(x + width - ChangeWidth, y, ChangeWidth, 34f);
    }

    public void SyncFocus(ServerJoinFocus focus) => this.ChangeNameButton.IsFocused = focus == ServerJoinFocus.ChangeName;

    public JoinCardAction Update(in JoinCardInput input, ServerJoinFocus focus, bool busy)
    {
        this.ChangeNameButton.IsEnabled = !busy;
        return !busy && (this.ChangeNameButton.Update(input.Pointer, input.LeftDown, input.LeftPressed, input.Dt) ||
            (input.Activate && focus == ServerJoinFocus.ChangeName))
            ? JoinCardAction.ChangeName
            : JoinCardAction.None;
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        skin.DrawInset(spriteBatch, in _inset, UiPalette.SlotFill, UiPalette.BorderSubtle);
        this.ChangeNameButton.DrawSkin(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry) => this.ChangeNameButton.DrawOverlay(geometry);

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, string subtitleKey, string name)
    {
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            _line.Format(subtitleKey, new TextArg("name", name)),
            new Vector2(_inset.X + 10f, _inset.Y + 8f),
            _inset.Width - 20f,
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            1f);
        this.ChangeNameButton.DrawText(spriteBatch, font);
    }
}
