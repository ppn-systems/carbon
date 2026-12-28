// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Scenes.Heroes;

/// <summary>The row of hero cards: each hero's figure, name, realm and power (ADR-204 D2).</summary>
internal sealed class HeroCards(SharedVectorArt art, bool motion)
{
    private const float CardWidth = 184f;
    private const float CardHeight = 300f;
    private const float Gap = 14f;
    private const float Margin = 24f;
    private const float FigureHeight = 148f;
    private const float FeetY = 192f;

    private static readonly ColorRgba s_floor = new(212, 186, 130, 58);
    private static readonly ColorRgba s_shadow = new(0, 0, 0, 130);

    private readonly List<Card> _cards = [];
    private RectangleF _area;

    /// <summary>Gets how many cards show.</summary>
    public int Count => _cards.Count;

    /// <summary>Takes the heroes to show, with the words each card says.</summary>
    public void Show(IReadOnlyList<CharacterRosterEntry> heroes, PowerRealmConfig? realms)
    {
        ArgumentNullException.ThrowIfNull(heroes);
        _cards.Clear();
        for (int i = 0; i < heroes.Count; i++)
        {
            CharacterRosterEntry hero = heroes[i];
            _cards.Add(new Card(
                hero,
                realms?.Resolve(hero.Power) is { } realm ? GameText.PowerRealmName(realm.Code) : string.Empty,
                GameText.Format("heroes.power", new TextArg("value", hero.Power))));
        }

        this.Arrange();
    }

    /// <summary>Places the row in the middle of <paramref name="area"/>, narrower cards when the canvas is narrow.</summary>
    public void Layout(in RectangleF area)
    {
        _area = area;
        this.Arrange();
    }

    /// <summary>Gets the card at <paramref name="point"/>, or -1.</summary>
    public int At(Vector2 point)
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            if (_cards[i].Bounds.Contains(point))
            {
                return i;
            }
        }

        return -1;
    }

    public RectangleF Bounds(int index) => _cards[index].Bounds;

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin, int chosen)
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            RectangleF card = _cards[i].Bounds;
            skin.DrawCard(spriteBatch, in card, i == chosen ? UiPalette.BorderActive : UiPalette.BorderSubtle, bodyAlpha: 234);
        }
    }

    public void DrawGeometry(GeometryBatch geometry, RaceCatalog? races, int chosen, float time)
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            RectangleF card = _cards[i].Bounds;
            Vector2 feet = new(MathF.Floor(card.X + (card.Width * 0.5f)), card.Y + FeetY);
            float pool = MathF.Min(card.Width * 0.42f, 72f);
            geometry.FillRadialGradient(feet, pool, i == chosen ? s_floor.WithAlpha(110) : s_floor, s_floor.WithAlpha(0), 32, 0.32f);
            geometry.FillRadialGradient(feet, pool * 0.45f, s_shadow, s_shadow.WithAlpha(0), 24, 0.3f);

            if (art.Value is { } library &&
                CharacterLookResolver.TryResolve(library, races, _cards[i].Hero.Look, out CompiledVectorRig? rig, out CharacterPalette palette) &&
                rig is not null)
            {
                InterfaceArt.Figure(geometry, rig, feet, FigureHeight, Direction8.South, library, motion && i == chosen ? time : 0f, palette);
            }

            if (i == chosen)
            {
                MenuButton.DrawFocusRing(geometry, in card, time);
            }
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, int chosen)
    {
        ColorRgba black = UiPalette.TextOutline;
        for (int i = 0; i < _cards.Count; i++)
        {
            Card card = _cards[i];
            float top = card.Bounds.Y + FeetY + 20f;
            Centred(spriteBatch, font, card.Hero.Name, card.Bounds, top, i == chosen ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1.1f);
            Centred(spriteBatch, font, card.Realm, card.Bounds, top + 28f, UiPalette.TextMuted, black, 0.9f);
            Centred(spriteBatch, font, card.Power, card.Bounds, top + 48f, UiPalette.TextPrimary, black, 0.9f);
            if (i == 0)
            {
                Centred(spriteBatch, font, GameText.Get("heroes.last_played"), card.Bounds, card.Bounds.Y + 12f, UiPalette.TextMuted, black, 0.8f);
            }
        }
    }

    private static void Centred(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF card, float y, ColorRgba color, ColorRgba outline, float scale)
    {
        float width = font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        float fitted = width > card.Width - 12f ? scale * ((card.Width - 12f) / width) : scale;
        float x = MathF.Floor(card.X + ((card.Width - MathF.Min(width, card.Width - 12f)) * 0.5f));
        spriteBatch.DrawOutlinedString(font, text, new Vector2(x, y), color, outline, fitted);
    }

    private void Arrange()
    {
        int count = _cards.Count;
        if (count == 0)
        {
            return;
        }

        float width = MathF.Floor(MathF.Min(CardWidth, (_area.Width - (Margin * 2f) - (Gap * (count - 1))) / count));
        float height = MathF.Min(CardHeight, _area.Height);
        float x = MathF.Floor(_area.X + ((_area.Width - (width * count) - (Gap * (count - 1))) * 0.5f));
        float y = MathF.Floor(_area.Y + ((_area.Height - height) * 0.5f));
        for (int i = 0; i < count; i++)
        {
            _cards[i] = _cards[i] with { Bounds = new RectangleF(x + (i * (width + Gap)), y, width, height) };
        }
    }

    private readonly record struct Card(CharacterRosterEntry Hero, string Realm, string Power)
    {
        public RectangleF Bounds { get; init; }
    }
}
