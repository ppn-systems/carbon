// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player window's Skills tab (ADR-048).</summary>
public sealed class SkillsTab : HudPlayerTab
{
    private readonly HudSurface _surface;
    private readonly ClassSkillsModalWidget _widget;

    internal SkillsTab(HudSurface surface, ClassSkillsModalWidget widget)
    {
        _surface = surface;
        _widget = widget;
    }

    internal override PlayerModalTab Tab => PlayerModalTab.Skills;

    internal override void Render(in HudWindowFrame f)
    {
        bool pointerDown = _surface.State.PointerDown;
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(f.Geometry, f.World, f.ViewportWidth, f.ViewportHeight);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawTopOverlayGeometry(f.Geometry, f.Font, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawTopOverlayText(f.SpriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => ClassSkillsModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    /// <summary>Switches between Active and Passive tabs inside the Class Skills modal.</summary>
    public bool TrySwitchSkillsModalTab(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TrySwitchTab(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Handles skill selection or active bar slot assignment inside the Skills modal (ADR-048).</summary>
    public bool TryHandleSkillBarAssignment(
        IWorldReadModel world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        bool isRightClick,
        out byte slotIndex,
        out ushort skillId)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        skillId = 0;
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHandleBarAssignmentClick(world, mousePos, viewportWidth, viewportHeight, isRightClick, out slotIndex, out skillId);
    }

    /// <summary>Hit-tests the header <c>Back to Inventory</c> button inside the Class Skills modal.</summary>
    public bool TryHitTestSkillsBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (_surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Skills && ClassSkillsModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight))
        {
            _surface.State.ReturnToInventoryOnClose = false;
            _surface.State.ShowPlayerModal = false;
            return false;
        }

        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Skills && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestBackToInventoryButton(mousePos, viewportWidth, viewportHeight);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(width, height);
        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 0));
        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 1));
        for (int i = 0; i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            targets.Add(ClassSkillsLayout.GetCardRect(in layout, i));
            targets.Add(ClassSkillsLayout.GetUpgradeButtonRect(in layout, i));
        }

        targets.Add(PlayerModalTabs.GetBackToInventoryButtonRect(in layout));
        targets.Add(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale));
    }
}
