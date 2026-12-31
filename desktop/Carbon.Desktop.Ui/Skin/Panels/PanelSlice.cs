// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Ui.NineSlice;

namespace Carbon.Desktop.Ui.Skin.Panels;

/// <summary>Where a panel style's body and frame lie in the atlas, and the corners they keep.</summary>
internal readonly record struct PanelSlice(RectangleF Body, RectangleF Frame, NineSliceMargins Margins);
