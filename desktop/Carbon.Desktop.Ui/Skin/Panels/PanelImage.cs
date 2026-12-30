// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Skin.Panels;

/// <summary>A UI panel cut into its body mask and frame art (RGBA8, <paramref name="Width"/> × <paramref name="Height"/>).</summary>
internal sealed record PanelImage(int Width, int Height, byte[] Body, byte[] Frame);
