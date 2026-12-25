// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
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
        _widget.DrawTopOverlayGeometry(f.Geometry, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawTopOverlayText(f.SpriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => ClassSkillsModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        bool right = p.Button == HudMouseButton.Right;
        if (!this.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            if (!right)
            {
                _surface.State.CloseOrReturnFromPopupTab();
            }
        }
        else if (!right && ClassSkillsModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ReturnToInventoryOnClose = false;
            _surface.State.ShowPlayerModal = false;
        }
        else if (!right && _widget.TryHitTestBackToInventoryButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ReturnToInventoryOnClose = false;
            _surface.State.ActivePlayerTab = PlayerModalTab.Inventory;
        }
        else if ((right || !_widget.TrySwitchTab(p.Mouse, p.ViewportWidth, p.ViewportHeight)) &&
                 _widget.TryHandleBarAssignmentClick(p.World, p.Mouse, p.ViewportWidth, p.ViewportHeight, right, out byte slot, out ushort skill))
        {
            _ = p.Controller.TryEquipSkillSlot(slot, skill);
        }

        return true;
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
