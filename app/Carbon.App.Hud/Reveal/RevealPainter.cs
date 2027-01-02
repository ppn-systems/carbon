// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.ItemCells.Stage;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.Ui.Skin.Panels;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Interface;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// Draws the shown reveal as a window of the game: the shared frame, a stage where the picture bursts and where one thing
/// at a time rolls and stands, a row of item cells that fill as the things fly down into them, and the buttons. A cell
/// shows nothing of its thing before it has stood on the stage. It changes nothing of the show and allocates nothing once
/// the names are read.
/// </summary>
internal sealed class RevealPainter(ItemCardPopup card)
{
    private const float SourceSide = 160f;
    private const float ThingSide = 128f;
    private const float ReelSpacing = 170f;
    private const float ReelShown = 1.6f;
    private const float FlyArc = 44f;
    private const float PopSeconds = 0.22f;
    private const float OpenSeconds = 0.18f;
    private const float VeilSeconds = 0.14f;

    private readonly string[] _names = new string[RevealContent.MostPrizes];
    private readonly string[] _counts = new string[RevealContent.MostPrizes];
    private RevealContent? _read;
    private int _language = -1;

    /// <summary>Draws <paramref name="show"/> over what is on the canvas.</summary>
    /// <param name="f">The frame.</param>
    /// <param name="show">The open show.</param>
    /// <param name="nameOf">An item's name in the player's language.</param>
    /// <param name="focus">The button the keyboard is on, or -1.</param>
    public void Draw(in WindowFrame f, RevealShow show, Func<ushort, string> nameOf, int focus)
    {
        ArgumentNullException.ThrowIfNull(show);
        ArgumentNullException.ThrowIfNull(nameOf);
        if (show.Content is not { } content)
        {
            card.Hide();
            return;
        }

        this.ReadNames(content, nameOf);
        RevealTimeline timeline = show.Timeline;
        RevealLayout layout = new(f.ViewportWidth, f.ViewportHeight, timeline.Count);
        float time = show.Elapsed;

        // The window comes and goes as every window does: it rises, and a veil of its own colour fades off it.
        float come = show.Rose ? Math.Clamp(time / OpenSeconds, 0f, 1f) : 1f;
        float rise = timeline.Still ? 0f : 16f * (1f - UiMotion.EaseOutBack(come));
        float gone = show.IsLeaving ? 1f - show.Opacity : 0f;
        float sink = timeline.Still ? 0f : 10f * UiMotion.EaseInCubic(gone);
        float veil = MathF.Max(show.Rose ? MathF.Max(0f, 1f - (time / VeilSeconds)) : 0f, gone);
        float fade = MathF.Min(UiMotion.EaseOutCubic(come), 1f - UiMotion.EaseInCubic(gone));

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawScrim(f.Geometry, f.ViewportWidth, f.ViewportHeight, fade);
        f.Geometry.End();

        float offset = MathF.Round((rise + sink) * f.Skin.PixelScale) / f.Skin.PixelScale;
        Matrix4x4 projection = Matrix4x4.CreateTranslation(0f, offset, 0f) * f.ScreenProj;
        WindowFrame panel = f with { ScreenProj = projection };

        bool again = !show.IsRolling && content.Repeat is { CanRepeat: true };
        int standing = timeline.OnStage(time) is var at && at >= 0 && time >= timeline.StopAt(at) ? at : -1;
        int hovered = Hovered(in panel, in layout, show);

        this.DrawSkin(in panel, in layout, show, content, again, hovered);
        this.DrawGeometry(in panel, in layout, show, content);
        if (focus >= 0 && !show.IsLeaving)
        {
            DrawFocusRing(in panel, focus == 1 ? layout.Again : layout.Main(again));
        }
        this.DrawText(in panel, in layout, show, content, again, standing);

        if (veil > 0f)
        {
            RectangleF window = layout.Window;
            f.Geometry.Begin(projection);
            f.Geometry.FillRectangle(in window, UiPalette.GlassWindow with { A = (byte)MathF.Round(255f * Math.Min(1f, veil)) });
            f.Geometry.End();
        }

        if (hovered >= 0 && !show.IsLeaving)
        {
            RectangleF anchor = layout.Cell(hovered);
            card.RenderUnowned(in panel, content.Prizes[hovered].ItemId, content.Prizes[hovered].Count, in anchor);
        }
        else
        {
            card.Hide();
        }
    }

    // The ember ring just outside the button the keyboard is on, as around any control.
    private static void DrawFocusRing(in WindowFrame f, RectangleF button)
    {
        const float Thickness = 2f;
        f.Geometry.Begin(f.ScreenProj);
        f.Geometry.DrawRectangle(
            new RectangleF(button.X - Thickness, button.Y - Thickness, button.Width + (Thickness * 2f), button.Height + (Thickness * 2f)),
            UiPalette.Ember, Thickness);
        f.Geometry.End();
    }

    private static int Hovered(in WindowFrame f, in RevealLayout layout, RevealShow show)
    {
        if (f.Mouse is not { } point)
        {
            return -1;
        }

        for (int reel = 0; reel < show.Timeline.Count; reel++)
        {
            if (show.Elapsed >= show.Timeline.LandAt(reel) && layout.Cell(reel).Contains(point))
            {
                return reel;
            }
        }

        return -1;
    }

    // A thing's cell once it is in it.
    private static ItemCellState State(RevealContent content, int reel)
    {
        byte rarity = content.RarityAt(reel);
        return new ItemCellState
        {
            ItemId = content.Prizes[reel].ItemId,
            Amount = content.Prizes[reel].Count,
            Rarity = rarity == (byte)ItemRarity.Common ? default : ItemRarityColors.GetBorder((ItemRarity)rarity),
        };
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
            _names[i] = nameOf(content.Prizes[i].ItemId);
            _counts[i] = "x" + NumberText.Ungrouped(content.Prizes[i].Count);
        }
    }

    private void DrawSkin(
        in WindowFrame f, in RevealLayout layout, RevealShow show, RevealContent content, bool again, int hovered)
    {
        RectangleF window = layout.Window;
        RectangleF close = UiWindowFrame.CloseRect(in window);
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in window, UiButton.Resolve(in close, f.Mouse, false));
        ThingStage.DrawWell(f.SpriteBatch, f.Skin, layout.Stage);
        for (int reel = 0; reel < show.Timeline.Count; reel++)
        {
            RectangleF cell = layout.Cell(reel);
            ItemCellState state = show.Elapsed >= show.Timeline.LandAt(reel) ? State(content, reel) : new ItemCellState { Empty = true };
            ItemCell.Draw(f.SpriteBatch, f.Skin, in cell, state with { Hover = reel == hovered });
        }

        RectangleF main = layout.Main(again);
        UiButton.Draw(f.SpriteBatch, f.Skin, in main, UiButtonKind.Secondary, UiButton.Resolve(in main, f.Mouse, false));
        if (again)
        {
            RectangleF next = layout.Again;
            UiButton.Draw(f.SpriteBatch, f.Skin, in next, UiButtonKind.Primary, UiButton.Resolve(in next, f.Mouse, false));
        }

        f.SpriteBatch.End();
    }

    private void DrawGeometry(in WindowFrame f, in RevealLayout layout, RevealShow show, RevealContent content)
    {
        RevealTimeline timeline = show.Timeline;
        float time = show.Elapsed;
        RectangleF window = layout.Window;
        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in window);
        float dim = timeline.Dim(time);
        if (dim > 0f)
        {
            RectangleF stage = layout.Stage;
            f.Geometry.FillRectangle(in stage, UiPalette.TextOutline.WithAlphaFactor(0.55f * dim));
        }

        int on = timeline.OnStage(time);
        if (on >= 0)
        {
            if (time < timeline.StopAt(on))
            {
                DrawStageReel(in f, in layout, show, content, on);
            }
            else
            {
                DrawThing(in f, in layout, content, in timeline, on, time);
            }
        }

        if (!timeline.Still)
        {
            this.DrawSource(in f, in layout, content, in timeline, time);
        }

        for (int reel = 0; reel < timeline.Count; reel++)
        {
            DrawCell(in f, layout.Cell(reel), content, in timeline, reel, time);
        }

        // The one before is on its way down while the next already rolls.
        if (!timeline.Still && on > 0 && time < timeline.LandAt(on - 1))
        {
            DrawFlight(in f, in layout, content, in timeline, on - 1, time);
        }

        f.Geometry.End();
    }

    // The picture that is opened: it comes up, shakes harder and harder as its light leaks, then breaks into its cells.
    private void DrawSource(
        in WindowFrame f, in RevealLayout layout, RevealContent content, in RevealTimeline timeline, float time)
    {
        if (f.Art is null || !f.Art.TryGetItem(content.Source, out CompiledItemVectorArt? art))
        {
            return;
        }

        RectangleF stage = layout.Stage;
        bool burst = time >= RevealTimeline.BurstAt;
        timeline.Shake(MathF.Min(time, RevealTimeline.BurstAt - 0.001f), out float aside, out float swell, out float leak);
        float come = UiMotion.EaseOutBack(time / RevealTimeline.AppearSeconds);
        float size = SourceSide * (0.5f + (0.5f * MathF.Min(come, burst ? 1f : come))) * (1f + swell);
        if (burst)
        {
            RevealLightPainter.Shatter(f.Geometry, in stage, layout.SourceCenter, art, size, time - RevealTimeline.BurstAt);
            return;
        }

        ThingStage.DrawLight(
            f.Geometry, in stage, layout.SourceCenter, size, UiPalette.TextWarm, leak, f.Quality, strength: leak, shadowShare: 0.5f);
        InterfaceArt.Gear(f.Geometry, art, layout.SourceCenter + new Vector2(aside, 0f), size, 0, default, f.AnimTime, f.Quality);
    }

    private static void DrawThing(
        in WindowFrame f, in RevealLayout layout, RevealContent content, in RevealTimeline timeline, int reel, float time)
    {
        if (f.Art is null || !f.Art.TryGetItem(content.Prizes[reel].ItemId, out CompiledItemVectorArt? art))
        {
            return;
        }

        byte rarity = content.RarityAt(reel);
        ColorRgba tint = ItemRarityColors.GetBorder((ItemRarity)rarity);
        float light = timeline.Light(reel, time);
        float age = time - timeline.StopAt(reel);
        RectangleF stage = layout.Stage;
        Vector2 center = layout.ThingCenter;
        bool common = rarity == (byte)ItemRarity.Common;
        float flare = timeline.Still ? 0f : 1f - Math.Clamp(age / (PopSeconds * 3f), 0f, 1f);
        ThingStage.DrawLight(
            f.Geometry, in stage, center, ThingSide, tint, flare, f.Quality, strength: common ? 0f : light * 2f, shadowShare: 0.5f);
        RevealLightPainter.Around(f.Geometry, in stage, center, rarity, tint, light, timeline.Still ? 0f : time);

        float pop = timeline.Still ? 1f : 1f + (0.18f * (1f - UiMotion.EaseOutBack(Math.Clamp(age / PopSeconds, 0f, 1f))));
        byte alpha = (byte)(255f * (timeline.Still ? light : 1f));
        InterfaceArt.Gear(f.Geometry, art, center, ThingSide * pop, 0, default, f.AnimTime, f.Quality, alpha);
        if (!timeline.Still)
        {
            RevealLightPainter.Fall(f.Geometry, in stage, center, rarity, tint, age);
        }
    }

    // The reel on the stage: pictures come from the right and pass through the middle, large there and faint beside it.
    private static void DrawStageReel(in WindowFrame f, in RevealLayout layout, RevealShow show, RevealContent content, int reel)
    {
        if (f.Art is null)
        {
            return;
        }

        RevealTimeline timeline = show.Timeline;
        float time = show.Elapsed;
        RectangleF stage = layout.Stage;
        Vector2 center = layout.ThingCenter;
        float forewarning = reel == timeline.Count - 1 ? timeline.Forewarning(time) : 0f;
        byte rarity = content.RarityAt(reel);
        if (forewarning > 0f && rarity != (byte)ItemRarity.Common)
        {
            ThingStage.DrawLight(
                f.Geometry, in stage, center, ThingSide, ItemRarityColors.GetBorder((ItemRarity)rarity), 0f, f.Quality,
                strength: forewarning, shadowShare: 0.5f);
        }

        // The thing before is still leaving the middle: this reel comes up as it goes.
        float up = reel == 0 ? 1f : Math.Clamp((time - timeline.RollFrom(reel)) / RevealTimeline.FlySeconds, 0f, 1f);
        float position = timeline.ReelPosition(reel, time);
        int first = Math.Max(0, (int)MathF.Floor(position - ReelShown));
        int length = timeline.ReelLength(reel);
        for (int place = first; place <= position + ReelShown; place++)
        {
            float away = place - position;
            if (MathF.Abs(away) > ReelShown
                || !f.Art.TryGetItem(RevealReel.ItemAt(content, reel, place, length, show.Shown), out CompiledItemVectorArt? art))
            {
                continue;
            }

            float aside = MathF.Min(1f, MathF.Abs(away));
            InterfaceArt.Gear(
                f.Geometry, art, center + new Vector2(MathF.Round(away * ReelSpacing), 0f), ThingSide * (1f - (0.45f * aside)), 0,
                default, f.AnimTime, f.Quality, (byte)(255f * (1f - (0.72f * aside)) * up * up));
        }
    }

    private static void DrawCell(
        in WindowFrame f, RectangleF cell, RevealContent content, in RevealTimeline timeline, int reel, float time)
    {
        float age = time - timeline.LandAt(reel);
        if (age < 0f)
        {
            return;
        }

        float jump = timeline.Still ? 0f : MathF.Sin(Math.Clamp(age / PopSeconds, 0f, 1f) * MathF.PI) * 0.16f;
        ItemCell.DrawIcon(f.Geometry, f.Art, in cell, State(content, reel), f.AnimTime, f.Quality, 1f + jump);
    }

    // A short arc from the middle of the stage into the cell, growing smaller.
    private static void DrawFlight(
        in WindowFrame f, in RevealLayout layout, RevealContent content, in RevealTimeline timeline, int reel, float time)
    {
        if (f.Art is null || !f.Art.TryGetItem(content.Prizes[reel].ItemId, out CompiledItemVectorArt? art))
        {
            return;
        }

        float t = Math.Clamp((time - (timeline.LandAt(reel) - RevealTimeline.FlySeconds)) / RevealTimeline.FlySeconds, 0f, 1f);
        RectangleF cell = layout.Cell(reel);
        Vector2 to = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));
        // Off the middle at once, so the reel behind it is clear, and down into the cell at the end.
        float gone = UiMotion.EaseOutCubic(t);
        Vector2 at = new(float.Lerp(layout.ThingCenter.X, to.X, gone), float.Lerp(layout.ThingCenter.Y, to.Y, t));
        at.Y -= MathF.Sin(t * MathF.PI) * FlyArc;
        InterfaceArt.Gear(f.Geometry, art, at, float.Lerp(ThingSide, ItemCell.Large * 0.7f, gone), 0, default, f.AnimTime, f.Quality);
    }

    private void DrawText(
        in WindowFrame f, in RevealLayout layout, RevealShow show, RevealContent content, bool again, int standing)
    {
        RectangleF window = layout.Window;
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, content.Title, window.X + UiMetrics.WindowInset, window.Y, window.Width - 72f);

        if (standing >= 0)
        {
            RectangleF stage = layout.Stage;
            float seen = MathF.Min(1f, show.Timeline.Light(standing, show.Elapsed) * 3f);
            RectangleF name = new(stage.X, stage.Bottom - 70f, stage.Width, 28f);
            UiText.DrawCenteredTruncatedText(
                f.SpriteBatch, f.Font, _names[standing], in name, stage.Width - 24f,
                ItemRarityColors.GetTitle((ItemRarity)content.RarityAt(standing)).WithAlphaFactor(seen),
                UiPalette.TextOutline.WithAlphaFactor(seen), UiMetrics.TitleScale);
            RectangleF count = new(stage.X, stage.Bottom - 40f, stage.Width, 24f);
            UiText.DrawCenteredText(
                f.SpriteBatch, f.Font, _counts[standing], in count, UiPalette.TextWarm.WithAlphaFactor(seen),
                UiPalette.TextOutline.WithAlphaFactor(seen), UiMetrics.BodyScale);
        }

        for (int reel = 0; reel < show.Timeline.Count; reel++)
        {
            if (show.Elapsed >= show.Timeline.LandAt(reel))
            {
                RectangleF cell = layout.Cell(reel);
                ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in cell, State(content, reel));
            }
        }

        RectangleF main = layout.Main(again);
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(show.IsRolling ? "reveal.skip" : "reveal.close"), in main,
            UiButton.Resolve(in main, f.Mouse, false));
        if (again)
        {
            RectangleF next = layout.Again;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("reveal.next"), in next, UiButton.Resolve(in next, f.Mouse, false));
        }

        f.SpriteBatch.End();
    }
}
