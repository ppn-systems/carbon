// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Title;

/// <summary>The six buttons of the title screen: where they are, which has the focus and which one was taken.</summary>
internal sealed class TitleButtons
{
    private const float IconRadius = 11.5f;
    private const float CaptionGap = 4f;

    // In the order of StartMenuAction, which is also the order the focus walks.
    private readonly MenuButton[] _buttons =
    [
        new(string.Empty, MenuButtonStyle.Primary),
        new(string.Empty, MenuButtonStyle.Secondary),
        new(string.Empty, MenuButtonStyle.Secondary),
        new(string.Empty, MenuButtonStyle.Secondary),
        new(string.Empty, MenuButtonStyle.Quit),
        new(string.Empty, MenuButtonStyle.Secondary),
    ];

    private readonly MenuButtonRing<StartMenuAction> _ring;
    private readonly TitleHeroChip _chip;
    private string _languageCaption = string.Empty;
    private string _profileCaption = string.Empty;

    public TitleButtons(IUiSoundSink? sounds, TitleHeroChip chip)
    {
        _chip = chip;
        StartMenuAction[] actions = Enum.GetValues<StartMenuAction>();
        MenuStop<StartMenuAction>[] stops = new MenuStop<StartMenuAction>[actions.Length];
        for (int i = 0; i < actions.Length; i++)
        {
            stops[i] = new MenuStop<StartMenuAction>(actions[i], _buttons[i]);
        }

        _ring = new MenuButtonRing<StartMenuAction>(sounds, stops);
        this.Relabel();
    }

    /// <summary>Gets the action with the keyboard focus.</summary>
    public StartMenuAction Focus => _ring.Current;

    /// <summary>Gets where the button of <paramref name="action"/> is, in canvas units.</summary>
    public RectangleF Bounds(StartMenuAction action) => _buttons[(int)action].Bounds;

    /// <summary>Gets whether the caption under Language shows.</summary>
    internal bool ShowsLanguageCaption => Pointed(_buttons[(int)StartMenuAction.Language]);

    /// <summary>Gets whether the caption under the hero shows: always until the hero is named.</summary>
    internal bool ShowsProfileCaption => _chip.IsUnnamed || Pointed(_buttons[(int)StartMenuAction.Profile]);

    /// <summary>Gets whether the hero still has the name it came with.</summary>
    internal bool MarksUnnamedHero => _chip.IsUnnamed;

    /// <summary>
    /// Words the buttons in the language in use. Language is a sign and Profile a face and a name, so each has a caption
    /// of its own.
    /// </summary>
    public void Relabel()
    {
        _buttons[(int)StartMenuAction.Singleplayer].Text = GameText.Get("menu.singleplayer");
        _buttons[(int)StartMenuAction.Multiplayer].Text = GameText.Get("menu.multiplayer");
        _buttons[(int)StartMenuAction.Options].Text = GameText.Get("menu.options");
        _buttons[(int)StartMenuAction.Quit].Text = GameText.Get("login.quit");
        _languageCaption = GameText.Get("language.header");
        _profileCaption = GameText.Get("profile.header");
    }

    /// <summary>
    /// Places the buttons, <paramref name="arrival"/> arrived, and returns the rectangle they take, with room under them
    /// for a status line when <paramref name="statusShown"/> is set.
    /// </summary>
    public RectangleF Layout(int width, int height, bool statusShown, TitleArrival arrival)
    {
        const float buttonWidth = 440f;
        const float primaryHeight = 46f;
        const float utilityHeight = 44f;
        const float gap = 12f;
        const float utilityRowGap = 24f;
        const float utilityGap = 10f;
        float x = MathF.Floor((width - buttonWidth) * 0.5f);
        float top = MathF.Max(TitlePainter.Top(height) + 148f, MathF.Floor(height * 0.44f));

        float y = top;
        this.Place(StartMenuAction.Singleplayer, new RectangleF(x, y, buttonWidth, primaryHeight), arrival.Singleplayer);
        y += primaryHeight + gap;
        this.Place(StartMenuAction.Multiplayer, new RectangleF(x, y, buttonWidth, primaryHeight), arrival.Multiplayer);
        y += primaryHeight + utilityRowGap;

        float half = MathF.Floor((buttonWidth - utilityGap) * 0.5f);
        float quitX = x + half + utilityGap;
        this.Place(StartMenuAction.Options, new RectangleF(x, y, half, utilityHeight), arrival.Row);
        this.Place(StartMenuAction.Quit, new RectangleF(quitX, y, x + buttonWidth - quitX, utilityHeight), arrival.Row);
        float languageX = MathF.Max(12f, x - utilityGap - utilityHeight);
        this.Place(StartMenuAction.Language, new RectangleF(languageX, y, utilityHeight, utilityHeight), arrival.Row);
        float profileX = MathF.Min(width - TitleHeroChip.Width - 12f, x + buttonWidth + utilityGap);
        this.Place(StartMenuAction.Profile, new RectangleF(profileX, y, TitleHeroChip.Width, utilityHeight), arrival.Row);

        float totalHeight = y + utilityHeight - top + (statusShown ? 52f : 0f);
        return new RectangleF(x, top, buttonWidth, totalHeight);
    }

    /// <summary>
    /// Walks the focus by the keys of <paramref name="frame"/> and returns the action clicked or activated. While
    /// <paramref name="busy"/>, only Quit can be taken.
    /// </summary>
    public StartMenuAction? Update(in MenuFrame frame, bool busy)
    {
        bool tab = frame.Keys.IsKeyPressed(Key.Tab);
        if (frame.Keys.IsKeyPressed(Key.Down) || frame.Keys.IsKeyPressed(Key.Right) || (tab && !frame.Shift))
        {
            _ring.Move(reverse: false);
        }
        else if (frame.Keys.IsKeyPressed(Key.Up) || frame.Keys.IsKeyPressed(Key.Left) || (tab && frame.Shift))
        {
            _ring.Move(reverse: true);
        }

        for (int i = 0; i < _buttons.Length; i++)
        {
            _buttons[i].IsEnabled = !busy || i == (int)StartMenuAction.Quit;
        }

        _ring.Show();
        return _ring.Update(in frame, frame.Activate);
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => _ring.DrawSkins(spriteBatch, skin);

    /// <summary>Draws the focus marks, then the globe of Language and the face of the hero.</summary>
    public void DrawGeometry(GeometryBatch geometry, float time)
    {
        _ring.DrawOverlays(geometry);
        MenuButton language = _buttons[(int)StartMenuAction.Language];
        MenuIcons.DrawLanguageGlobe(geometry, Center(language), IconRadius, SignColor(language));
        _chip.DrawGeometry(geometry, _buttons[(int)StartMenuAction.Profile], time);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont)
    {
        _ring.DrawTexts(spriteBatch, font);
        MenuButton profile = _buttons[(int)StartMenuAction.Profile];
        _chip.DrawName(spriteBatch, font, profile);
        if (this.ShowsProfileCaption)
        {
            DrawCaption(spriteBatch, captionFont, _profileCaption, profile);
        }

        if (this.ShowsLanguageCaption)
        {
            DrawCaption(spriteBatch, captionFont, _languageCaption, _buttons[(int)StartMenuAction.Language]);
        }
    }

    private static bool Pointed(MenuButton button) => button.IsHovered || button.IsFocused;

    private static void DrawCaption(SpriteBatch spriteBatch, BitmapFont font, string text, MenuButton button)
    {
        RectangleF b = button.Bounds;
        float width = font.MeasureString(text, TextLayoutOptions.Default, 1f).Width;
        Vector2 at = new(MathF.Floor(b.X + ((b.Width - width) * 0.5f)), b.Bottom + CaptionGap);
        spriteBatch.DrawOutlinedString(
            font, text, at, UiPalette.TextWarm.WithAlphaFactor(button.Appear), UiPalette.TextOutline.WithAlphaFactor(button.Appear), 1f);
    }

    private static Vector2 Center(MenuButton button)
    {
        RectangleF content = button.ContentBounds();
        return new Vector2(content.X + (content.Width * 0.5f), content.Y + (content.Height * 0.5f));
    }

    private static ColorRgba SignColor(MenuButton button) =>
        (button.IsHovered || button.IsFocused ? UiPalette.TextWarm : UiPalette.TextPrimary).WithAlphaFactor(button.Appear);

    private void Place(StartMenuAction action, RectangleF bounds, float appear)
    {
        _buttons[(int)action].Bounds = bounds;
        _buttons[(int)action].Appear = appear;
    }
}
