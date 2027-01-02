// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Hud.Codex.Scenery;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Rendering.Cells;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.App.Hud.Codex.Places;

/// <summary>The places (prompt 452): a wall of what is built in the world and the page of the chosen one.</summary>
internal sealed class CodexPlacesPage : ICodexPage, IFocusSlider
{
    private static readonly string[] s_order = ["where", "do", "get", "beware"];
    private static readonly string[] s_labelKeys = ["codex_place.label.where", "codex_place.label.do", "codex_place.label.get", "codex_place.label.beware"];
    private static readonly string[][] s_lineKeys = LineKeys();
    private static readonly string[] s_aboutKeys = AboutKeys();

    private readonly ExploredChunks? _explored;
    private readonly CodexProse _prose = new();
    private readonly UiScrollBar _wallBar = new();
    private readonly UiScrollBar _textBar = new();
    private readonly CachedText _found = new();

    // What the prose was broken for.
    private (int Place, int Version, float Width, BitmapFont? Font) _broken = (-1, -1, 0f, null);
    private ScrollRange? _textScroll;

    // Made once for the batch the pictures are drawn on.
    private (GeometryBatch Batch, GeometryCellCanvas Canvas)? _cells;

    public CodexPlacesPage(ExploredChunks? explored) => _explored = explored;

    /// <summary>Gets the lines of the chosen place's page.</summary>
    internal CodexProse Prose => _prose;

    public void Prepare(in CodexFrame frame)
    {
        CodexPlacesLayout layout = new(frame.Layout);
        layout.Wall(frame.State.PlaceScroll).Fit(CodexPlaces.All.Length);
        this.Break(frame.Font, in layout, frame.State);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexPlacesLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        CodexCellGrid wall = layout.Wall(state.PlaceScroll);
        for (int c = 0; wall.TryGet(c, CodexPlaces.All.Length, out int index, out RectangleF cell); c++)
        {
            UiRow.Draw(spriteBatch, skin, in cell, Over(cell, frame.Mouse), index == Chosen(state));
        }

        _wallBar.Draw(spriteBatch, skin, layout.Track, state.PlaceScroll, frame.Mouse);
        _textBar.Draw(spriteBatch, skin, layout.TextTrack, state.PlaceTextScroll, frame.Mouse);
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        CodexPlacesLayout layout = new(frame.Layout);
        if (_cells is not { } made || !ReferenceEquals(made.Batch, batch))
        {
            _cells = made = (batch, new GeometryCellCanvas(batch));
        }

        CodexCellGrid wall = layout.Wall(frame.State.PlaceScroll);
        for (int c = 0; wall.TryGet(c, CodexPlaces.All.Length, out int index, out RectangleF cell); c++)
        {
            CodexPlace place = CodexPlaces.All[index];
            RectangleF inside = new(cell.X + 4f, cell.Y + 4f, cell.Width - 8f, cell.Height - 8f);
            CodexScenePainter.Draw(batch, frame.Art, place.Scene, in inside, this.IsUnseen(place), made.Canvas);
        }

        CodexPlace chosen = CodexPlaces.All[Chosen(frame.State)];
        RectangleF picture = layout.Picture;
        CodexScenePainter.Draw(batch, frame.Art, chosen.Scene, in picture, this.IsUnseen(chosen), made.Canvas);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexPlacesLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        BitmapFont font = frame.Font;
        CodexPlace chosen = CodexPlaces.All[Chosen(state)];

        RectangleF title = layout.Title;
        RectangleF name = new(title.X, title.Y, title.Width, 52f);
        _ = TwoLineText.Draw(spriteBatch, font, GameText.Get(chosen.NameKey), in name, UiPalette.TextWarm, centered: false, UiMetrics.TitleScale);
        if (chosen.Counted)
        {
            int found = this.Found(chosen);
            CodexText.At(
                spriteBatch, font, _found.Format("codex_place.found", new TextArg("count", found)), title.X, title.Y + 60f, title.Width,
                found > 0 ? UiPalette.SuccessText : UiPalette.TextMuted);
        }

        RectangleF text = layout.Text;
        _prose.Draw(spriteBatch, font, in text, state.PlaceTextScroll.First);

        CodexCellGrid wall = layout.Wall(state.PlaceScroll);
        for (int c = 0; wall.TryGet(c, CodexPlaces.All.Length, out int index, out RectangleF cell); c++)
        {
            if (Over(cell, frame.Mouse))
            {
                TextTip.Draw(spriteBatch, skin, font, GameText.Get(CodexPlaces.All[index].NameKey), in cell, frame.ViewportWidth, frame.ViewportHeight);
                break;
            }
        }
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexPlacesLayout layout = new(modal);
        layout.Wall(state.PlaceScroll).Fit(CodexPlaces.All.Length);
        if (_wallBar.HandlePointer(layout.Track, state.PlaceScroll, point, pressed: true, down: true)
            || _textBar.HandlePointer(layout.TextTrack, state.PlaceTextScroll, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.Wall(state.PlaceScroll).TryHit(point, CodexPlaces.All.Length, out int index))
        {
            state.SelectedPlaceIndex = index;
            _ = state.PlaceTextScroll.MoveTo(0);
        }
    }

    public void Scroll(int rows, Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexPlacesLayout layout = new(modal);
        layout.Wall(state.PlaceScroll).Fit(CodexPlaces.All.Length);

        // The wheel moves what it is over: the text when it overflows, else the wall.
        ScrollRange range = modal.RightPane.Contains(point) && state.PlaceTextScroll.IsScrollable ? state.PlaceTextScroll : state.PlaceScroll;
        _ = range.Step(rows);
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout modal, CodexModalState state)
    {
        CodexPlacesLayout layout = new(modal);
        _ = _wallBar.HandlePointer(layout.Track, state.PlaceScroll, point, pressed: false, down);
        _ = _textBar.HandlePointer(layout.TextTrack, state.PlaceTextScroll, point, pressed: false, down);
    }

    public void CollectFocus(FocusTargets targets, in CodexModalLayout modal, CodexModalState state)
    {
        CodexPlacesLayout layout = new(modal);
        CodexCellGrid wall = layout.Wall(state.PlaceScroll);
        wall.Fit(CodexPlaces.All.Length);
        for (int c = 0; wall.TryGet(c, CodexPlaces.All.Length, out _, out RectangleF cell); c++)
        {
            targets.Add(cell);
        }

        // A text with more lines than room takes the keyboard too: Left and Right move it a line.
        if (state.PlaceTextScroll.IsScrollable)
        {
            _textScroll = state.PlaceTextScroll;
            targets.AddSlider(layout.Text, this, 0);
        }
    }

    public bool TryFollowFocus(in RectangleF focused, bool backwards, in CodexModalLayout modal, CodexModalState state, out RectangleF next) =>
        new CodexPlacesLayout(modal).Wall(state.PlaceScroll).TryFollow(in focused, backwards, CodexPlaces.All.Length, out next);

    bool IFocusSlider.TakeKey(int index, EditingKey key)
    {
        if (_textScroll is not { } scroll)
        {
            return false;
        }

        return key switch
        {
            EditingKey.Left => scroll.Step(-1),
            EditingKey.Right => scroll.Step(1),
            EditingKey.Home => scroll.MoveTo(0),
            EditingKey.End => scroll.MoveTo(scroll.Max),
            EditingKey.Backspace or EditingKey.Delete or _ => false,
        };
    }

    /// <summary>Gets how many of this kind stand on the explored map of the bound world.</summary>
    internal int Found(CodexPlace place)
    {
        int found = 0;
        if (place.Counted && _explored is not null)
        {
            for (int i = 0; i < _explored.Landmarks.Count; i++)
            {
                MapLandmarkKind kind = _explored.Landmarks[i].Type;
                for (int m = 0; m < place.Marks.Length; m++)
                {
                    found += place.Marks[m] == kind ? 1 : 0;
                }
            }
        }

        return found;
    }

    private static int Chosen(CodexModalState state) => Math.Clamp(state.SelectedPlaceIndex, 0, CodexPlaces.All.Length - 1);

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private static string[][] LineKeys()
    {
        string[][] keys = new string[CodexPlaces.All.Length][];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = new string[s_order.Length];
            for (int l = 0; l < s_order.Length; l++)
            {
                keys[i][l] = CodexPlaces.All[i].Key + "." + s_order[l];
            }
        }

        return keys;
    }

    private static string[] AboutKeys()
    {
        string[] keys = new string[CodexPlaces.All.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = CodexPlaces.All[i].Key + ".about";
        }

        return keys;
    }

    private bool IsUnseen(CodexPlace place) => place.Counted && this.Found(place) == 0;

    // Breaks the chosen place's words into lines, once for a place, a language, its keys, a width and a font.
    private void Break(BitmapFont font, in CodexPlacesLayout layout, CodexModalState state)
    {
        int chosen = Chosen(state);
        RectangleF room = layout.Text;
        (int, int, float, BitmapFont?) wanted = (chosen, GameText.Current.Version, room.Width, font);
        if (_broken != wanted)
        {
            if (_broken.Place != chosen)
            {
                _ = state.PlaceTextScroll.MoveTo(0);
            }

            _broken = wanted;
            this.Write(font, chosen, room.Width);
        }

        state.PlaceTextScroll.Resize(_prose.Count, Math.Max(1, (int)(room.Height / CodexProse.LineHeight)));
    }

    private void Write(BitmapFont font, int chosen, float width)
    {
        CodexPlace place = CodexPlaces.All[chosen];
        _prose.Clear();
        _prose.Add(font, GameText.Format(s_aboutKeys[chosen], place.Numbers), width);
        _prose.AddGap();
        float indent = 0f;
        for (int l = 0; l < s_labelKeys.Length; l++)
        {
            indent = MathF.Max(indent, font.MeasureString(GameText.Get(s_labelKeys[l]), TextLayoutOptions.Default, UiMetrics.BodyScale).Width);
        }

        indent = MathF.Ceiling(indent) + UiMetrics.Space2;
        for (int l = 0; l < s_order.Length; l++)
        {
            if (GameText.Current.TryGet(s_lineKeys[chosen][l], out _))
            {
                _prose.Add(font, GameText.Format(s_lineKeys[chosen][l], place.Numbers), width - indent, indent, GameText.Get(s_labelKeys[l]));
            }
        }
    }
}
