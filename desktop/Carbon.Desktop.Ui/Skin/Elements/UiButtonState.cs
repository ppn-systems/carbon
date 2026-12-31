// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Skin.Elements;

/// <summary>How a window button is drawn this frame.</summary>
public enum UiButtonState
{
    /// <summary>At rest.</summary>
    Normal = 0,

    /// <summary>Under the cursor.</summary>
    Hover,

    /// <summary>Under the cursor with the left button held.</summary>
    Pressed,

    /// <summary>Cannot be used.</summary>
    Disabled,
}
