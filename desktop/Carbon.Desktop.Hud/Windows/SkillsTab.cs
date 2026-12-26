// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player window's Skills tab (ADR-048).</summary>
public sealed class SkillsTab : HudPlayerTab
{
    // A frame further from the last one than this is the window opening again.
    private const float ReopenedAfter = 0.25f;

    private float _lastDrawn = float.NegativeInfinity;
    private readonly HudSurface _surface;
    private readonly ClassSkillsModalWidget _widget;

    internal SkillsTab(HudSurface surface)
    {
        _surface = surface;
        _widget = new ClassSkillsModalWidget();
    }

    internal override PlayerModalTab Tab => PlayerModalTab.Skills;

    internal override void Render(in HudWindowFrame f)
    {
        if (f.AnimTime - _lastDrawn > ReopenedAfter)
        {
            _widget.Open();
        }

        _lastDrawn = f.AnimTime;
        SkillMomentStyle style = new(f.ReduceMotion, _surface.Settings.Display.ReduceFlashes, _surface.QualityInUse != GraphicsQuality.Low);
        _widget.Render(in f, _surface.State.PointerDown, in style);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => ClassSkillsModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        bool right = p.Button == HudMouseButton.Right;
        if (!this.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            if (!right)
            {
                this.Window!.CloseOrReturnFromPopupTab();
            }
        }
        else if (!right && ClassSkillsModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Window!.ReturnToInventoryOnClose = false;
            this.Window!.Registry.Close(this.Window);
        }
        else if (!right && _widget.TryHitTestBackToInventoryButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Window!.ReturnToInventoryOnClose = false;
            this.Window!.ActiveTab = PlayerModalTab.Inventory;
        }
        else if (_widget.TryHandleClick(session, p.Mouse, p.ViewportWidth, p.ViewportHeight, right, out byte slot, out ushort skill))
        {
            _ = session.TryEquipSkillSlot(slot, skill);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        _widget.CollectFocus(targets, world, width, height);
}
