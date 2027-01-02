// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The name of a land of the underworld as the hero comes into it: letter after letter out of the dark, out of order, a
/// short line under it, and then out like a flame. Pale letters that stand not quite level and not equally bright, in the
/// upper third over a smear of dark. No plate and no sound.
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

    // The smear behind the words: rows of cells, ragged at both ends.
    private const float SmearCell = 8f;
    private const int SmearRows = 10;
    private const float SmearBleed = 40f;

    // Bone, not brass; three flat brightnesses, as if one small flame lit the row.
    private static readonly ColorRgba s_bone = new(214, 208, 190, 255);
    private static readonly ColorRgba s_smear = new(7, 8, 22, 255);
    private static readonly float[] s_light = [1f, 0.86f, 0.72f];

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

    /// <summary>Gets how far letter <paramref name="letter"/> stands above or below the line, in layout units.</summary>
    internal static float Level(int letter) => (int)((Shuffled(letter) >> 11) % 5u) - 2;

    /// <summary>Gets how bright letter <paramref name="letter"/> is lit, as a share of the bone.</summary>
    internal static float Light(int letter) => s_light[(Shuffled(letter) >> 19) % (uint)s_light.Length];

    /// <summary>Gets the room the words and their smear take; empty while none shows.</summary>
    internal RectangleF Room(BitmapFont font, int viewportWidth)
    {
        if (!this.IsVisible)
        {
            return default;
        }

        this.Write(font);
        float half = (_width * 0.5f) + SmearBleed;
        return new RectangleF((viewportWidth * 0.5f) - half, this.Top - SmearCell, half * 2f, SmearRows * SmearCell);
    }

    /// <summary>Draws the smear of dark the words lie on; it comes and goes with them.</summary>
    public void DrawSmear(GeometryBatch batch, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!this.IsVisible)
        {
            return;
        }

        this.Write(font);
        float leaving = _age - GatherSeconds - StandSeconds;
        float here = Math.Clamp(_age / GatherSeconds, 0f, 1f) * (1f - Math.Clamp(leaving / GoOutSeconds, 0f, 1f));
        float half = (_width * 0.5f) + SmearBleed;
        float middle = viewportWidth * 0.5f;
        for (int row = 0; row < SmearRows; row++)
        {
            // Widest in the middle rows, and each end of each row stops where it stops.
            float reach = half * (row is 0 or SmearRows - 1 ? 0.55f : row is 1 or SmearRows - 2 ? 0.8f : 1f);
            float left = MathF.Floor((middle - reach + (Shuffled(row) % 5u * SmearCell)) / SmearCell) * SmearCell;
            float right = MathF.Floor((middle + reach - (Shuffled(row + 31) % 5u * SmearCell)) / SmearCell) * SmearCell;
            float y = this.Top - SmearCell + (row * SmearCell);
            bool rim = row is 0 or SmearRows - 1;
            batch.FillRectangle(new RectangleF(left, y, right - left, SmearCell), s_smear.WithAlphaFactor(here * (rim ? 0.4f : 0.62f)));
        }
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
            float light = Light(i);
            ColorRgba ink = !this.ReduceFlashes && leaving > 0f && alpha < 1f
                ? UiPalette.EmberLight
                : new ColorRgba((byte)(s_bone.R * light), (byte)(s_bone.G * light), (byte)(s_bone.B * light), 255);
            spriteBatch.DrawOutlinedString(
                font, _name.AsSpan(i, 1), new Vector2(x + _lefts[i], this.Top + Level(i)), ink.WithAlphaFactor(alpha),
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
