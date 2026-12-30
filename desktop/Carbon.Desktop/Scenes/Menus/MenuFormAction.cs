// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Scenes.Menus;

/// <summary>What a frame of a menu form or question asks its scene to do.</summary>
internal enum MenuFormAction : byte
{
    None = 0,
    Cancel = 1,
    Submit = 2,
}
