// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The blacksmith's forge anvil window (ADR-024, ADR-052, ADR-093).</summary>
public sealed class ForgeWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly ForgeAnvilModalWidget _widget;

    internal ForgeWindow(HudSurface surface)
    {
        _surface = surface;
        _widget = new ForgeAnvilModalWidget();
    }

    /// <summary>Gets the window's widget, for what the HUD asks of it outside a frame.</summary>
    internal ForgeAnvilModalWidget Widget => _widget;

    internal override HudModalKind Kind => HudModalKind.Forge;

    internal override int FocusPage => (int)_widget.Tab;

    internal void Step(float frameDt, IWorldReadModel world)
    {
        bool open = _surface.State.ShowForgeModal;
        if (!open)
        {
            _widget.Forget();
        }

        _widget.Update(frameDt, world, open);
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);

        UiSettings settings = _surface.Settings;
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, f.AnimTime, f.ReduceMotion, settings.Display.ReduceFlashes);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(
            f.Geometry, f.World, f.Art, f.ViewportWidth, f.ViewportHeight,
            new StageStyle(f.Quality, f.ReduceMotion, settings.Display.ReduceFlashes), f.AnimTime, ForgeSheen.QualityFor(settings.Display, _surface.QualityInUse));
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Skin, f.Fonts, f.World, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, f.ReduceMotion);
        f.SpriteBatch.End();

        _widget.DrawCard(in f);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => _widget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    internal override bool HandleWheel(in HudPointer p, int notches)
    {
        _widget.Scroll(notches);
        return true;
    }

    internal override bool HandlePointer(in HudPointer p)
    {
        if (p.Button != HudMouseButton.Left)
        {
            return false;
        }

        _widget.BeginPress();
        Vector2 mouse = p.Mouse;
        int width = p.ViewportWidth;
        int height = p.ViewportHeight;
        if (this.HitCloseButton(mouse, width, height) || !this.Contains(mouse, width, height))
        {
            _surface.State.ShowForgeModal = false;
        }
        else if (_widget.TryHandleEnchantClick(mouse, p.World, width, height, out EnchantRequest enchant))
        {
            // The rune circle spins while the server rolls the line (ADR-052); the result effect plays when it arrives.
            if (enchant.IsValid && p.Controller.TryEnchantItem(enchant.SlotIndex, enchant.Action, enchant.ScrollItemId, enchant.LineIndex))
            {
                _widget.Enchanting.BeginPending();
            }
        }
        else if (_widget.TryHandleSocketClick(mouse, p.World, width, height, out SocketRequest socket))
        {
            if (socket.IsValid)
            {
                _ = p.Controller.TrySocketItem(socket.Action, socket.SlotIndex, socket.SocketIndex, socket.GemSlotIndex);
            }
        }
        else if (_widget.TryHitTestForgeButton(mouse, width, height))
        {
            int target = _widget.ResolveTargetSlot(p.World);
            if (target >= 0 && !_widget.Vfx.IsActive && _widget.TryResolveProtection(p.World, out ushort scroll) &&
                p.Controller.TryUpgradeInventoryItem((ushort)target, scroll))
            {
                // The hammer charges while the server rolls; the outcome effect plays when its result arrives.
                _widget.Vfx.BeginCharge();
            }
        }
        else
        {
            _ = _widget.TrySelectGearAt(mouse, p.World, width, height);
        }

        return true;
    }

    internal override void HandleDrag(in HudPointer p) => _widget.Drag(p.Mouse, p.ViewportWidth, p.ViewportHeight);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        _widget.CollectFocus(targets, world, width, height);
}
