// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Interface;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// Draws the shown reveal: light and pictures in one geometry pass, then the button and the words. It changes nothing of
/// the show and allocates nothing once the names are read.
/// </summary>
internal sealed class RevealPainter
{
    private const float SourceSide = 196f;
    private const float PictureShare = 0.68f;
    private const float PlaceShare = 0.52f;
    private const float SwellSeconds = 0.24f;
    private const float TitleScale = 2f;
    private const float NameScale = 1f;

    private static readonly ColorRgba s_card = new(16, 20, 32, 240);
    private static readonly ColorRgba s_cardLight = new(46, 54, 78, 240);
    private static readonly ColorRgba s_rim = new(210, 190, 140, 110);
    private static readonly ColorRgba s_streak = new(255, 246, 222, 60);

    private readonly CachedTwoLineText[] _names = new CachedTwoLineText[RevealContent.MostPrizes];
    private readonly string[] _texts = new string[RevealContent.MostPrizes];
    private RevealContent? _read;
    private int _language = -1;

    public RevealPainter()
    {
        for (int i = 0; i < _names.Length; i++)
        {
            _names[i] = new CachedTwoLineText();
        }
    }

    /// <summary>Draws <paramref name="show"/> over what is on the canvas.</summary>
    /// <param name="f">The frame.</param>
    /// <param name="show">The open show.</param>
    /// <param name="nameOf">An item's name in the player's language.</param>
    /// <param name="reduceFlashes">Whether the burst's flash is dimmed.</param>
    public void Draw(in WindowFrame f, RevealShow show, Func<ushort, string> nameOf, bool reduceFlashes)
    {
        ArgumentNullException.ThrowIfNull(show);
        ArgumentNullException.ThrowIfNull(nameOf);
        if (show.Content is not { } content)
        {
            return;
        }

        this.ReadNames(content, nameOf);
        RevealTimeline timeline = show.Timeline;
        RevealLayout layout = new(f.ViewportWidth, f.ViewportHeight, timeline.Count);
        float opacity = show.Opacity;
        float time = show.Elapsed;

        f.Geometry.Begin(f.ScreenProj);
        RevealLightPainter.Backdrop(f.Geometry, in layout, opacity);
        this.DrawSource(in f, in layout, content, in timeline, time, opacity);
        this.DrawThings(in f, in layout, show, content, opacity);
        this.DrawFlourishes(in f, in layout, content, opacity);
        RevealLightPainter.Burst(f.Geometry, layout.Center, timeline.Still ? -1f : time - RevealTimeline.BurstAt, opacity, reduceFlashes);
        f.Geometry.End();

        bool shown = !show.IsRolling;
        bool again = shown && content.Repeat is { CanRepeat: true };
        RectangleF button = layout.Button;
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiButtonState state = UiButtonState.Normal;
        if (again)
        {
            state = UiButton.Resolve(in button, f.Mouse, false);
            UiButton.Draw(f.SpriteBatch, f.Skin, in button, UiButtonKind.Primary, state);
        }

        this.DrawWords(in f, in layout, content, in timeline, time, opacity);
        if (again)
        {
            UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("reveal.next"), in button, state);
        }

        Centered(in f, f.Font, GameText.Get(shown ? "reveal.close" : "reveal.skip"), layout.Center.X,
            again ? layout.HintY : layout.Button.Y + 10f, Fade(UiPalette.TextMuted, opacity), UiMetrics.BodyScale);
        f.SpriteBatch.End();
    }

    private void ReadNames(RevealContent content, Func<ushort, string> nameOf)
    {
        if (ReferenceEquals(content, _read) && _language == GameText.Current.Version)
        {
            return;
        }

        _read = content;
        _language = GameText.Current.Version;
        for (int i = 0; i < content.Prizes.Length; i++)
        {
            _texts[i] = nameOf(content.Prizes[i].ItemId);
        }
    }

    // The picture that is opened: it comes up, shakes harder and harder, then swells and is gone in the burst.
    private void DrawSource(
        in WindowFrame f, in RevealLayout layout, RevealContent content, in RevealTimeline timeline, float time, float opacity)
    {
        const float Gone = 0.12f;
        if (timeline.Still || time >= RevealTimeline.BurstAt + Gone
            || f.Art is null || !f.Art.TryGetItem(content.Source, out CompiledItemVectorArt? art))
        {
            return;
        }

        timeline.Shake(time, out float aside, out float swell, out float leak);
        float come = UiMotion.EaseOutBack(time / RevealTimeline.AppearSeconds, 2.2f);
        float burst = Math.Clamp((time - RevealTimeline.BurstAt) / Gone, 0f, 1f);
        Vector2 center = layout.Center + new Vector2(aside, (1f - MathF.Min(1f, time / RevealTimeline.AppearSeconds)) * 36f);
        if (burst <= 0f)
        {
            RevealLightPainter.Leak(f.Geometry, layout.Center, leak, time, opacity);
        }

        float size = SourceSide * (0.4f + (0.6f * come)) * (1f + swell + (0.9f * burst));
        InterfaceArt.Gear(f.Geometry, art, center, size, 0, default, f.AnimTime, f.Quality, (byte)(255f * opacity * (1f - burst)));
    }

    private void DrawThings(in WindowFrame f, in RevealLayout layout, RevealShow show, RevealContent content, float opacity)
    {
        RevealTimeline timeline = show.Timeline;
        float time = show.Elapsed;
        float come = timeline.Still
            ? timeline.Light(0, time)
            : Math.Clamp((time - RevealTimeline.BurstAt - 0.02f) / 0.2f, 0f, 1f);
        if (come <= 0f)
        {
            return;
        }

        float seen = opacity * come;
        for (int reel = 0; reel < timeline.Count; reel++)
        {
            RectangleF card = layout.Card(reel);
            RevealLightPainter.Behind(
                f.Geometry, Middle(card), card.Width, content.RarityAt(reel), timeline.Light(reel, time), f.AnimTime, opacity);
        }

        for (int reel = 0; reel < timeline.Count; reel++)
        {
            this.DrawReel(in f, layout.Card(reel), show, content, reel, come, seen);
        }

        for (int reel = 0; reel < timeline.Count; reel++)
        {
            RectangleF card = layout.Card(reel);
            RevealLightPainter.Sparks(
                f.Geometry, Middle(card), card.Width, content.RarityAt(reel), timeline.Light(reel, time), f.AnimTime, opacity);
        }
    }

    private void DrawReel(
        in WindowFrame f, RectangleF card, RevealShow show, RevealContent content, int reel, float come, float seen)
    {
        RevealTimeline timeline = show.Timeline;
        float time = show.Elapsed;
        bool standing = time >= timeline.StopAt(reel);
        byte rarity = content.RarityAt(reel);
        GeometryBatch batch = f.Geometry;

        // The card drops into its place, and jumps a little when its reel stands.
        float landed = standing && !timeline.Still ? Math.Clamp((time - timeline.StopAt(reel)) / SwellSeconds, 0f, 1f) : 0f;
        float jump = landed > 0f ? MathF.Sin(landed * MathF.PI) * 0.06f : 0f;
        float grow = (card.Width * jump) + ((1f - UiMotion.EaseOutCubic(come)) * -card.Width * 0.2f);
        RectangleF box = new(card.X - (grow * 0.5f), card.Y - (grow * 0.5f), card.Width + grow, card.Height + grow);
        DrawCard(batch, in box, standing ? rarity : (byte)0, standing ? timeline.Light(reel, time) : 0f, seen);

        int length = timeline.ReelLength(reel);
        float position = timeline.ReelPosition(reel, time);
        Vector2 middle = Middle(box);
        float size = card.Width * PictureShare * (1f + jump);
        if (standing)
        {
            Picture(in f, content.Prizes[reel].ItemId, middle, size, seen);
            return;
        }

        int first = (int)MathF.Floor(position);
        float speed = position - timeline.ReelPosition(reel, MathF.Max(0f, time - (1f / 60f)));
        for (int place = first - 1; place <= first + 2; place++)
        {
            // Pictures come from above: a later place stands higher until its turn.
            float away = place - position;
            float near = 1f - (MathF.Abs(away) * 0.92f);
            if (place < 0 || near <= 0.02f)
            {
                continue;
            }

            ushort item = RevealReel.ItemAt(content, reel, place, length, show.Shown);
            Vector2 at = new(middle.X, middle.Y - (away * card.Width * PlaceShare));
            Picture(in f, item, at, size * (0.62f + (0.38f * near)), seen * MathF.Min(1f, near * 1.5f));
        }

        // Streaks while it is fast.
        float blur = Math.Clamp((speed - 0.15f) * 2.2f, 0f, 1f);
        if (blur > 0f)
        {
            ColorRgba streak = s_streak.WithAlpha((byte)(s_streak.A * blur * seen));
            for (int i = 0; i < 3; i++)
            {
                float x = box.X + (box.Width * (0.22f + (0.28f * i)));
                float y = box.Y + 8f + (((time * 310f) + (i * 37f)) % (box.Height * 0.4f));
                batch.FillRectangle(new RectangleF(x, y, 2f, box.Height * 0.38f), streak);
            }
        }
    }

    private static void DrawCard(GeometryBatch batch, in RectangleF box, byte rarity, float light, float seen)
    {
        const float Cut = 5f;
        ColorRgba tint = RevealLightPainter.Tint(rarity);
        bool rare = rarity > (byte)ItemRarity.Common;
        ColorRgba rim = rare ? tint.WithAlpha((byte)(255f * seen)) : s_rim.WithAlpha((byte)(s_rim.A * seen));
        ColorRgba top = s_card.WithAlpha((byte)(s_card.A * seen));
        ColorRgba foot = s_cardLight.WithAlpha((byte)(s_cardLight.A * seen));

        // A rim with cut corners, then the face inside it, lighter towards the floor.
        Chamfer(batch, in box, Cut, rim, rim);
        RectangleF face = new(box.X + 2f, box.Y + 2f, box.Width - 4f, box.Height - 4f);
        Chamfer(batch, in face, Cut - 1f, top, foot);
        if (rare && light > 0f)
        {
            ColorRgba glow = tint.WithAlpha((byte)(90f * light * seen));
            ColorRgba none = tint.WithAlpha(0);
            float high = face.Height * 0.55f;
            Vector2 a = new(face.X + Cut, face.Bottom - high);
            Vector2 b = new(face.Right - Cut, face.Bottom - high);
            Vector2 c = new(face.Right - Cut, face.Bottom);
            Vector2 d = new(face.X + Cut, face.Bottom);
            batch.FillTriangle(a, b, c, none, none, glow);
            batch.FillTriangle(a, c, d, none, glow, glow);
            batch.FillRectangle(new RectangleF(face.X + Cut, face.Bottom - 4f, face.Width - (Cut * 2f), 3f), tint.WithAlpha((byte)(255f * light * seen)));
        }
    }

    // A rectangle with its corners cut, shaded from top to foot.
    private static void Chamfer(GeometryBatch batch, in RectangleF r, float cut, ColorRgba top, ColorRgba foot)
    {
        ColorRgba high = Mix(top, foot, cut / r.Height);
        ColorRgba low = Mix(top, foot, 1f - (cut / r.Height));
        Vector2 a = new(r.X + cut, r.Y);
        Vector2 b = new(r.Right - cut, r.Y);
        Vector2 c = new(r.Right, r.Y + cut);
        Vector2 d = new(r.Right, r.Bottom - cut);
        Vector2 e = new(r.Right - cut, r.Bottom);
        Vector2 g = new(r.X + cut, r.Bottom);
        Vector2 h = new(r.X, r.Bottom - cut);
        Vector2 i = new(r.X, r.Y + cut);
        batch.FillTriangle(a, b, c, top, top, high);
        batch.FillTriangle(a, c, i, top, high, high);
        batch.FillTriangle(i, c, d, high, high, low);
        batch.FillTriangle(i, d, h, high, low, low);
        batch.FillTriangle(h, d, e, low, low, foot);
        batch.FillTriangle(h, e, g, low, foot, foot);
    }

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) =>
        new((byte)(a.R + ((b.R - a.R) * t)), (byte)(a.G + ((b.G - a.G) * t)), (byte)(a.B + ((b.B - a.B) * t)), (byte)(a.A + ((b.A - a.A) * t)));

    private static void Picture(in WindowFrame f, ushort item, Vector2 center, float size, float seen)
    {
        if (f.Art is not null && f.Art.TryGetItem(item, out CompiledItemVectorArt? art))
        {
            InterfaceArt.Gear(f.Geometry, art, center, size, 0, default, f.AnimTime, f.Quality, (byte)Math.Clamp(255f * seen, 0f, 255f));
        }
    }

    // A gold diamond and a fading rule on each side of the title.
    private void DrawFlourishes(in WindowFrame f, in RevealLayout layout, RevealContent content, float opacity)
    {
        float half = f.Fonts.Display.MeasureString(content.Title, TextLayoutOptions.Default, TitleScale).Width * 0.5f;
        float y = layout.TitleY + (f.Fonts.Display.LineHeight * TitleScale * 0.5f);
        RevealLightPainter.Flourish(f.Geometry, new Vector2(layout.Center.X - half - 20f, y), -1f, opacity);
        RevealLightPainter.Flourish(f.Geometry, new Vector2(layout.Center.X + half + 20f, y), 1f, opacity);
    }

    // The title over the row, and under each thing its name and number once its reel stands.
    private void DrawWords(
        in WindowFrame f, in RevealLayout layout, RevealContent content, in RevealTimeline timeline, float time, float opacity)
    {
        Centered(in f, f.Fonts.Display, content.Title, layout.Center.X, layout.TitleY, Fade(UiPalette.GoldText, opacity), TitleScale);
        Span<char> number = stackalloc char[NumberText.MaxLength + 1];
        for (int reel = 0; reel < timeline.Count; reel++)
        {
            float light = timeline.Light(reel, time);
            if (light <= 0f)
            {
                continue;
            }

            float seen = opacity * MathF.Min(1f, light * 2f);
            RectangleF card = layout.Card(reel);
            float middle = card.X + (card.Width * 0.5f);
            float rise = (1f - UiMotion.EaseOutCubic(light)) * 8f;
            ColorRgba color = Fade(ItemRarityColors.GetTitle((ItemRarity)content.RarityAt(reel)), seen);
            CachedTwoLineText name = _names[reel];
            name.Fit(f.Font, _texts[reel], layout.Pitch - 10f, NameScale, keepCompany: true);
            float y = layout.NameY + rise;
            Centered(in f, f.Font, name.First, middle, y, color, NameScale);
            if (name.Lines > 1)
            {
                y += 20f;
                Centered(in f, f.Font, name.Second, middle, y, color, NameScale);
            }

            number[0] = 'x';
            int digits = GameText.Numbers.Quantity(content.Prizes[reel].Count, number[1..]);
            Centered(in f, f.Font, number[..(digits + 1)], middle, y + 26f, Fade(UiPalette.TextWarm, seen), UiMetrics.TitleScale);
        }
    }

    private static void Centered(
        in WindowFrame f, BitmapFont font, ReadOnlySpan<char> text, float middle, float y, ColorRgba color, float scale)
    {
        float width = font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        f.SpriteBatch.DrawOutlinedString(
            font, text, new Vector2(MathF.Floor(middle - (width * 0.5f)), MathF.Floor(y)), color, UiPalette.TextOutline.WithAlpha(color.A), scale);
    }

    private static ColorRgba Fade(ColorRgba color, float opacity) => color.WithAlpha((byte)Math.Clamp(color.A * opacity, 0f, 255f));

    private static Vector2 Middle(in RectangleF r) => new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));
}
