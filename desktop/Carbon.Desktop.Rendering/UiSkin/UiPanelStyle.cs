// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.UiSkin;

/// <summary>
/// Semantic nine-slice panel silhouettes loaded from <c>resources/ui/panels/</c>.
/// </summary>
public enum UiPanelStyle
{
    /// <summary>Ornate corner-bracketed frame (<c>ornate_window.png</c>, downsampled 2x) for top-level dialogs.</summary>
    OrnateWindow = 0,

    /// <summary>Clean crisp bevel card (<c>bevel_panel.png</c>, downsampled 2x) for HUD panels and inspection panes.</summary>
    DoubleCard = 1,

    /// <summary>Clean bevel button (<c>bevel_panel.png</c>, downsampled 2x) with unobstructed interior for centered text.</summary>
    Button = 2,

    /// <summary>Clean crisp equipment/hotbar/bag socket (<c>bevel_panel.png</c>, downsampled 2x).</summary>
    Slot = 3,

    /// <summary>Crisp thin inset box (<c>bevel_panel.png</c>, downsampled 2x) for text fields, tooltips, and badges.</summary>
    Inset = 4,

    /// <summary>Ornate highlight frame (<c>ornate_highlight.png</c>, downsampled 2x) for featured boss/target cards.</summary>
    OrnateHighlight = 5,
}
