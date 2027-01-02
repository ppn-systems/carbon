// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Crafting.Recipes;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Stage;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Economy.Gems;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Forge.ForgeAnvilLayout;
using static Carbon.App.Hud.Crafting.Gems.CombineLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// Draws the combine tab (ADR-226). A combination plays on the stage: three gems run together into the next, and a light
/// that grows with the level stands behind it.
/// </summary>
internal sealed class CombineView(IWorldInventoryView inventory, IWorldEconomyView economy)
{
    private const float LightRadius = 44f;
    private const float LightPerLevel = 12f;
    private const float TakenScale = 1.35f;
    private const float MadeScale = 2f;
    private const float ArrowShaft = 8f;
    private const float ArrowStep = 4f;
    private const int ArrowSteps = 5;

    private readonly CombineWords _words = new(inventory);

    public void DrawSkin(in ForgeFrame frame, CombineTab tab)
    {
        ForgeContext forge = frame.Forge;
        Gem picked = tab.Picked(in forge);
        RectangleF card = GetWideCardRect(forge.Ox, forge.Oy);
        UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, in card);
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(forge.Rules, forge.Slots, kinds);
        for (int place = 0; place < carried; place++)
        {
            RectangleF cell = KindRect(forge.Ox, forge.Oy, place);
            Cell(in frame, in cell, KindState(in forge, kinds[place]), kinds[place] == picked.Kind);
        }

        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(forge.Rules, forge.Slots, picked.Kind, levels);
        for (int place = 0; place < held; place++)
        {
            RectangleF cell = LevelRect(forge.Ox, forge.Oy, place);
            Cell(in frame, in cell, State(in forge, Gem.Of(picked.Kind, levels[place])), levels[place] == picked.Level);
        }

        if (HasRough(in forge))
        {
            Cell(in frame, RoughRect(forge.Ox, forge.Oy, carried), RoughState(in forge), chosen: false);
            Button(in frame, CutRect(forge.Ox, forge.Oy, carried), UiButtonKind.Secondary, tab.CanCut(in forge));
        }

        if (carried > 0)
        {
            RectangleF stage = StageRect(forge.Ox, forge.Oy);
            ThingStage.DrawWell(frame.Window.SpriteBatch, frame.Window.Skin, in stage);
            Button(in frame, OneRect(forge.Ox, forge.Oy), UiButtonKind.Primary, tab.CanCombineOne(in forge));
            Button(in frame, AllRect(forge.Ox, forge.Oy), UiButtonKind.Secondary, tab.CanCombineAll(in forge));
        }
    }

    public void DrawGeometry(in ForgeFrame frame, CombineTab tab)
    {
        ForgeContext forge = frame.Forge;
        Gem picked = tab.Picked(in forge);
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(forge.Rules, forge.Slots, kinds);
        for (int place = 0; place < carried; place++)
        {
            Icon(in frame, KindRect(forge.Ox, forge.Oy, place), KindState(in forge, kinds[place]));
        }

        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(forge.Rules, forge.Slots, picked.Kind, levels);
        for (int place = 0; place < held; place++)
        {
            Icon(in frame, LevelRect(forge.Ox, forge.Oy, place), State(in forge, Gem.Of(picked.Kind, levels[place])));
        }

        if (HasRough(in forge))
        {
            Icon(in frame, RoughRect(forge.Ox, forge.Oy, carried), RoughState(in forge));
        }

        if (carried > 0)
        {
            this.Stage(in frame, tab, picked);
        }
    }

    public static void DrawCellText(in ForgeFrame frame, CombineTab tab)
    {
        ForgeContext forge = frame.Forge;
        Gem picked = tab.Picked(in forge);
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(forge.Rules, forge.Slots, kinds);
        for (int place = 0; place < carried; place++)
        {
            Amount(in frame, KindRect(forge.Ox, forge.Oy, place), KindState(in forge, kinds[place]));
        }

        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(forge.Rules, forge.Slots, picked.Kind, levels);
        for (int place = 0; place < held; place++)
        {
            Amount(in frame, LevelRect(forge.Ox, forge.Oy, place), State(in forge, Gem.Of(picked.Kind, levels[place])));
        }

        if (HasRough(in forge))
        {
            Amount(in frame, RoughRect(forge.Ox, forge.Oy, carried), RoughState(in forge));
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, CombineTab tab)
    {
        ForgeContext forge = frame.Forge;
        Gem picked = tab.Picked(in forge);
        long gold = economy.LocalPlayerGold;
        int held = CombineBag.Count(forge.Rules, forge.Slots, picked);
        int rough = GemPlanner.Carried(forge.Slots, forge.Rules.Gems.RoughGemItemId);
        CombineQuote all = CombineBag.QuoteAll(forge.Rules, forge.Slots, picked.Kind, gold);
        _words.Read(forge.Rules, picked, held, all, rough);
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(forge.Rules, forge.Slots, kinds);
        if (rough > 0)
        {
            this.RoughText(in frame, tab, carried);
        }

        if (!CombineBag.HoldsAny(forge.Rules, forge.Slots))
        {
            Centred(in frame, GameText.Get("forge.combine.none"), EmptyRect(forge.Ox, forge.Oy, 0), UiPalette.TextPrimary, UiMetrics.BodyScale);
            Centred(in frame, GameText.Get("forge.combine.source"), EmptyRect(forge.Ox, forge.Oy, 1), UiPalette.TextMuted, UiMetrics.CaptionScale);
            return;
        }

        Span<int> levels = stackalloc int[Gem.Levels];
        RectangleF title = TitleRect(forge.Ox, forge.Oy, CombineBag.CarriedLevels(forge.Rules, forge.Slots, picked.Kind, levels));
        float height = frame.Window.Font.LineHeight * UiMetrics.BodyScale;
        UiText.DrawTruncatedOutlinedString(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            _words.Title,
            new Vector2(title.X, MathF.Floor(title.Y + ((title.Height - height) * 0.5f))),
            title.Width,
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
        Words(in frame, _words.Now, EffectRect(forge.Ox, forge.Oy, 0, 0), UiPalette.TextMuted, UiMetrics.CaptionScale);
        Words(in frame, _words.WeaponNow, EffectRect(forge.Ox, forge.Oy, 0, 1), UiPalette.TextPrimary, UiMetrics.CaptionScale);
        Words(in frame, _words.ArmorNow, EffectRect(forge.Ox, forge.Oy, 0, 2), UiPalette.TextPrimary, UiMetrics.CaptionScale);
        bool top = picked.Level >= Gem.Levels;
        if (!top)
        {
            Words(in frame, _words.Next, EffectRect(forge.Ox, forge.Oy, 1, 0), UiPalette.TextMuted, UiMetrics.CaptionScale);
            Words(in frame, _words.WeaponNext, EffectRect(forge.Ox, forge.Oy, 1, 1), UiPalette.TextWarm, UiMetrics.CaptionScale);
            Words(in frame, _words.ArmorNext, EffectRect(forge.Ox, forge.Oy, 1, 2), UiPalette.TextWarm, UiMetrics.CaptionScale);
        }

        long fee = top ? 0L : forge.Rules.Gems.GetCombineGold(picked.Level + 1);
        Price(in frame, signs, GameText.Get("forge.combine.single"), fee, gold >= fee, OneRect(forge.Ox, forge.Oy), tab.CanCombineOne(in forge));
        Price(in frame, signs, _words.All, all.Gold, affordable: true, AllRect(forge.Ox, forge.Oy), tab.CanCombineAll(in forge));
        // While a combination plays, what it used up is no news yet.
        string? reason = !economy.IsNearForgeStation() ? "forge.station_missing"
            : tab.Moment.IsPlaying(forge.Now) ? null
            : top ? "forge.combine.top"
            : held < forge.Rules.Gems.CombineCount ? "forge.socket.need_gems"
            : gold < fee ? "forge.not_enough_gold"
            : null;
        if (reason is not null)
        {
            _ = TwoLineText.Draw(
                frame.Window.SpriteBatch,
                frame.Window.Font,
                GameText.Get(reason),
                ReasonRect(forge.Ox, forge.Oy),
                top ? UiPalette.TextMuted : UiPalette.DangerText,
                centered: true,
                UiMetrics.CaptionScale);
        }
    }

    private void RoughText(in ForgeFrame frame, CombineTab tab, int carried)
    {
        ForgeContext forge = frame.Forge;
        Words(in frame, _words.Rough, RoughWordRect(forge.Ox, forge.Oy, carried), UiPalette.TextPrimary, UiMetrics.CaptionScale);
        _ = TwoLineText.Draw(
            frame.Window.SpriteBatch, frame.Window.Font, GameText.Get("forge.socket.cut_hint"), CutHintRect(forge.Ox, forge.Oy, carried), UiPalette.TextMuted, scale: UiMetrics.CaptionScale);
        RectangleF cut = CutRect(forge.Ox, forge.Oy, carried);
        UiButton.DrawLabel(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            GameText.Get("forge.socket.cut"),
            in cut,
            UiButton.Resolve(in cut, frame.Window.Mouse, frame.PointerDown, tab.CanCut(in forge)));
    }

    /// <summary>Gets the gem under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryHover(Vector2 mouse, in ForgeContext context, Gem picked, out ItemSlot item, out RectangleF anchor)
    {
        uint id = 0U;
        anchor = default;
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(context.Rules, context.Slots, kinds);
        for (int place = 0; place < carried; place++)
        {
            RectangleF cell = KindRect(context.Ox, context.Oy, place);
            if (cell.Contains(mouse))
            {
                (id, anchor) = (context.Rules.Gems.ItemOf(GemPlanner.Best(context.Rules, context.Slots, kinds[place])), cell);
            }
        }

        Span<int> levels = stackalloc int[Gem.Levels];
        int held = CombineBag.CarriedLevels(context.Rules, context.Slots, picked.Kind, levels);
        for (int place = 0; place < held; place++)
        {
            RectangleF cell = LevelRect(context.Ox, context.Oy, place);
            if (cell.Contains(mouse))
            {
                (id, anchor) = (context.Rules.Gems.ItemOf(Gem.Of(picked.Kind, levels[place])), cell);
            }
        }

        RectangleF made = MadeRect(context.Ox, context.Oy);
        if (carried > 0 && picked.Level < Gem.Levels && made.Contains(mouse))
        {
            (id, anchor) = (context.Rules.Gems.ItemOf(Gem.Of(picked.Kind, picked.Level + 1)), made);
        }

        item = id == 0U ? ItemSlot.Empty : ForgeHover.Stack(context.Rules, id);
        return id != 0U;
    }

    // While a combination plays, the stage shows the gem that was made and the ones it came from.
    private void Stage(in ForgeFrame frame, CombineTab tab, Gem picked)
    {
        ForgeContext forge = frame.Forge;
        Gem made = tab.Moment.Made;
        float age = (float)(forge.Now - tab.Moment.At);
        bool still = frame.Window.ReduceMotion;
        bool playing = made.Kind == picked.Kind && tab.Moment.IsPlaying(forge.Now);
        Gem result = playing ? made : picked.Level < Gem.Levels ? Gem.Of(picked.Kind, picked.Level + 1) : picked;
        Gem taken = playing ? Gem.Of(made.Kind, made.Level - 1) : picked;
        bool landed = !playing || still || age >= GemMotion.RunSeconds;
        RectangleF into = MadeRect(forge.Ox, forge.Oy);
        // The light of a combination begins when the gems have met, as that of a set gem when it has landed.
        byte light = playing ? GemMotion.Light(still ? age : age - GemMotion.RunSeconds + GemMotion.FallSeconds, still, frame.ReduceFlashes) : (byte)0;
        if (light > 0 && frame.Window.Quality != GraphicsQuality.Low)
        {
            ColorRgba warm = UiPalette.TextWarm;
            frame.Window.Geometry.FillRadialGradient(Center(in into), LightRadius + (LightPerLevel * result.Level), warm.WithAlpha(light), warm.WithAlpha(0));
        }

        if (playing || picked.Level < Gem.Levels)
        {
            RectangleF arrow = ArrowRect(forge.Ox, forge.Oy);
            Arrow(frame.Window.Geometry, in arrow, playing || tab.CanCombineOne(in forge) ? UiPalette.Ember : UiPalette.TextMuted);
        }

        ItemCellState next = ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(result));
        Icon(in frame, in into, next with { Refused = !landed }, MadeScale);
        if (picked.Level >= Gem.Levels && !playing)
        {
            return;
        }

        int held = CombineBag.Count(forge.Rules, forge.Slots, taken);
        ItemCellState gem = ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(taken));
        float run = GemMotion.Run(age);
        for (int i = 0; i < forge.Rules.Gems.CombineCount && i < 3; i++)
        {
            RectangleF at = TakenRect(forge.Ox, forge.Oy, i);
            if (!landed)
            {
                Vector2 way = (Center(in into) - Center(in at)) * run;
                Icon(in frame, new RectangleF(at.X + way.X, at.Y + way.Y, at.Width, at.Height), gem, TakenScale);
            }

            // Under the gems on their way, what is left stands: dim where the bag has none for the next combination.
            if (landed)
            {
                Icon(in frame, in at, gem with { Refused = i >= held }, TakenScale);
            }
        }
    }

    // Square steps, as everything drawn on the page: a thick shaft and a head that narrows to its point.
    private static void Arrow(GeometryBatch batch, in RectangleF box, ColorRgba color)
    {
        float head = ArrowSteps * ArrowStep;
        float middle = MathF.Floor(box.Y + (box.Height * 0.5f));
        batch.FillRectangle(new RectangleF(box.X, middle - ArrowShaft, box.Width - head, ArrowShaft * 2f), color);
        for (int step = 0; step < ArrowSteps; step++)
        {
            float half = (ArrowSteps - step) * ArrowStep;
            batch.FillRectangle(new RectangleF(box.Right - head + (step * ArrowStep), middle - half, ArrowStep, half * 2f), color);
        }
    }

    private static bool HasRough(in ForgeContext forge) => GemPlanner.Carried(forge.Slots, forge.Rules.Gems.RoughGemItemId) > 0;

    // A kind shows its best carried level and all of it the bag holds.
    private static ItemCellState KindState(in ForgeContext forge, GemKind kind)
    {
        int owned = GemPlanner.CarriedOfKind(forge.Rules, forge.Slots, kind);
        uint itemId = forge.Rules.Gems.ItemOf(GemPlanner.Best(forge.Rules, forge.Slots, kind));
        return ItemCellState.OfStack(forge.Rules, itemId, owned);
    }

    private static ItemCellState State(in ForgeContext forge, Gem gem)
    {
        int held = CombineBag.Count(forge.Rules, forge.Slots, gem);
        return ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(gem), held);
    }

    private static ItemCellState RoughState(in ForgeContext forge)
    {
        uint itemId = forge.Rules.Gems.RoughGemItemId;
        int held = GemPlanner.Carried(forge.Slots, itemId);
        return ItemCellState.OfStack(forge.Rules, itemId, held);
    }

    private static void Cell(in ForgeFrame frame, in RectangleF cell, ItemCellState state, bool chosen) => ItemCell.Draw(
        frame.Window.SpriteBatch,
        frame.Window.Skin,
        in cell,
        state with { Hover = frame.Window.Mouse is { } mouse && cell.Contains(mouse), Chosen = chosen });

    private static void Icon(in ForgeFrame frame, in RectangleF cell, in ItemCellState state, float scale = 1f) =>
        ItemCell.DrawIcon(frame.Window.Geometry, frame.Window.Art, cell, state, frame.Window.AnimTime, frame.Sheen, scale);

    private static void Amount(in ForgeFrame frame, in RectangleF cell, in ItemCellState state) =>
        ItemCell.DrawText(frame.Window.SpriteBatch, frame.Window.Skin, frame.Window.Fonts, cell, state);

    private static void Words(in ForgeFrame frame, string text, in RectangleF box, ColorRgba color, float scale) =>
        _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, text, box, color, scale: scale);

    private static void Centred(in ForgeFrame frame, string text, in RectangleF box, ColorRgba color, float scale) =>
        _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, text, box, color, centered: true, scale);

    private static void Button(in ForgeFrame frame, in RectangleF bounds, UiButtonKind kind, bool enabled) => UiButton.Draw(
        frame.Window.SpriteBatch, frame.Window.Skin, in bounds, kind, UiButton.Resolve(in bounds, frame.Window.Mouse, frame.PointerDown, enabled));

    private static void Price(in ForgeFrame frame, UiGlyphQueue signs, string action, long price, bool affordable, in RectangleF bounds, bool enabled) =>
        PriceLabel.Draw(
            frame.Window.SpriteBatch,
            signs,
            frame.Window.Skin,
            frame.Window.Font,
            action,
            price,
            affordable,
            in bounds,
            UiButton.Resolve(in bounds, frame.Window.Mouse, frame.PointerDown, enabled));
}
