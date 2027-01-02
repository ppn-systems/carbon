// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.App.Hud.Crafting.Recipes;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Drilling.DrillLayout;
using static Carbon.App.Hud.Crafting.Forge.ForgeAnvilLayout;
using static Carbon.App.Hud.Crafting.Gems.SocketLayout;

namespace Carbon.App.Hud.Crafting.Drilling;

/// <summary>
/// Draws drilling on the gem tab (ADR-197 D9): the plates of the sockets not drilled, what the drill does to one, the
/// chance, the bit and the button with its chips, and what the last press led to beside the stage.
/// </summary>
internal sealed class DrillPaneView
{
    // The way to the combine tab has the foot of the notes to itself: what the press did stands above it.
    private const float ToldRaise = 34f;
    private const float SpentHeight = 18f;

    private readonly AttemptChoice _choice;
    private readonly DrillPress _press;
    private readonly AttemptChipsView _chips = new();
    private readonly CachedText _title = new();
    private readonly CachedText _chance = new();
    private readonly CachedText _sentence = new();
    private readonly CachedText _spent = new();
    private readonly CachedLabel<(int Have, int Language)> _bits = new();

    private readonly IWorldInventoryView _inventory;
    private readonly IWorldEconomyView _economy;

    public DrillPaneView(AttemptChoice choice, DrillPress press, IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _inventory = inventory;
        _economy = economy;
        _choice = choice;
        _press = press;
    }

    /// <summary>The panel under the stage, its chips and its button.</summary>
    public void DrawSkin(in ForgeFrame frame, in GemPlan plan)
    {
        if (!plan.Drill.IsOffered)
        {
            return;
        }

        ForgeContext forge = frame.Forge;
        UiGauge.Draw(
            frame.Window.SpriteBatch,
            frame.Window.Skin,
            ChanceBarRect(forge.Ox, forge.Oy),
            plan.Drill.Chance,
            UiPalette.SuccessText);
        RectangleF row = BitRect(forge.Ox, forge.Oy);
        ItemRow.Draw(
            frame.Window.SpriteBatch,
            frame.Window.Skin,
            in row,
            ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.Drill.BitItemId),
            frame.Window.Mouse is { } over && row.Contains(over),
            chosen: false);
        _chips.DrawSkin(in frame, _choice);
        RectangleF button = GetSeriesButtonRect(forge.Ox, forge.Oy);
        UiButton.Draw(
            frame.Window.SpriteBatch,
            frame.Window.Skin,
            in button,
            UiButtonKind.Primary,
            UiButton.Resolve(in button, frame.Window.Mouse, frame.PointerDown, plan.Enabled && !_press.IsActive));
    }

    /// <summary>The plates, the bit at work and the bit's picture in its row.</summary>
    public void DrawGeometry(in ForgeFrame frame, in GemPlan plan)
    {
        ForgeContext forge = frame.Forge;
        for (int i = 0; i < plan.Sockets; i++)
        {
            if (!plan.Target.Sockets.IsDrilled(i))
            {
                DrillPainter.Plate(frame.Window.Geometry, SocketRect(forge.Ox, forge.Oy, i, plan.Sockets), i == plan.Socket);
            }
        }

        if (plan.Sockets > 0 && _press.IsActive && _press.IsAbout(forge.Slot))
        {
            RectangleF cell = SocketRect(forge.Ox, forge.Oy, _press.Held.Socket, plan.Sockets);
            if (_press.IsBoring)
            {
                DrillPainter.Boring(in frame, in cell, Bit(in frame), _press.Time);
            }
            else if (_press.Opened)
            {
                DrillPainter.Burst(in frame, in cell, _press.Time / DrillPress.StruckSeconds);
            }
            else
            {
                DrillPainter.Miss(in frame, in cell, _press.Time / DrillPress.StruckSeconds);
            }
        }

        if (plan.Drill.IsOffered)
        {
            ItemRow.DrawIcon(
                frame.Window.Geometry,
                frame.Window.Art,
                BitRect(forge.Ox, forge.Oy),
                ItemCellState.OfStack(forge.Rules, forge.Rules.Gems.Drill.BitItemId),
                frame.Window.AnimTime,
                frame.Sheen);
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, in GemPlan plan)
    {
        this.DrawTold(in frame);
        if (!plan.Drill.IsOffered)
        {
            return;
        }

        ForgeContext forge = frame.Forge;
        RectangleF title = TitleRect(forge.Ox, forge.Oy);
        Line(in frame, _title.Format("forge.socket.drill_title", new TextArg("number", plan.Socket + 1)), in title, UiPalette.TextWarm, UiMetrics.BodyScale);
        string chance = _chance.Format("forge.socket.drill_chance", new TextArg("percent", (int)MathF.Round(plan.Drill.Chance * 100f)));
        float width = frame.Window.Font.MeasureString(chance, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        Line(in frame, chance, new RectangleF(title.Right - width, title.Y, width, title.Height), UiPalette.SuccessText, UiMetrics.BodyScale);

        MaterialRow.DrawText(
            frame.Window.SpriteBatch,
            signs,
            frame.Window.Skin,
            frame.Window.Font,
            BitRect(forge.Ox, forge.Oy),
            _inventory.Items.GetDisplayName(forge.Rules.Gems.Drill.BitItemId),
            _bits.Get((plan.Drill.Bits, GameText.Current.Version), static k => $"{GameText.Numbers.Quantity(k.Have)}/1"),
            plan.Drill.Bits > 0,
            quiet: true);

        RectangleF hint = HintRect(forge.Ox, forge.Oy);
        Line(in frame, GameText.Get("forge.socket.drill_hint"), in hint, UiPalette.TextMuted, UiMetrics.CaptionScale);

        _chips.DrawText(in frame, _choice, plan.Reason, plan.Drill.Payable, _press.IsActive);
        RectangleF button = GetSeriesButtonRect(forge.Ox, forge.Oy);
        PriceLabel.Draw(
            frame.Window.SpriteBatch,
            signs,
            frame.Window.Skin,
            frame.Window.Font,
            GameText.Get(_press.IsBoring ? "forge.socket.drilling" : "forge.socket.drill"),
            _press.IsBoring ? 0 : plan.Price,
            _economy.LocalPlayerGold >= plan.Price,
            in button,
            UiButton.Resolve(in button, frame.Window.Mouse, frame.PointerDown, plan.Enabled && !_press.IsActive));
    }

    /// <summary>Gets the bit under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryHover(Vector2 mouse, in ForgeContext context, in GemPlan plan, out ItemSlot item, out RectangleF anchor)
    {
        anchor = BitRect(context.Ox, context.Oy);
        item = ItemSlot.Empty;
        if (!plan.Drill.IsOffered || !anchor.Contains(mouse))
        {
            return false;
        }

        item = ForgeHover.Stack(context.Rules, context.Rules.Gems.Drill.BitItemId);
        return true;
    }

    /// <summary>Where the two lines of what the last press did stand: beside the stage, over the way to the combine tab.</summary>
    internal static RectangleF ToldRect(float ox, float oy) => GetNoteRect(ox, oy, ToldTop - ToldRaise, ToldHeight + SpentHeight);

    // Beside the stage, under the sockets' words: what the last press did and cost.
    private void DrawTold(in ForgeFrame frame)
    {
        if (_press.Told is not { } series || !_press.IsAbout(frame.Forge.Slot))
        {
            return;
        }

        ForgeContext forge = frame.Forge;
        RectangleF told = ToldRect(forge.Ox, forge.Oy);
        RectangleF sentence = told with { Height = ToldHeight };
        Line(in frame, DrillText.Describe(_sentence, series), in sentence, series.Opened ? UiPalette.SuccessText : UiPalette.TextWarm, UiMetrics.BodyScale);
        string spent = DrillText.Spent(_spent, series);
        Line(in frame, spent, new RectangleF(sentence.X, sentence.Bottom, sentence.Width, SpentHeight), UiPalette.TextMuted, UiMetrics.CaptionScale);
    }

    private static CompiledItemVectorArt? Bit(in ForgeFrame frame) =>
        frame.Window.Art is { } art && art.TryGetItem((ushort)frame.Forge.Rules.Gems.Drill.BitItemId, out CompiledItemVectorArt? bit) ? bit : null;

    private static void Line(in ForgeFrame frame, string text, in RectangleF box, ColorRgba color, float scale) =>
        UiText.DrawTruncatedOutlinedString(
            frame.Window.SpriteBatch,
            frame.Window.Font,
            text,
            new Vector2(box.X, MathF.Floor(box.Y + ((box.Height - (frame.Window.Font.LineHeight * scale)) * 0.5f))),
            box.Width,
            color,
            UiPalette.TextOutline,
            scale);
}
