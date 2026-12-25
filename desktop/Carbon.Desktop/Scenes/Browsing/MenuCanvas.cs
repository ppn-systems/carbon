// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>What a page draws with besides the batches: the skin, the canvas size and the clock.</summary>
internal readonly record struct MenuCanvas(NineSliceUiSkin? Skin, int Width, int Height, float Time);
