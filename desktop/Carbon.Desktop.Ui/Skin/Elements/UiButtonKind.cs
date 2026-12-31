// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Skin.Elements;

/// <summary>What a window button does, which decides its colour.</summary>
public enum UiButtonKind
{
    /// <summary>An ordinary action.</summary>
    Secondary = 0,

    /// <summary>The action the window is for.</summary>
    Primary,

    /// <summary>An action that destroys or removes something.</summary>
    Danger,
}
