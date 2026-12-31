// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Windows.PlayerTabs;

/// <summary>The player window's Character tab.</summary>
public sealed class CharacterTab : HudPlayerTab
{
    private readonly HudSurface _surface;
    private readonly CharacterSheetModalWidget _widget;
    private readonly RespecQuestion _respec;
    private readonly AttributeQuestion _attribute;

    private readonly IWorldCombatView _combat;
    private readonly IWorldInventoryView _inventory;

    internal CharacterTab(HudSurface surface,
        IWorldCombatView combat, IWorldInventoryView inventory, ICharacterProfile profile, IAchievementSession achievements)
    {
        _respec = new RespecQuestion(combat, inventory);
        _attribute = new AttributeQuestion(combat);
        _combat = combat;
        _inventory = inventory;
        _surface = surface;
        _widget = new CharacterSheetModalWidget(profile, combat, inventory, achievements);
    }

    /// <summary>The clock of the double-click guard.</summary>
    internal TimeProvider Time { get; set; } = TimeProvider.System;

    private double Now => this.Time.GetElapsedTime(0).TotalSeconds;

    internal override int FocusPage => (_respec.IsOpen ? 1 : 0) | (_attribute.Attribute is not null ? 2 : 0);

    internal override PlayerModalTab Tab => PlayerModalTab.Character;

    internal override void Render(in HudWindowFrame f)
    {
        bool pointerDown = _surface.State.PointerDown;
        bool asking = _respec.IsOpen || _attribute.Attribute is not null;
        HudWindowFrame behind = asking ? f with { Mouse = null } : f;
        _widget.Render(in behind, pointerDown);
        _attribute.Draw(in f, pointerDown);
        _respec.Draw(in f, pointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CharacterSheetModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => CharacterSheetModalWidget.ContainsPoint(mouse, width, height);

    /// <summary>Opens the question of how many steps to buy.</summary>
    public void OpenCharacterUpgradePopup(PrimaryAttributeId attribute)
    {
        _respec.Close();
        _attribute.Open(attribute, this.Now);
    }

    /// <summary>Closes the question of how many steps to buy.</summary>
    public void CloseCharacterUpgradePopup() => _attribute.Close();

    /// <summary>Gets whether the question of how many steps to buy is open.</summary>
    public bool IsCharacterUpgradePopupOpen => _attribute.Attribute.HasValue;

    /// <summary>Closes the question about a reset of the attributes.</summary>
    public void CloseCharacterRespecPopup() => _respec.Close();

    /// <summary>Gets whether the question about a reset of the attributes is open.</summary>
    public bool IsCharacterRespecPopupOpen => _respec.IsOpen;

    internal override bool HandlePointer(in HudWindowInput p)
    {
        if (p.Button != HudMouseButton.Left)
        {
            return false;
        }

        if (_respec.IsOpen)
        {
            if (_respec.Click(_combat, _inventory, p.Mouse, p.ViewportWidth, p.ViewportHeight, this.Now))
            {
                _ = _combat.Growth.TryRespecAttributes();
            }
        }
        else if (_attribute.Attribute is { } asked)
        {
            ushort steps = _attribute.Click(_combat, p.Mouse, p.ViewportWidth, p.ViewportHeight, p.Shift, this.Now);
            if (steps > 0)
            {
                _ = _combat.Growth.TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)asked, steps);
            }
        }
        else if (!this.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Window!.CloseOrReturnFromPopupTab();
        }
        else if (CharacterSheetModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Window!.ReturnToInventoryOnClose = false;
            this.Window!.Registry.Close(this.Window);
        }
        else if (CharacterSheetModalWidget.TryHitTestBackToInventoryButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Window!.ReturnToInventoryOnClose = false;
            this.Window!.ActiveTab = PlayerModalTab.Inventory;
        }
        else if (CharacterSheetModalWidget.TryHitTestRespecButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            if (AttributeRespec.HasAllocatedSteps(_combat))
            {
                _attribute.Close();
                _respec.Open(this.Now);
            }
        }
        else if (CharacterSheetModalWidget.TryHitTestStatPlusButton(p.Mouse, p.ViewportWidth, p.ViewportHeight, out PrimaryAttributeId attribute))
        {
            this.RaiseAttribute(attribute);
        }

        return true;
    }

    // More than one affordable step asks how many; exactly one is bought at once.
    private void RaiseAttribute(PrimaryAttributeId attribute)
    {
        if (_combat.Progression.Current is not { } progression)
        {
            return;
        }

        AttributeCostConfig cost = progression.AttributeSteps.GetAttributeCost(attribute);
        uint steps = _combat.Growth.GetAttributePoints(attribute);
        uint remaining = progression.AttributeSteps.GetRemainingSteps(attribute, steps, _combat.LocalPlayerPower);
        if (remaining >= 2U && _combat.LocalPlayerPotential >= cost.ComputeBatchCost(steps, 2))
        {
            this.OpenCharacterUpgradePopup(attribute);
        }
        else if (remaining >= 1U && _combat.LocalPlayerPotential >= cost.ComputeStepCost(steps))
        {
            _ = _combat.Growth.TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)attribute, 1);
        }
    }

    internal override void CollectFocus(HudFocusTargets targets, int width, int height)
    {
        if (_respec.IsOpen)
        {
            _respec.CollectFocus(targets, width, height);
        }
        else if (_attribute.Attribute is not null)
        {
            _attribute.CollectFocus(targets, width, height);
        }
        else
        {
            CharacterSheetModalWidget.CollectFocus(targets, width, height);
        }
    }
}
