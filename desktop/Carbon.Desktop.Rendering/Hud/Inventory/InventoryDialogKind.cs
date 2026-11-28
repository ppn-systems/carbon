// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>Which inventory dialog is open.</summary>
public enum InventoryDialogKind : byte
{
    /// <summary>No dialog.</summary>
    None = 0,

    /// <summary>Choose how many units to split off a stack.</summary>
    Split = 1,

    /// <summary>Confirm dropping a valuable item on the ground.</summary>
    ConfirmDrop = 2,

    /// <summary>Confirm destroying an item permanently.</summary>
    ConfirmDestroy = 3,
}
