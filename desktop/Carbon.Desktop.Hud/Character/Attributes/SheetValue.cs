// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>One value of the sheet: its group, its words, how it is written and what its tip says.</summary>
internal sealed record SheetValue(SheetGroup Group, string LabelKey, Func<SheetReading, string> Write, Func<SheetReading, string> Tip);
