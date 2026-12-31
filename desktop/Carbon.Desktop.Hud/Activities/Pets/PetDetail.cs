// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>
/// Under the stage: name and standing, the trait, the three bars and the buttons. Call or send away is the one that
/// leads; Feed shows what the hand holds and says why it is off; Release is quiet and red only while it asks.
/// </summary>
internal sealed class PetDetail
{
    private readonly IWorldInventoryView _inventory;

    internal PetDetail(IWorldInventoryView inventory) => _inventory = inventory;

    private ItemCellState _held;

    public void Read(in HudWindowFrame f, ItemSlot held)
    {
        RectangleF cell = PetWindowLayout.For(f.ViewportWidth, f.ViewportHeight).FeedCell;
        _held = ItemCellState.Of(_inventory.Items.Rules, in held) with { Hover = !held.IsEmpty && f.Mouse is { } at && cell.Contains(at) };
    }

    public void DrawSkin(
        in HudWindowFrame f, in PetWindowLayout layout, PetView pets, int selected, PetMoments moments, in ThingStageStyle style, bool armed,
        bool pointerDown)
    {
        PetSlotView pet = pets.Slots[selected];
        float experience = pet.ExperienceToNext == 0U ? 1f : (float)pet.Experience / pet.ExperienceToNext;
        UiGauge.Draw(f.SpriteBatch, f.Skin, Bar(layout.Gauge(0)), experience, UiPalette.XpFill);
        UiGauge.Draw(f.SpriteBatch, f.Skin, Bar(layout.Gauge(1)), moments.Fullness(selected, pet.Fullness, f.AnimTime, in style), UiPalette.HungerFill);
        UiGauge.Draw(f.SpriteBatch, f.Skin, Bar(layout.Gauge(2)), pet.Health / 100f, UiPalette.HpFill);

        RectangleF primary = layout.Primary;
        UiButton.Draw(
            f.SpriteBatch, f.Skin, in primary, UiButtonKind.Primary,
            UiButton.Resolve(in primary, f.Mouse, pointerDown));
        RectangleF cell = layout.FeedCell;
        ItemCell.Draw(f.SpriteBatch, f.Skin, in cell, in _held);
        RectangleF feed = layout.Feed;
        UiButton.Draw(f.SpriteBatch, f.Skin, in feed, UiButtonKind.Secondary, this.FeedState(in f, in feed, pointerDown));
        RectangleF release = layout.Release;
        UiButton.Draw(
            f.SpriteBatch, f.Skin, in release, armed ? UiButtonKind.Danger : UiButtonKind.Secondary,
            UiButton.Resolve(in release, f.Mouse, pointerDown));
    }

    public void DrawIcons(in HudWindowFrame f, in PetWindowLayout layout)
    {
        RectangleF cell = layout.FeedCell;
        ItemCell.DrawIcon(f.Geometry, f.Art, in cell, in _held, f.AnimTime, f.Quality);
    }

    public void DrawText(
        in HudWindowFrame f, in PetWindowLayout layout, PetView pets, int selected, PetWords words, PetMoments moments,
        in ThingStageStyle style, bool armed, bool pointerDown)
    {
        RectangleF name = layout.Name;
        StageMoment moment = moments.Look(selected, f.AnimTime, in style);
        float swell = moment.Running && moments.Result == Contracts.Entities.Pets.PetResult.LevelUp ? moment.Scale : 1f;
        float scale = UiMetrics.CaptionScale * swell;
        float standing = f.Font.MeasureString(words.Standing, TextLayoutOptions.Default, scale).Width;
        Text(in f, words.Name, new Vector2(name.X, name.Y), name.Width - standing - 8f, UiPalette.TextPrimary, UiMetrics.TitleScale);
        Text(in f, words.Standing, new Vector2(MathF.Round(name.Right - standing), name.Y + 4f), standing + 1f, UiPalette.TextWarm, scale);

        RectangleF trait = layout.Trait;
        float named = f.Font.MeasureString(words.Trait, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        Text(in f, words.Trait, new Vector2(trait.X, trait.Y), trait.Width, UiPalette.TextWarm, UiMetrics.CaptionScale);
        Text(in f, words.Hint, new Vector2(trait.X + named + 10f, trait.Y), trait.Width - named - 10f, UiPalette.TextMuted, UiMetrics.CaptionScale);
        for (int i = 0; i < PetWindowLayout.Gauges; i++)
        {
            RectangleF gauge = layout.Gauge(i);
            Text(in f, words.Gauges[i], new Vector2(gauge.X, gauge.Y), gauge.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }

        ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, layout.FeedCell, in _held);
        RectangleF primary = layout.Primary;
        Label(in f, GameText.Get(selected == pets.ActiveSlot ? "pets.button.dismiss" : "pets.button.summon"), in primary, UiButton.Resolve(in primary, f.Mouse, pointerDown));
        RectangleF feed = layout.Feed;
        Label(in f, GameText.Get("pets.button.feed"), in feed, this.FeedState(in f, in feed, pointerDown));
        if (_held.Empty)
        {
            RectangleF reason = layout.Reason;
            string why = GameText.Get("pets.feed.empty_hand");
            float width = MathF.Min(reason.Width, f.Font.MeasureString(why, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width);
            Text(in f, why, new Vector2(MathF.Round(reason.Right - width), reason.Y), reason.Width, UiPalette.TextWarm, UiMetrics.CaptionScale);
        }

        RectangleF release = layout.Release;
        Label(in f, GameText.Get(armed ? "pets.button.release_confirm" : "pets.button.release"), in release, UiButton.Resolve(in release, f.Mouse, pointerDown));
    }

    private UiButtonState FeedState(in HudWindowFrame f, in RectangleF feed, bool pointerDown) =>
        UiButton.Resolve(in feed, f.Mouse, pointerDown, !_held.Empty);

    private static RectangleF Bar(RectangleF gauge) => new(gauge.X, gauge.Bottom - UiGauge.Thick, gauge.Width, UiGauge.Thick);

    private static void Label(in HudWindowFrame f, string label, in RectangleF button, UiButtonState state) =>
        UiButton.DrawLabel(f.SpriteBatch, f.Font, label, in button, state, UiMetrics.CaptionScale);

    private static void Text(in HudWindowFrame f, string text, Vector2 at, float width, ColorRgba color, float scale) =>
        UiText.DrawTruncatedOutlinedString(f.SpriteBatch, f.Font, text, at, width, color, UiPalette.TextOutline, scale);
}
