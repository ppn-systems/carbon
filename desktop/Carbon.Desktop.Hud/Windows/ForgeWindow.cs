// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching;
using Carbon.Items.Sockets;
using Carbon.Desktop.VectorArt.Items;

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

    internal override int FocusPage => _widget.EnchantMode ? 1 : _widget.SocketMode ? 2 : 0;

    internal void Step(float frameDt, IWorldReadModel world)
    {
        if (!_surface.State.ShowForgeModal)
        {
            _widget.Forget();
        }

        _widget.Update(frameDt, world);
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(f.Geometry, f.World, f.Art, f.ViewportWidth, f.ViewportHeight, f.AnimTime, ForgeSheen.QualityFor(_surface.Settings), f.World.LocalPlayerGold);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Font, f.World, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown);
        f.SpriteBatch.End();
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

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(width, height);
        for (int tab = 0; tab < ForgeAnvilLayout.TabCount; tab++)
        {
            targets.Add(ForgeAnvilLayout.GetTabRect(ox, oy, tab));
        }

        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows; i++)
        {
            targets.Add(ForgeAnvilLayout.GetGearRowRect(ox, oy, i));
        }

        if (_widget.EnchantMode)
        {
            for (int i = 0; i < EnchantingLayout.ChoiceCount; i++)
            {
                targets.Add(EnchantingLayout.ChoiceRect(ox, oy, i));
            }
        }
        else if (_widget.SocketMode)
        {
            int sockets = _widget.Sockets.SocketCount;
            for (int i = 0; i < sockets; i++)
            {
                targets.Add(SocketLayout.SocketRect(ox, oy, i));
            }

            for (byte code = 1; sockets > 0 && code <= Gem.MaxCode; code++)
            {
                targets.Add(SocketLayout.GemRect(ox, oy, new Gem(code)));
            }

            targets.Add(ForgeAnvilLayout.GetForgeButtonRect(ox, oy));
        }
        else
        {
            int protections = world.Items.Rules.Enhancement.Protections.Length;
            for (int i = 0; i < protections; i++)
            {
                targets.Add(ForgeAnvilLayout.GetProtectionRect(ox, oy, i, protections));
            }

            targets.Add(ForgeAnvilLayout.GetForgeButtonRect(ox, oy));
        }

        targets.Add(ForgeAnvilLayout.GetCloseButtonRect(ox, oy));
    }
}
