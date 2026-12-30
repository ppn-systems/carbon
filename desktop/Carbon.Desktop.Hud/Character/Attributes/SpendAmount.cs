// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>What the stepper of a <see cref="SpendDialog"/> shows; a dialog without one takes the default.</summary>
internal readonly record struct SpendAmount(int Value, int Minimum, int Maximum, string Text, string MaxLabel);
