// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Inventory;

/// <summary>
/// One player inventory slot command, run on the tick by <see cref="InventoryService.Execute"/>.
/// <see cref="ExpectedItemId"/> binds the command to the item the client saw in <see cref="SlotA"/> (<c>0</c> = unchecked).
/// </summary>
internal readonly record struct InventorySlotCommand(
    InventorySlotCommandKind Kind,
    ushort SlotA,
    ushort SlotB = 0,
    int Quantity = 0,
    ushort ExpectedItemId = 0);
