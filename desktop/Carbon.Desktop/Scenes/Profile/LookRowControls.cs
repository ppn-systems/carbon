// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>The controls of the <see cref="LookRows"/>: where they stand, what they say, their input and drawing.</summary>
internal sealed class LookRowControls(LookRows rows)
{
    private const float Pitch = 40f;
    private const float Height = 32f;

    private readonly MenuPicker[] _pickers = CreatePickers();
    private readonly MenuToggle _toggle = new(string.Empty, string.Empty);
    private readonly CachedText[] _rowText = [new(), new(), new(), new(), new(), new()];
    private readonly CachedText[] _indexText = [new(), new(), new(), new(), new(), new()];
    private readonly IReadOnlyList<AppearanceChoiceDefinition>?[] _shown = new IReadOnlyList<AppearanceChoiceDefinition>?[LookRows.Capacity];

    /// <summary>Gets the rectangle the wheel scrolls the options in.</summary>
    public RectangleF OptionsBounds { get; private set; }

    /// <summary>Gets the rectangle of the body toggle (tests).</summary>
    public RectangleF ToggleBounds => _toggle.Bounds;

    /// <summary>Gets the rectangle of <paramref name="row"/>'s picker (tests).</summary>
    public RectangleF Bounds(int row) => _pickers[row].Bounds;

    /// <summary>Gets the rectangle of swatch <paramref name="choice"/> of <paramref name="row"/> (tests).</summary>
    public RectangleF SwatchBounds(int row, int choice) => _pickers[row].SwatchBounds(choice);

    /// <summary>Places the rows from <paramref name="left"/>, <paramref name="top"/> downwards.</summary>
    public void Layout(float left, float top, float width)
    {
        for (int row = 0; row < LookRows.Capacity; row++)
        {
            _pickers[row].Bounds = new RectangleF(left, top + (row * Pitch), width, Height);
        }

        _toggle.Bounds = _pickers[LookRows.Body].Bounds;
        this.OptionsBounds = new RectangleF(left, top + (LookRows.FirstOption * Pitch), width, LookRows.OptionCapacity * Pitch);
    }

    /// <summary>Makes the controls say what the rows hold.</summary>
    public void Follow()
    {
        for (int row = 0; row < rows.Count; row++)
        {
            MenuPicker picker = _pickers[row];
            int choices = rows.Choices(row);
            picker.SetCount(Math.Max(1, choices));
            picker.Index = rows.Chosen(row);
            this.Colour(row);
            picker.Text = _rowText[row].Format("appearance.row", new TextArg("label", GameText.Get(rows.LabelKey(row))), new TextArg("value", GameText.Get(rows.ValueKey(row))));
            picker.IndexText = choices > 1
                ? _indexText[row].Format("character.appearance.index", new TextArg("index", picker.Index + 1), new TextArg("count", choices))
                : string.Empty;
        }

        if (rows.IsToggle(LookRows.Body))
        {
            _toggle.First = GameText.Get(rows.BodyKey(0));
            _toggle.Second = GameText.Get(rows.BodyKey(1));
            _toggle.Selected = rows.Chosen(LookRows.Body);
        }
    }

    /// <summary>Enables the rows that have something to choose.</summary>
    public void Enable()
    {
        for (int row = 0; row < LookRows.Capacity; row++)
        {
            _pickers[row].IsEnabled = rows.Choices(row) > 1;
        }
    }

    /// <summary>Puts the focus mark on <paramref name="row"/> or takes it off.</summary>
    public void Mark(int row, bool focused)
    {
        _pickers[row].IsFocused = focused;
        if (row == LookRows.Body)
        {
            _toggle.IsFocused = focused;
        }
    }

    /// <summary>Takes the pointer and steps the rows it clicks.</summary>
    public void Update(Vector2 pointer, bool leftDown, bool leftPressed, float dt)
    {
        for (int row = 0; row < rows.Count; row++)
        {
            int step = this.Widget(row).Update(pointer, leftDown, leftPressed, dt);
            if (step != 0)
            {
                rows.Step(row, step);
            }
        }
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        for (int row = 0; row < rows.Count; row++)
        {
            this.Widget(row).DrawSkin(spriteBatch, skin);
        }
    }

    public void DrawOverlays(GeometryBatch geometry)
    {
        for (int row = 0; row < rows.Count; row++)
        {
            this.Widget(row).DrawOverlay(geometry);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        for (int row = 0; row < rows.Count; row++)
        {
            this.Widget(row).DrawText(spriteBatch, font);
        }
    }

    private static MenuPicker[] CreatePickers()
    {
        MenuPicker[] pickers = new MenuPicker[LookRows.Capacity];
        for (int i = 0; i < pickers.Length; i++)
        {
            pickers[i] = new MenuPicker(1);
        }

        return pickers;
    }

    // Built again only when the row shows another option, so a frame allocates nothing.
    private void Colour(int row)
    {
        IReadOnlyList<AppearanceChoiceDefinition>? choices = rows.Palette(row);
        if (ReferenceEquals(choices, _shown[row]))
        {
            return;
        }

        _shown[row] = choices;
        MenuSwatch[]? swatches = choices is null ? null : new MenuSwatch[choices.Count];
        for (int i = 0; i < (swatches?.Length ?? 0); i++)
        {
            IReadOnlyList<uint> rgb = choices![i].Rgb;
            swatches![i] = new MenuSwatch(Colour(rgb[0]), rgb.Count > 1 ? Colour(rgb[1]) : null);
        }

        _pickers[row].Swatches = swatches;
    }

    private static ColorRgba Colour(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private LookWidget Widget(int row) => new(_pickers[row], rows.IsToggle(row) ? _toggle : null);
}
