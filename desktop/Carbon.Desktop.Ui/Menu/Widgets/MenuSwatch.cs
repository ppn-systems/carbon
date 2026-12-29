// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>The colour a choice of a <see cref="MenuPicker"/> stands for, with the band over it when it has one.</summary>
internal readonly record struct MenuSwatch(ColorRgba Fill, ColorRgba? Band);
