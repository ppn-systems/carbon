// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Controls.Text;

/// <summary>Decides whether a field takes a typed letter, and in which form.</summary>
public delegate bool TextLetterFilter(char typed, out char accepted);
