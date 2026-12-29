// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>The widget one row of the look is drawn by: its picker, or a toggle where the row has two sides.</summary>
internal readonly record struct LookWidget(MenuPicker Picker, MenuToggle? Toggle)
{
    /// <summary>
    /// Takes the pointer and returns the steps it asks of the row: none, one by an arrow, or as many as lie between the
    /// chosen swatch and the one clicked.
    /// </summary>
    public int Update(Vector2 pointer, bool leftDown, bool leftPressed, float dt) => this.Toggle is { } toggle
        ? toggle.Update(pointer, leftPressed, dt) ? 1 : 0
        : this.Picker.Update(pointer, leftDown, leftPressed, dt);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (this.Toggle is { } toggle)
        {
            toggle.DrawSkin(spriteBatch, skin);
        }
        else
        {
            this.Picker.DrawSkin(spriteBatch, skin);
        }
    }

    public void DrawOverlay(GeometryBatch geometry)
    {
        if (this.Toggle is { } toggle)
        {
            toggle.DrawOverlay(geometry);
        }
        else
        {
            this.Picker.DrawOverlay(geometry);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (this.Toggle is { } toggle)
        {
            toggle.DrawText(spriteBatch, font);
        }
        else
        {
            this.Picker.DrawText(spriteBatch, font);
        }
    }
}
