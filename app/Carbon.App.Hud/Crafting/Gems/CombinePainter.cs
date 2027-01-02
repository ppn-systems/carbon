// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Gems.CombineLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// Draws the combine page (ADR-226). A combination plays in its row: three gems run together into the next, and a light
/// that grows with the level stands behind it. The words are built again only when what they say changes.
/// </summary>
internal sealed class CombinePainter(IWorldInventoryView inventory)
{
    private const float LightRadius = 18f;
    private const float LightPerLevel = 7f;
    private const float Spread = 14f;

    private readonly (Gem Gem, int Held, int Language, object? Rules)[] _keys = new (Gem, int, int, object?)[Gem.Kinds];
    private readonly string[] _names = new string[Gem.Kinds];
    private (int Count, int Language) _hintKey;
    private string _hint = string.Empty;

    public static void DrawSkin(in ForgeFrame frame, CombinePage page)
    {
        ForgeContext forge = frame.Forge;
        Vector2? mouse = frame.Window.Mouse;
        RectangleF card = PageRect(forge.Ox, forge.Oy);
        UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, in card);
        Button(in frame, BackRect(forge.Ox, forge.Oy), UiButtonKind.Secondary, enabled: true);
        for (int k = 0; k < Gem.Kinds; k++)
        {
            GemKind kind = (GemKind)k;
            int picked = page.Picked(in forge, kind).Level;
            for (int level = 1; level <= Gem.Levels; level++)
            {
                RectangleF cell = CellRect(forge.Ox, forge.Oy, kind, level);
                ItemCellState state = State(in forge, Gem.Of(kind, level)) with
                {
                    Hover = mouse is { } m && cell.Contains(m),
                    Chosen = level == picked,
                };
                ItemCell.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in cell, in state);
                byte flash = page.Moment.Made == Gem.Of(kind, level) ? Light(in frame, page) : (byte)0;
                if (flash > 0)
                {
                    frame.Window.Skin.DrawFill(frame.Window.SpriteBatch, in cell, new ColorRgba(255, 255, 255, flash));
                }
            }

            Button(in frame, OneRect(forge.Ox, forge.Oy, kind), UiButtonKind.Primary, page.CanCombineOne(in forge, kind));
            Button(in frame, AllRect(forge.Ox, forge.Oy, kind), UiButtonKind.Secondary, page.CanCombineAll(in forge, kind));
        }
    }

    public static void DrawGeometry(in ForgeFrame frame, CombinePage page)
    {
        ForgeContext forge = frame.Forge;
        Gem made = page.Moment.Made;
        float age = (float)(forge.Now - page.Moment.At);
        bool still = frame.Window.ReduceMotion;
        byte light = made.IsValid ? Light(in frame, page) : (byte)0;
        if (light > 0 && frame.Window.Quality != GraphicsQuality.Low)
        {
            RectangleF into = CellRect(forge.Ox, forge.Oy, made.Kind, made.Level);
            ColorRgba warm = UiPalette.TextWarm;
            frame.Window.Geometry.FillRadialGradient(
                ForgeAnvilLayout.Center(in into), LightRadius + (LightPerLevel * made.Level), warm.WithAlpha(light), warm.WithAlpha(0));
        }

        for (int k = 0; k < Gem.Kinds; k++)
        {
            for (int level = 1; level <= Gem.Levels; level++)
            {
                Icon(in frame, CellRect(forge.Ox, forge.Oy, (GemKind)k, level), State(in forge, Gem.Of((GemKind)k, level)));
            }
        }

        if (!made.IsValid || still || age >= GemMotion.RunSeconds)
        {
            return;
        }

        // Three of the level below leave their cell from apart and meet in the next.
        RectangleF from = CellRect(forge.Ox, forge.Oy, made.Kind, made.Level - 1);
        RectangleF to = CellRect(forge.Ox, forge.Oy, made.Kind, made.Level);
        float run = GemMotion.Run(age);
        ItemCellState gem = ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(Gem.Of(made.Kind, made.Level - 1)));
        for (int i = -1; i <= 1; i++)
        {
            float apart = i * Spread * (1f - run);
            RectangleF at = new(from.X + ((to.X - from.X) * run), from.Y + apart - (Math.Abs(i) * apart), from.Width, from.Height);
            Icon(in frame, new RectangleF(at.X + apart, at.Y, at.Width, at.Height), gem);
        }
    }

    public static void DrawCellText(in ForgeFrame frame)
    {
        ForgeContext forge = frame.Forge;
        for (int k = 0; k < Gem.Kinds; k++)
        {
            for (int level = 1; level <= Gem.Levels; level++)
            {
                ItemCell.DrawText(
                    frame.Window.SpriteBatch,
                    frame.Window.Skin,
                    frame.Window.Fonts,
                    CellRect(forge.Ox, forge.Oy, (GemKind)k, level),
                    State(in forge, Gem.Of((GemKind)k, level)));
            }
        }
    }

    public void DrawText(in ForgeFrame frame, CombinePage page)
    {
        ForgeContext forge = frame.Forge;
        (int, int) key = (forge.Rules.Gems.CombineCount, GameText.Current.Version);
        if (_hintKey != key)
        {
            _hintKey = key;
            _hint = GameText.Format("forge.combine.hint", new TextArg("count", forge.Rules.Gems.CombineCount));
        }

        _ = TwoLineText.Draw(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            page.AtForge ? _hint : GameText.Get("forge.station_missing"),
            TitleRect(forge.Ox, forge.Oy),
            page.AtForge ? UiPalette.TextWarm : UiPalette.DangerText,
            scale: UiMetrics.BodyScale);
        Label(in frame, GameText.Get("forge.combine.back"), BackRect(forge.Ox, forge.Oy), enabled: true);
        for (int k = 0; k < Gem.Kinds; k++)
        {
            GemKind kind = (GemKind)k;
            RectangleF name = NameRect(forge.Ox, forge.Oy, kind);
            _ = TwoLineText.Draw(
                frame.Window.SpriteBatch,
                frame.Window.Font,
                this.Name(in forge, page.Picked(in forge, kind)),
                name with { Height = name.Height * 2f },
                UiPalette.TextPrimary);
            Label(in frame, GameText.Get("forge.combine.one"), OneRect(forge.Ox, forge.Oy, kind), page.CanCombineOne(in forge, kind));
            Label(in frame, GameText.Get("forge.combine.all"), AllRect(forge.Ox, forge.Oy, kind), page.CanCombineAll(in forge, kind));
        }
    }

    private static byte Light(in ForgeFrame frame, CombinePage page) =>
        GemMotion.Light((float)(frame.Forge.Now - page.Moment.At), frame.Window.ReduceMotion, frame.ReduceFlashes);

    private static ItemCellState State(in ForgeContext forge, Gem gem)
    {
        int held = CombineBag.Count(forge.Rules, forge.Slots, gem);
        return ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.ItemOf(gem), held) with { Refused = held == 0 };
    }

    private static void Button(in ForgeFrame frame, in RectangleF bounds, UiButtonKind kind, bool enabled) => UiButton.Draw(
        frame.Window.SpriteBatch, frame.Window.Skin, in bounds, kind, UiButton.Resolve(in bounds, frame.Window.Mouse, frame.PointerDown, enabled));

    private static void Label(in ForgeFrame frame, string text, in RectangleF bounds, bool enabled) => UiButton.DrawLabel(
        frame.Window.SpriteBatch,
        frame.Window.Font,
        text,
        in bounds,
        UiButton.Resolve(in bounds, frame.Window.Mouse, frame.PointerDown, enabled),
        UiMetrics.CaptionScale);

    private static void Icon(in ForgeFrame frame, in RectangleF cell, in ItemCellState state) =>
        ItemCell.DrawIcon(frame.Window.Geometry, frame.Window.Art, cell, state, frame.Window.AnimTime, frame.Sheen);

    // The picked gem with how many are held and how many the next press takes; the last level takes none.
    private string Name(in ForgeContext forge, Gem gem)
    {
        int held = CombineBag.Count(forge.Rules, forge.Slots, gem);
        int k = (int)gem.Kind;
        (Gem, int, int, object?) key = (gem, held, GameText.Current.Version, forge.Rules);
        if (_keys[k] != key)
        {
            _keys[k] = key;
            TextArg name = new("gem", inventory.Items.GetDisplayName(forge.Rules.Gems.ItemOf(gem)));
            TextArg have = new("have", held);
            _names[k] = gem.Level < Gem.Levels
                ? GameText.Format("forge.combine.have", name, have, new TextArg("need", forge.Rules.Gems.CombineCount))
                : GameText.Format("forge.combine.last", name, have);
        }

        return _names[k];
    }
}
