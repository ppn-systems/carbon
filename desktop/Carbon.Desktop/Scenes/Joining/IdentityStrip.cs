// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>
/// Who is signing in, with the button to be somebody else: the hero's face and the line, bare on the card, so it does
/// not look like a field to type in.
/// </summary>
internal sealed class IdentityStrip
{
    private const float ChangeWidth = 104f;
    private const float FaceSide = 26f;
    private const float TextLeft = 34f;

    private readonly CachedText _line = new();
    private RectangleF _row;
    private float _width;

    /// <summary>Gets or sets the face drawn before the line; without one, or without art, the hero's field icon is.</summary>
    public HeroFace? Face { get; set; }

    /// <summary>Gets where the line stands.</summary>
    internal RectangleF Line => _row;

    public MenuButton ChangeNameButton { get; } = new(GameText.Get("server_join.change_name"), MenuButtonStyle.Secondary);

    public void Place(float x, float y, float width)
    {
        _row = new RectangleF(x, y, width - ChangeWidth - 10f, 34f);
        _width = width;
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

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => this.ChangeNameButton.DrawSkin(spriteBatch, skin);

    public void DrawGeometry(GeometryBatch geometry, float elapsed)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        Vector2 center = new(_row.X + (FaceSide * 0.5f), _row.Y + (_row.Height * 0.5f));
        if (this.Face?.Draw(geometry, center, FaceSide, elapsed) != true)
        {
            MenuIcons.DrawField(geometry, MenuFieldIcon.Character, center, MenuPalette.Icon);
        }

        geometry.FillRectangle(new RectangleF(_row.X, _row.Bottom + 4f, _width, 1f), MenuPalette.Divider);
        this.ChangeNameButton.DrawOverlay(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, string subtitleKey, string name)
    {
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            _line.Format(subtitleKey, new TextArg("name", name)),
            new Vector2(_row.X + TextLeft, _row.Y + 8f),
            _row.Width - TextLeft,
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            1f);
        this.ChangeNameButton.DrawText(spriteBatch, font);
    }
}
