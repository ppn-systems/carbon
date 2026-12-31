// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Ui.Menu.Widgets.Emblems;

/// <summary>
/// Visual classification of a mod or resource-pack row inside the 2-column Minecraft-style picker.
/// </summary>
internal enum ModPackEmblemKind
{
    /// <summary>Locally discovered community mod pack (<c>mods/</c>).</summary>
    Local = 0,

    /// <summary>Locked mod pack streamed from the currently connected server.</summary>
    ServerSynced = 1,

    /// <summary>Built-in Carbon engine baseline pack pinned at lowest priority.</summary>
    DefaultCarbon = 2,
}
