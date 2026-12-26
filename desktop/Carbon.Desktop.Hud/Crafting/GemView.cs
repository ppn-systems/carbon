// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;
using static Carbon.Desktop.Hud.Crafting.SocketLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Draws the gem tab: the piece large on its stage with its sockets at the foot and what they hold beside it, under it
/// the bag's gems with what the chosen one will do, or the gems a combine takes and the one that comes out.
/// </summary>
internal sealed class GemView
{
    private const float PieceSize = 112f;
    private const float PieceCentre = 84f;

    private readonly ThingStage _stage = new();
    private readonly GemWords _words = new();
    private readonly float[] _set = [-100f, -100f];
    private ItemIdentity _shown;
    private int _slot = -1;

    /// <summary>Follows the piece: another or a changed one arrives on the stage, a gem that was set falls into its socket.</summary>
    public void Follow(in ForgeContext context)
    {
        ItemSlot item = context.Item;
        ItemIdentity identity = ItemIdentity.Of(in item);
        if (identity == _shown && context.Slot == _slot)
        {
            return;
        }

        bool same = context.Slot == _slot && identity.ItemId == _shown.ItemId && identity.InstanceId == _shown.InstanceId;
        for (int i = 0; i < _set.Length; i++)
        {
            _set[i] = same && identity.Sockets[i].IsValid && !_shown.Sockets[i].IsValid ? (float)context.Now : -100f;
        }

        _shown = identity;
        _slot = context.Slot;
        _stage.Arrive((float)context.Now);
    }

    public void DrawSkin(in ForgeFrame frame, in GemPlan plan, Gem gem)
    {
        ForgeContext forge = frame.Forge;
        Vector2? mouse = frame.Window.Mouse;
        RectangleF stage = GetStageRect(forge.Ox, forge.Oy);
        ThingStage.DrawWell(frame.Window.SpriteBatch, frame.Window.Skin, in stage);
        for (int i = 0; i < plan.Sockets; i++)
        {
            RectangleF cell = SocketRect(forge.Ox, forge.Oy, i, plan.Sockets);
            ItemCellState state = SocketState(in forge, in plan, i) with { Hover = mouse is { } m && cell.Contains(m), Chosen = i == plan.Socket };
            ItemCell.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in cell, in state);
            byte light = GemMotion.Light((float)forge.Now - _set[i], frame.Window.ReduceMotion, frame.ReduceFlashes);
            if (light > 0)
            {
                frame.Window.Skin.DrawFill(frame.Window.SpriteBatch, in cell, new ColorRgba(255, 255, 255, light));
            }
        }

        for (byte code = 1; plan.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            RectangleF cell = GemRect(forge.Ox, forge.Oy, new Gem(code));
            ItemCellState state = GemState(in forge, code) with { Hover = mouse is { } m && cell.Contains(m), Chosen = gem.Code == code };
            ItemCell.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in cell, in state);
        }

        for (int i = 0; plan.Need > 0 && i <= plan.Need; i++)
        {
            RectangleF cell = CombineRect(forge.Ox, forge.Oy, i, plan.Need);
            ItemCellState state = CombineState(in forge, in plan, i) with { Hover = mouse is { } m && cell.Contains(m) };
            ItemCell.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in cell, in state);
        }

        if (!plan.Target.IsEmpty)
        {
            RectangleF action = GetForgeButtonRect(forge.Ox, forge.Oy);
            UiButton.Draw(
                frame.Window.SpriteBatch,
                frame.Window.Skin,
                in action,
                plan.Action == SocketAction.Remove ? UiButtonKind.Danger : UiButtonKind.Primary,
                UiButton.Resolve(in action, mouse, frame.PointerDown, plan.Enabled));
        }
    }

    public void DrawGeometry(in ForgeFrame frame, in GemPlan plan)
    {
        if (plan.Target.IsEmpty)
        {
            return;
        }

        ForgeContext forge = frame.Forge;
        RectangleF stage = GetStageRect(forge.Ox, forge.Oy);
        ItemSlot target = plan.Target;
        _stage.DrawThing(
            frame.Window.Geometry,
            frame.Window.Art,
            ItemCellState.Of(forge.Rules, in target),
            in stage,
            new Vector2(stage.X + (stage.Width * 0.5f), stage.Y + PieceCentre),
            PieceSize,
            (float)forge.Now,
            frame.Sheen,
            frame.Window.ReduceMotion,
            frame.ReduceFlashes);

        for (int i = 0; i < plan.Sockets; i++)
        {
            RectangleF cell = SocketRect(forge.Ox, forge.Oy, i, plan.Sockets);
            float lift = GemMotion.Lift((float)forge.Now - _set[i], frame.Window.ReduceMotion);
            cell = new RectangleF(cell.X, cell.Y - lift, cell.Width, cell.Height);
            Icon(in frame, in cell, SocketState(in forge, in plan, i));
        }

        for (byte code = 1; plan.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            Icon(in frame, GemRect(forge.Ox, forge.Oy, new Gem(code)), GemState(in forge, code));
        }

        for (int i = 0; plan.Need > 0 && i <= plan.Need; i++)
        {
            Icon(in frame, CombineRect(forge.Ox, forge.Oy, i, plan.Need), CombineState(in forge, in plan, i));
        }
    }

    /// <summary>Writes the gems' amounts, which have a font of their own.</summary>
    public static void DrawCellText(in ForgeFrame frame, in GemPlan plan)
    {
        ForgeContext forge = frame.Forge;
        for (byte code = 1; plan.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            ItemCell.DrawText(frame.Window.SpriteBatch, frame.Window.Skin, frame.Window.Fonts, GemRect(forge.Ox, forge.Oy, new Gem(code)), GemState(in forge, code));
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, in GemPlan plan, Gem gem)
    {
        ForgeContext forge = frame.Forge;
        _words.Read(forge.Rules, forge.World, in plan, gem);
        RectangleF name = GetNoteRect(forge.Ox, forge.Oy, 0f, 40f);
        if (plan.Target.IsEmpty)
        {
            Words(in frame, GameText.Get("forge.socket.none"), in name, UiPalette.TextMuted, UiMetrics.BodyScale);
            return;
        }

        Words(in frame, _words.Name, in name, UiPalette.TextPrimary, UiMetrics.BodyScale);
        for (int i = 0; i < plan.Sockets && i < _words.Sockets.Length; i++)
        {
            Words(in frame, _words.Sockets[i], SocketWordRect(forge.Ox, forge.Oy, i), plan.Target.Sockets[i].IsValid ? UiPalette.TextPrimary : UiPalette.TextMuted, UiMetrics.BodyScale);
        }

        if (plan.Sockets > 0)
        {
            Words(in frame, _words.Effect, EffectRect(forge.Ox, forge.Oy) with { Height = 40f }, UiPalette.TextPrimary, UiMetrics.BodyScale);
        }
        else
        {
            Words(in frame, _words.Held, SocketWordRect(forge.Ox, forge.Oy, 0), UiPalette.TextWarm, UiMetrics.BodyScale);
            _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, _words.Effect, CombineWordRect(forge.Ox, forge.Oy), UiPalette.TextPrimary, centered: false, UiMetrics.BodyScale);
            if (plan.Need > 0)
            {
                RectangleF result = CombineRect(forge.Ox, forge.Oy, plan.Need, plan.Need);
                RectangleF last = CombineRect(forge.Ox, forge.Oy, plan.Need - 1, plan.Need);
                signs.Add(UiPixelGlyph.ArrowRight, new Vector2(MathF.Floor((last.Right + result.X) * 0.5f), MathF.Floor(result.Y + (result.Height * 0.5f))), UiPalette.TextMuted);
            }
        }

        if (plan.Reason is { } reason)
        {
            _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, GameText.Get(reason), GetReasonRect(forge.Ox, forge.Oy), UiPalette.DangerText, centered: true);
        }

        RectangleF action = GetForgeButtonRect(forge.Ox, forge.Oy);
        PriceLabel.Draw(
            frame.Window.SpriteBatch,
            signs,
            frame.Window.Skin,
            frame.Window.Font,
            _words.Button,
            plan.Price,
            forge.World.LocalPlayerGold >= plan.Price,
            in action,
            UiButton.Resolve(in action, frame.Window.Mouse, frame.PointerDown, plan.Enabled));
    }

    /// <summary>Gets the gem under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryHover(Vector2 mouse, in ForgeContext context, in GemPlan plan, out ItemSlot item, out RectangleF anchor)
    {
        uint id = 0U;
        anchor = default;
        for (int i = 0; i < plan.Sockets; i++)
        {
            RectangleF cell = SocketRect(context.Ox, context.Oy, i, plan.Sockets);
            if (cell.Contains(mouse) && plan.Target.Sockets[i].IsValid)
            {
                (id, anchor) = (plan.Target.Sockets[i].ItemId, cell);
            }
        }

        for (byte code = 1; plan.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            RectangleF cell = GemRect(context.Ox, context.Oy, new Gem(code));
            if (cell.Contains(mouse))
            {
                (id, anchor) = (new Gem(code).ItemId, cell);
            }
        }

        if (plan.Need > 0)
        {
            RectangleF cell = CombineRect(context.Ox, context.Oy, plan.Need, plan.Need);
            if (cell.Contains(mouse))
            {
                (id, anchor) = (Gem.Of(plan.Loose.Kind, plan.Loose.Level + 1).ItemId, cell);
            }
        }

        item = id == 0U ? ItemSlot.Empty : ForgeHover.Stack(context.Rules, id);
        return id != 0U;
    }

    private static void Words(in ForgeFrame frame, string text, in RectangleF box, ColorRgba color, float scale) =>
        _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, text, box, color, scale: scale);

    private static void Icon(in ForgeFrame frame, in RectangleF cell, in ItemCellState state) =>
        ItemCell.DrawIcon(frame.Window.Geometry, frame.Window.Art, cell, state, frame.Window.AnimTime, frame.Sheen);

    private static ItemCellState SocketState(in ForgeContext forge, in GemPlan plan, int index)
    {
        Gem set = plan.Target.Sockets[index];
        return set.IsValid ? ItemCellState.OfStack(forge.Rules, set.ItemId) : new ItemCellState { Empty = true };
    }

    private static ItemCellState GemState(in ForgeContext forge, byte code)
    {
        uint itemId = new Gem(code).ItemId;
        int owned = GemPlanner.Carried(forge.Slots, itemId);
        return ItemCellState.OfStack(forge.Rules, itemId, owned) with { Refused = owned == 0 };
    }

    // A gem the bag holds, an empty outline where one is missing, and after the arrow the gem that comes out.
    private static ItemCellState CombineState(in ForgeContext forge, in GemPlan plan, int index) =>
        index == plan.Need ? ItemCellState.OfStack(forge.Rules, Gem.Of(plan.Loose.Kind, plan.Loose.Level + 1).ItemId)
        : index < plan.Held ? ItemCellState.OfStack(forge.Rules, plan.Target.ItemId)
        : new ItemCellState { Empty = true };
}
