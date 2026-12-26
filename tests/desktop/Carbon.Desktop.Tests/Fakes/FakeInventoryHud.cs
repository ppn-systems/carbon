// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// Screen-free stand-in for the HUD's inventory modal: slot <c>i</c> sits at <see cref="SlotAt"/>, dialog buttons
/// at <see cref="DialogButtonAt"/>, and anything with a negative Y is outside the modal window. The dialog state
/// is the real <see cref="InventoryDialogState"/>.
/// </summary>
internal sealed class FakeInventoryHud : IInventoryInputHud
{
    public CharacterMarks Marks { get; } = new();

    public static readonly Vector2 OutsideModal = new(400f, -50f);
    public static readonly Vector2 EmptyModalArea = new(900f, 600f);

    public bool IsPlayerWindowOpen { get; private set; } = true;

    public void ClosePlayerWindow() => this.IsPlayerWindowOpen = false;

    public int CarriedInventorySlot { get; set; } = -1;

    public InventoryDialogState InventoryDialog { get; } = new();

    public List<string> Notifications { get; } = [];

    public static Vector2 SlotAt(int slot) => new(10f + (slot * 20f), 100f);

    public static Vector2 DialogButtonAt(InventoryDialogButton button) => new(100f * (int)button, 400f);

    public void PushNotification(string message, NoticeTone tone = NoticeTone.Info) => this.Notifications.Add(message);

    public bool IsPointInActiveModal(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        this.IsPlayerWindowOpen && mousePos.Y >= 0f;

    public bool TryHitTestInventorySlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        slotIndex = 0;
        if (!this.IsPlayerWindowOpen || mousePos.Y != 100f)
        {
            return false;
        }

        float index = (mousePos.X - 10f) / 20f;
        if (index < 0f || index != (int)index || index >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        slotIndex = (ushort)index;
        return true;
    }

    public InventoryDialogButton HitTestInventoryDialog(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (mousePos.Y != 400f)
        {
            return InventoryDialogButton.None;
        }

        int value = (int)(mousePos.X / 100f);
        return value is >= 1 and <= 5 ? (InventoryDialogButton)value : InventoryDialogButton.None;
    }
}
