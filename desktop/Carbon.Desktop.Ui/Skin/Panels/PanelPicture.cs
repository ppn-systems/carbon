// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Ui.NineSlice;

namespace Carbon.Desktop.Ui.Skin.Panels;

/// <summary>The picture a panel style is drawn from and the corners it keeps; styles of one file share the image.</summary>
internal readonly record struct PanelPicture(PanelImage Image, NineSliceMargins Margins);
