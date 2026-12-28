// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Heroes;

/// <summary>
/// The page of the owner's heroes (ADR-204 D2): the cards, the keys and the pointer that choose among them, and the
/// buttons that enter, make another hero or leave.
/// </summary>
internal sealed class HeroChoicePage : IMenuPage
{
    private readonly MenuFlow _flow;
    private readonly HeroChoice _choice;
    private readonly HeroCards _cards;
    private readonly MenuButton _enter = new(string.Empty, MenuButtonStyle.Primary);
    private readonly MenuButton _another = new(string.Empty, MenuButtonStyle.Secondary);
    private readonly MenuButton _title = new(string.Empty, MenuButtonStyle.Secondary);
    private readonly MenuButtonRing<Stop> _ring;
    private readonly NewHeroRequest? _asked;
    private readonly RaceCatalog _shippedRaces = RaceCatalog.LoadShippedDefaults();

    private IReadOnlyList<CharacterRosterEntry> _shown = [];
    private DoubleClickTracker<int> _clicks;
    private RectangleF _lineRect;
    private RectangleF _keysRect;

    public HeroChoicePage(MenuFlow flow, NewHeroRequest? asked, IReadOnlyList<CharacterRosterEntry>? listed = null)
    {
        _flow = flow;
        _asked = asked;
        _choice = new HeroChoice(flow, asked, listed);
        _cards = new HeroCards(flow.Mods.VectorArt, flow.Options.View.MenuMotion);
        _ring = new MenuButtonRing<Stop>(
            flow.Audio,
            new(Stop.Enter, _enter),
            new(Stop.Another, _another),
            new(Stop.Title, _title));
    }

    private enum Stop
    {
        Enter,
        Another,
        Title,
    }

    /// <inheritdoc/>
    public string Title => GameText.Get("heroes.header");

    /// <inheritdoc/>
    public float BandTop => 76f;

    /// <inheritdoc/>
    public float BandInset => 104f;

    /// <summary>Gets whether the step this page takes leads into the world.</summary>
    internal bool IsEnteringWorld { get; private set; }

    /// <summary>Gets the choosing under way (tests).</summary>
    internal HeroChoice Choice => _choice;

    /// <summary>Gets the cards (tests).</summary>
    internal HeroCards Cards => _cards;

    /// <summary>Gets the Enter button bounds (tests).</summary>
    internal RectangleF EnterButtonBounds => _enter.Bounds;

    /// <summary>Gets the New hero button bounds (tests).</summary>
    internal RectangleF AnotherButtonBounds => _another.Bounds;

    public void Open()
    {
        _enter.Text = GameText.Get("heroes.enter");
        _another.Text = GameText.Get("heroes.new");
        _title.Text = GameText.Get("heroes.title");
        _choice.Open();
    }

    /// <inheritdoc/>
    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        const float buttonW = 220f;
        const float gap = 16f;
        _cards.Layout(new RectangleF(0f, bandTop, width, bandBottom - bandTop - 48f));
        _lineRect = new RectangleF(0f, bandBottom - 44f, width, 20f);
        _keysRect = new RectangleF(0f, bandBottom - 22f, width, 18f);

        float y = bandBottom + 24f;
        float x = MathF.Floor((width - (buttonW * 3f) - (gap * 2f)) * 0.5f);
        _title.Bounds = new RectangleF(x, y, buttonW, 40f);
        _another.Bounds = new RectangleF(x + buttonW + gap, y, buttonW, 40f);
        _enter.Bounds = new RectangleF(x + ((buttonW + gap) * 2f), y, buttonW, 40f);
        return new RectangleF(x, bandTop, (buttonW * 3f) + (gap * 2f), _enter.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    public MenuStep Update(in MenuFrame frame)
    {
        switch (_choice.Poll())
        {
            case HeroChoiceEnd.Entered:
                this.IsEnteringWorld = true;
                return MenuStep.To(() => new WorldGameplayScene(_flow));
            case HeroChoiceEnd.Refused:
                NewHeroRequest refused = _asked! with { Refusal = _choice.Error };
                return MenuStep.To(() => new NewHeroScene(_flow, refused));
            case HeroChoiceEnd.Left:
                return MenuStep.To(() => new StartScene(_flow));
            case HeroChoiceEnd.None:
            default:
                break;
        }

        if (!ReferenceEquals(_shown, _choice.Heroes))
        {
            _shown = _choice.Heroes;
            _cards.Show(_shown, (_flow.Session.Progression.Current ?? ProgressionConfig.LoadShippedDefaults()).PowerRealms);
        }

        _enter.IsEnabled = !_choice.IsBusy && _shown.Count > 0;
        _another.IsEnabled = !_choice.IsBusy && _choice.MayMakeAnother && _shown.Count > 0;
        _title.IsEnabled = !_choice.IsBusy;
        this.TakeKeys(in frame);
        this.TakePointer(in frame);
        switch (_ring.Update(in frame, frame.Keys.IsKeyPressed(Key.Space)))
        {
            case Stop.Enter:
                _choice.Enter();
                break;
            case Stop.Another:
                return MenuStep.To(() => new NewHeroScene(_flow));
            case Stop.Title:
                _choice.Leave();
                break;
            case null:
            default:
                if (frame.Enter)
                {
                    _choice.Enter();
                }

                break;
        }

        return default;
    }

    /// <inheritdoc/>
    public void AppendChar(char ch)
    {
    }

    /// <inheritdoc/>
    public void Backspace()
    {
    }

    /// <inheritdoc/>
    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _cards.DrawSkins(spriteBatch, skin, _choice.Chosen);
        _title.DrawSkin(spriteBatch, skin);
        _another.DrawSkin(spriteBatch, skin);
        _enter.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _cards.DrawGeometry(geometry, _flow.Session.Races.Current ?? _shippedRaces, _choice.Chosen, canvas.Time);
        _title.DrawOverlay(geometry);
        _another.DrawOverlay(geometry);
        _enter.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        ColorRgba black = UiPalette.TextOutline;
        _cards.DrawTexts(spriteBatch, font, _choice.Chosen);
        string line = _choice.IsEntering ? GameText.Get("heroes.entering")
            : _choice.Error.Length > 0 ? _choice.Error
            : _shown.Count == 0 ? GameText.Get("heroes.loading")
            : string.Empty;
        if (line.Length > 0)
        {
            UiText.DrawCenteredText(spriteBatch, font, line, in _lineRect, _choice.Error.Length > 0 ? UiPalette.DangerBorder : UiPalette.TextMuted, black, 1f);
        }

        UiText.DrawCenteredText(spriteBatch, font, GameText.Get("heroes.keys"), in _keysRect, UiPalette.TextMuted, black, 0.85f);
        _title.DrawText(spriteBatch, font);
        _another.DrawText(spriteBatch, font);
        _enter.DrawText(spriteBatch, font);
    }

    private void TakeKeys(in MenuFrame frame)
    {
        if (frame.Keys.IsKeyPressed(Key.Left))
        {
            _choice.Choose(_choice.Chosen - 1);
        }

        if (frame.Keys.IsKeyPressed(Key.Right))
        {
            _choice.Choose(_choice.Chosen + 1);
        }

        if (frame.Keys.IsKeyPressed(Key.Tab))
        {
            _ring.Move(frame.Shift);
            _ring.Show();
        }

        if (frame.Keys.IsKeyPressed(Key.Escape))
        {
            _choice.Leave();
        }
    }

    private void TakePointer(in MenuFrame frame)
    {
        int card = frame.LeftPressed ? _cards.At(frame.Pointer) : -1;
        if (card < 0)
        {
            return;
        }

        _choice.Choose(card);
        if (_clicks.Click(card, frame.Time))
        {
            _choice.Enter();
        }
    }
}
