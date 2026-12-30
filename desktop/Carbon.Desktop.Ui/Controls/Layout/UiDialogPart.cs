// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>What a point of a <see cref="UiConfirmDialog"/> is.</summary>
internal enum UiDialogPart : byte
{
    Outside = 0,
    Body = 1,
    Confirm = 2,
    Cancel = 3,
    Minus = 4,
    Plus = 5,
    Max = 6,
}
