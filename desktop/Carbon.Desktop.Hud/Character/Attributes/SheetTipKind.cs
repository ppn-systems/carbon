// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>What of the sheet the pointer, or the keyboard's focus, rests on.</summary>
internal enum SheetTipKind : byte
{
    None = 0,
    Value = 1,
    Attribute = 2,
    Potential = 3,
    Power = 4,
}
