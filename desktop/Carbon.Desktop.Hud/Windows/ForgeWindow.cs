// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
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

    internal ForgeWindow(HudSurface surface, ForgeAnvilModalWidget widget)
    {
        _surface = surface;
        _widget = widget;
    }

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

    /// <summary>Scrolls the Blacksmith Forge Anvil gear list up or down.</summary>
    public void ScrollForge(int delta) => _widget.Scroll(delta);

    /// <summary>Hit-tests gear row selection inside the Blacksmith Forge Anvil modal.</summary>
    public bool TrySelectForgeGear(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TrySelectGearAt(mousePos, world, viewportWidth, viewportHeight);
    }

    /// <summary>Returns whether <paramref name="mousePos"/> hits the Forge Enhance action button inside the Forge Anvil modal.</summary>
    public bool TryHitTestForgeAnvilButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestForgeButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>
    /// Routes a click to the forge window's Enchant tab (ADR-052). Returns whether it was consumed; <paramref name="request"/>
    /// is the action to send when the player pressed the action button on a valid action.
    /// </summary>
    public bool TryHandleForgeEnchantClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out EnchantRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        request = default;
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHandleEnchantClick(mousePos, world, viewportWidth, viewportHeight, out request);
    }

    /// <summary>
    /// Routes a click to the forge window's socket tab (ADR-093). Returns whether it was consumed; <paramref name="request"/>
    /// is the action to send when the player pressed the action button on a valid action.
    /// </summary>
    public bool TryHandleForgeSocketClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out SocketRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        request = default;
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowForgeModal && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHandleSocketClick(mousePos, world, viewportWidth, viewportHeight, out request);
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
