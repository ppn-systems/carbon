// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Config;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player window's Character tab.</summary>
public sealed class CharacterTab : HudPlayerTab
{
    private readonly HudSurface _surface;
    private readonly CharacterSheetModalWidget _widget;

    internal CharacterTab(HudSurface surface, CharacterSheetModalWidget widget)
    {
        _surface = surface;
        _widget = widget;
    }

    internal override int FocusPage => (_widget.IsRespecPopupOpen ? 1 : 0) | (_widget.UpgradePopupAttribute is not null ? 2 : 0);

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

        Matrix4x4 screenProj = f.ScreenProj;
        _widget.DrawTopOverlay(f.SpriteBatch, f.Geometry, f.Skin, f.Fonts, in screenProj, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CharacterSheetModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    /// <summary>Opens the question of how many steps to buy (screenshot previews).</summary>
    public void OpenCharacterUpgradePopup(PrimaryAttributeId attribute) => _widget.OpenUpgradePopup(attribute);

    /// <summary>Closes the NRO 3-choice attribute upgrade popup.</summary>
    public void CloseCharacterUpgradePopup() => _widget.CloseUpgradePopup();

    /// <summary>Gets whether the NRO 3-choice attribute upgrade popup is currently open.</summary>
    public bool IsCharacterUpgradePopupOpen => _widget.UpgradePopupAttribute.HasValue;

    /// <summary>Closes the Potential attribute respec confirmation dialog.</summary>
    public void CloseCharacterRespecPopup() => _widget.CloseRespecPopup();

    /// <summary>Gets whether the Potential attribute respec confirmation dialog is currently open.</summary>
    public bool IsCharacterRespecPopupOpen => _widget.IsRespecPopupOpen;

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

        if (_widget.IsRespecPopupOpen &&
            _widget.TryHitTestRespecPopup(p.Mouse, p.World, p.ViewportWidth, p.ViewportHeight, out bool confirmed))
        {
            if (confirmed)
            {
                _ = p.Controller.TryRespecAttributes();
            }
        }
        else if (_widget.UpgradePopupAttribute is not null &&
                 _widget.TryHitTestUpgradePopup(p.Mouse, p.World, p.ViewportWidth, p.ViewportHeight, out PrimaryAttributeId chosen, out ushort amount))
        {
            if (amount > 0)
            {
                _ = p.Controller.TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)chosen, amount);
            }
        }
        else if (!this.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.ClosePopups();
            _surface.State.CloseOrReturnFromPopupTab();
        }
        else if (CharacterSheetModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.ClosePopups();
            _surface.State.ReturnToInventoryOnClose = false;
            _surface.State.ShowPlayerModal = false;
        }
        else if (_widget.TryHitTestBackToInventoryButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.ClosePopups();
            _surface.State.ReturnToInventoryOnClose = false;
            _surface.State.ActivePlayerTab = PlayerModalTab.Inventory;
        }
        else if (_widget.TryHitTestRespecButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            if (RespecConfirmPopupWidget.HasAllocatedSteps(p.World))
            {
                _widget.OpenRespecPopup();
            }
        }
        else if (!_widget.TryHandleScrollbarClick(p.Mouse, p.ViewportWidth, p.ViewportHeight) &&
                 _widget.TryHitTestStatPlusButton(p.Mouse, p.ViewportWidth, p.ViewportHeight, out PrimaryAttributeId attribute))
        {
            this.RaiseAttribute(in p, attribute);
        }

        return true;
    }

    private void ClosePopups()
    {
        _widget.CloseRespecPopup();
        _widget.CloseUpgradePopup();
    }

    // More than one affordable step asks how many; exactly one is bought at once.
    private void RaiseAttribute(in HudPointer p, PrimaryAttributeId attribute)
    {
        if (p.World.Progression.Current is not { } progression)
        {
            return;
        }

        AttributeCostConfig cost = progression.GetAttributeCost(attribute);
        uint steps = p.World.GetAttributePoints(attribute);
        Span<ushort> choices = stackalloc ushort[3];
        int count = AttributeUpgradePopupWidget.ResolveChoices(progression, attribute, steps, p.World.LocalPlayerPower, choices);
        if (count <= 0)
        {
            return;
        }

        if (count >= 2 && p.World.LocalPlayerPotential >= cost.ComputeBatchCost(steps, choices[1]))
        {
            _widget.OpenUpgradePopup(attribute);
        }
        else if (p.World.LocalPlayerPotential >= cost.ComputeStepCost(steps))
        {
            _ = p.Controller.TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)attribute, 1);
        }
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(width, height);
        if (_widget.IsRespecPopupOpen)
        {
            RectangleF popup = RespecConfirmPopupWidget.GetPopupRect(in layout);
            targets.Add(RespecConfirmPopupWidget.GetCancelButtonRect(in popup, layout.Scale));
            targets.Add(RespecConfirmPopupWidget.GetConfirmButtonRect(in popup, layout.Scale));
            return;
        }

        if (_widget.UpgradePopupAttribute is not null)
        {
            RectangleF card = CharacterSheetModalWidget.GetRightCardRect(in layout);
            RectangleF popup = AttributeUpgradePopupWidget.GetPopupRect(in card, layout.Scale);
            for (int i = 0; i < AttributeUpgradePopupWidget.MaxChoices; i++)
            {
                targets.Add(AttributeUpgradePopupWidget.GetChoiceRect(in popup, i, layout.Scale));
            }

            return;
        }

        for (int i = 0; i < CharacterSheetModalWidget.VisibleAttributeRows; i++)
        {
            targets.Add(CharacterSheetModalWidget.GetStatPlusRect(in layout, i));
        }

        targets.Add(CharacterSheetModalWidget.GetRespecButtonRect(in layout));
        targets.Add(PlayerModalTabs.GetBackToInventoryButtonRect(in layout));
        targets.Add(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale));
    }
}
