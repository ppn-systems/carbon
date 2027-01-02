// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The name of a land of the underworld as the hero comes into it: letter after letter out of the dark, out of order, a
/// short line under it, and then out like a flame. No plate and no sound.
/// </summary>
internal sealed class DeepArrivalWidget
{
    /// <summary>Seconds until the last letter has come.</summary>
    public const float GatherSeconds = 1.8f;

    /// <summary>Seconds the whole name stands.</summary>
    public const float StandSeconds = 2.4f;

    /// <summary>Seconds in which the letters go out.</summary>
    public const float GoOutSeconds = 1.4f;

    public const float ShowSeconds = GatherSeconds + StandSeconds + GoOutSeconds;

    /// <summary>The lines each land has.</summary>
    public const int Lines = 3;

    internal const float Height = 58f;

    private const float NameScale = 1.75f;
    private const float NameHeight = 36f;
    private const float LetterSeconds = 0.35f;

    // Written out, one row a land in the order of BiomeKind, so that every key is found by name.
    private static readonly string[] s_omens =
    [
        "underworld.glowcap_forest.omen_1", "underworld.glowcap_forest.omen_2", "underworld.glowcap_forest.omen_3",
        "underworld.sunless_shore.omen_1", "underworld.sunless_shore.omen_2", "underworld.sunless_shore.omen_3",
        "underworld.crystal_forest.omen_1", "underworld.crystal_forest.omen_2", "underworld.crystal_forest.omen_3",
        "underworld.sea_of_fire.omen_1", "underworld.sea_of_fire.omen_2", "underworld.sea_of_fire.omen_3",
    ];

    private BiomeKind _land;
    private int _line;
    private int _version = -1;
    private BitmapFont? _font;
    private string _name = string.Empty;
    private string _omen = string.Empty;
    private float[] _lefts = [];
    private int[] _ranks = [];
    private float _nameWidth;
    private float _width;
    private float _age = ShowSeconds;

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = TopCardStack.TopMargin;

    /// <summary>Gets or sets the ReduceFlashes setting: the letters go out together, with no flare.</summary>
    public bool ReduceFlashes { get; set; }

    public bool IsVisible => _age < ShowSeconds;

    /// <summary>Gets the words under the name.</summary>
    internal string Omen => _omen;

    /// <summary>Gets the key of the line <paramref name="line"/> of a land, counted from 0.</summary>
    public static string OmenKey(BiomeKind land, int line) => s_omens[(((int)land - (int)BiomeKind.GlowcapForest) * Lines) + (line % Lines)];

    public TopCard CardOf(BitmapFont font)
    {
        if (!this.IsVisible)
        {
            return default;
        }

        this.Write(font);
        return new TopCard(_width, Height);
    }

    /// <summary>Shows the name of a land with one of its lines.</summary>
    public void Show(BiomeKind land, int line)
    {
        _land = land;
        _line = line;
        _version = -1;
        _age = 0f;
    }

    public void Dismiss() => _age = ShowSeconds;

    /// <summary>Holds the naming of a land at <paramref name="age"/> seconds (screenshot tool only).</summary>
    internal void Hold(BiomeKind land, float age)
    {
        if (_land != land || !this.IsVisible)
        {
            this.Show(land, 0);
        }

        _age = age;
    }

    /// <summary>Advances time; a banner that is covered or waits for room keeps its full time.</summary>
    public void Step(float frameDt, bool covered = false)
    {
        if (this.IsVisible)
        {
            _age = covered ? 0f : _age + MathF.Max(0f, frameDt);
        }
    }

    /// <summary>Gets how much of letter <paramref name="letter"/> shows, 0 to 1.</summary>
    internal float LetterAlpha(int letter)
    {
        int count = _ranks.Length;
        if (count == 0 || !this.IsVisible)
        {
            return 0f;
        }

        // Each letter has a turn of its own to come, and another to go: the order of neither is the order of the word.
        float turn = _ranks[letter] / (float)Math.Max(1, count - 1);
        float come = Math.Clamp((_age - (turn * (GatherSeconds - LetterSeconds))) / LetterSeconds, 0f, 1f);
        float leaving = _age - GatherSeconds - StandSeconds;
        float gone = this.ReduceFlashes
            ? Math.Clamp(leaving / GoOutSeconds, 0f, 1f)
            : Math.Clamp((leaving - ((1f - turn) * (GoOutSeconds - LetterSeconds))) / LetterSeconds, 0f, 1f);
        return come * (1f - gone);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (!this.IsVisible)
        {
            return;
        }

        this.Write(font);
        float x = MathF.Floor((viewportWidth - _nameWidth) * 0.5f);
        float leaving = _age - GatherSeconds - StandSeconds;
        for (int i = 0; i < _name.Length; i++)
        {
            float alpha = this.LetterAlpha(i);
            if (alpha <= 0f || _name[i] == ' ')
            {
                continue;
            }

            // A letter about to go out flares, as a flame does.
            ColorRgba ink = !this.ReduceFlashes && leaving > 0f && alpha < 1f ? UiPalette.EmberLight : UiPalette.TextWarm;
            spriteBatch.DrawOutlinedString(
                font, _name.AsSpan(i, 1), new Vector2(x + _lefts[i], this.Top), ink.WithAlphaFactor(alpha),
                UiPalette.TextOutline.WithAlphaFactor(alpha), NameScale);
        }

        float said = Math.Clamp((_age - GatherSeconds) / LetterSeconds, 0f, 1f) * (1f - Math.Clamp(leaving / (GoOutSeconds * 0.6f), 0f, 1f));
        if (said > 0f)
        {
            UiText.DrawCenteredText(
                spriteBatch, font, _omen, new RectangleF((viewportWidth - _width) * 0.5f, this.Top + NameHeight, _width, Height - NameHeight),
                UiPalette.TextMuted.WithAlphaFactor(said), UiPalette.TextOutline.WithAlphaFactor(said), UiMetrics.BodyScale);
        }
    }

    // The words are read once per showing, language and font.
    private void Write(BitmapFont font)
    {
        if (ReferenceEquals(_font, font) && _version == GameText.Current.Version)
        {
            return;
        }

        _font = font;
        _version = GameText.Current.Version;
        _name = GameText.Get(GameText.BiomeKey(_land));
        _omen = GameText.Get(OmenKey(_land, _line));
        _lefts = new float[_name.Length];
        _ranks = new int[_name.Length];
        for (int i = 0; i < _name.Length; i++)
        {
            _lefts[i] = i == 0 ? 0f : font.MeasureString(_name.AsSpan(0, i), TextLayoutOptions.Default, NameScale).Width;

            // A letter's rank among the letters by a value of its own place: a fixed shuffle.
            for (int j = 0; j < _name.Length; j++)
            {
                if (Shuffled(j) < Shuffled(i))
                {
                    _ranks[i]++;
                }
            }
        }

        _nameWidth = MathF.Ceiling(font.MeasureString(_name, TextLayoutOptions.Default, NameScale).Width);
        _width = MathF.Max(_nameWidth, MathF.Ceiling(font.MeasureString(_omen, TextLayoutOptions.Default, UiMetrics.BodyScale).Width));
    }

    private static uint Shuffled(int letter) => unchecked(((uint)letter + 7u) * 0x9E3779B1u);
}
