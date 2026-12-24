// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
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

    internal override PlayerModalTab Tab => PlayerModalTab.Character;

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

    /// <summary>Hit-tests the header <c>Back to Inventory</c> button inside the Character Info modal.</summary>
    public bool TryHitTestCharacterBackToInventoryButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (_surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Character && CharacterSheetModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight))
        {
            _widget.CloseRespecPopup();
            _widget.CloseUpgradePopup();
            _surface.State.ReturnToInventoryOnClose = false;
            _surface.State.ShowPlayerModal = false;
            return false;
        }

        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestBackToInventoryButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests <c>+</c> attribute allocation buttons inside the Character Info tab.</summary>
    public bool TryHitTestCharacterStatPlus(Vector2 mousePos, int viewportWidth, int viewportHeight, out PrimaryAttributeId attribute)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        attribute = PrimaryAttributeId.MaxHealth;
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestStatPlusButton(mousePos, viewportWidth, viewportHeight, out attribute);
    }

    /// <summary>Scrolls the Character Info attribute list up or down.</summary>
    public void ScrollCharacterAttributes(int delta) => _widget.Scroll(delta);

    /// <summary>Handles clicks on the Character Info attribute scrollbar track.</summary>
    public bool TryHandleCharacterScrollbarClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHandleScrollbarClick(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Opens the NRO 3-choice attribute upgrade popup for <paramref name="attribute"/>.</summary>
    public void OpenCharacterUpgradePopup(PrimaryAttributeId attribute) => _widget.OpenUpgradePopup(attribute);

    /// <summary>Closes the NRO 3-choice attribute upgrade popup.</summary>
    public void CloseCharacterUpgradePopup() => _widget.CloseUpgradePopup();

    /// <summary>Gets whether the NRO 3-choice attribute upgrade popup is currently open.</summary>
    public bool IsCharacterUpgradePopupOpen => _widget.UpgradePopupAttribute.HasValue;

    /// <summary>Opens the Potential attribute respec confirmation dialog inside the Character Info tab (ADR-081).</summary>
    public void OpenCharacterRespecPopup() => _widget.OpenRespecPopup();

    /// <summary>Closes the Potential attribute respec confirmation dialog.</summary>
    public void CloseCharacterRespecPopup() => _widget.CloseRespecPopup();

    /// <summary>Gets whether the Potential attribute respec confirmation dialog is currently open.</summary>
    public bool IsCharacterRespecPopupOpen => _widget.IsRespecPopupOpen;

    /// <summary>Hit-tests the header <c>Respec</c> button inside the Character Info tab.</summary>
    public bool TryHitTestCharacterRespecButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestRespecButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the Potential attribute respec confirmation dialog.</summary>
    public bool TryHitTestCharacterRespecPopup(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out bool confirmed)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        confirmed = false;
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestRespecPopup(mousePos, world, viewportWidth, viewportHeight, out confirmed);
    }

    /// <summary>Hit-tests the NRO 3-choice attribute upgrade popup.</summary>
    public bool TryHitTestCharacterUpgradePopup(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out PrimaryAttributeId attribute,
        out ushort amount)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        attribute = PrimaryAttributeId.MaxHealth;
        amount = 0;
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Character && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestUpgradePopup(mousePos, world, viewportWidth, viewportHeight, out attribute, out amount);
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
