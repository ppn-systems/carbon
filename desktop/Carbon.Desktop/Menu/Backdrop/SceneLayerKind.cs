// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>How a layer of the title scene is drawn.</summary>
internal enum SceneLayerKind
{
    /// <summary>Drawn over what lies under it.</summary>
    Plain,

    /// <summary>The warm sky of dusk, fading out over the night sky.</summary>
    DuskStill,

    /// <summary>Light added to what lies under it.</summary>
    Light,

    /// <summary>Moves also on the low preset.</summary>
    Alive,

    /// <summary>The still things of the camp, from the art catalog.</summary>
    Scenery,

    /// <summary>The hero and the flame, from the art catalog.</summary>
    Figures,
}
