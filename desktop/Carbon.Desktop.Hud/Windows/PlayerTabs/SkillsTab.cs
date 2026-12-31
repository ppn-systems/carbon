// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows.PlayerTabs;

/// <summary>The player window's Skills tab (ADR-048).</summary>
public sealed class SkillsTab : HudPlayerTab
{
    private readonly HudSurface _surface;
    private readonly ClassSkillsModalWidget _widget;

    private readonly IWorldCombatView _combat;

    internal SkillsTab(HudSurface surface,
        IWorldCombatView combat)
    {
        _combat = combat;
        _surface = surface;
        _widget = new ClassSkillsModalWidget();
    }

    internal override PlayerModalTab Tab => PlayerModalTab.Skills;

    internal override void Render(in HudWindowFrame f)
    {
        SkillMomentStyle style = SkillMomentStyle.Of(_surface, f.ReduceMotion);
        _widget.Render(in f, _surface.State.PointerDown, in style);
    }

    internal override void OnActivated() => _widget.Open();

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
        else if (_widget.TryHandleClick(_combat, p.Mouse, p.ViewportWidth, p.ViewportHeight, right, out byte slot, out ushort skill))
        {
            _ = _combat.Growth.TryEquipSkillSlot(slot, skill);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        _widget.CollectFocus(targets, _combat, width, height);
}
