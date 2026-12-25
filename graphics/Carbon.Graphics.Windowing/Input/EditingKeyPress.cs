// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Windowing.Input;

/// <summary>One press of an editing key.</summary>
/// <param name="Key">The key.</param>
/// <param name="Control">Whether Ctrl was held with it.</param>
public readonly record struct EditingKeyPress(EditingKey Key, bool Control = false);
