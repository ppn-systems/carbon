// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>What inventory input reads and drives of the HUD: the Inventory tab of the player window and what stands around it.</summary>
internal sealed class InventoryInputHud : IInventoryInputHud
{
    private readonly HudUiState _state;
    private readonly PlayerWindow _window;
    private readonly InventoryTab _tab;
    private readonly HudInput _input;
    private readonly ToastFeedWidget _toasts;

    internal InventoryInputHud(HudUiState state, PlayerWindow window, InventoryTab tab, HudInput input, ToastFeedWidget toasts)
    {
        _state = state;
        _window = window;
        _tab = tab;
        _input = input;
        _toasts = toasts;
    }

    /// <inheritdoc/>
    public void ClosePlayerWindow() => _state.Windows.Close(_window);

    /// <inheritdoc/>
    public int CarriedInventorySlot
    {
        get => _tab.CarriedSlot;
        set => _tab.CarriedSlot = value;
    }

    /// <inheritdoc/>
    public InventoryDialogState InventoryDialog => _tab.Dialog;

    /// <inheritdoc/>
    public CharacterMarks Marks => _state.Marks;

    /// <inheritdoc/>
    public void PushNotification(string message, NoticeTone tone = NoticeTone.Info) => _toasts.Push(message, tone);

    /// <inheritdoc/>
    public bool IsPointInActiveModal(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        // The inventory's close button counts as outside its window, so inventory input closes the window from it as
        // from any click outside. Not while an item is carried: a click outside drops that item.
        !(_tab.CarriedSlot < 0 && _window.ActiveTab == PlayerModalTab.Inventory &&
            _input.TryHitTestModalCloseButton(mousePos, viewportWidth, viewportHeight)) &&
        _input.IsPointInActiveModal(mousePos, viewportWidth, viewportHeight);

    /// <inheritdoc/>
    public bool TryHitTestInventorySlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex) =>
        _tab.TryHitTestInventorySlot(mousePos, viewportWidth, viewportHeight, out slotIndex);

    /// <inheritdoc/>
    public InventoryDialogButton HitTestInventoryDialog(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        _tab.HitTestInventoryDialog(mousePos, viewportWidth, viewportHeight);
}
