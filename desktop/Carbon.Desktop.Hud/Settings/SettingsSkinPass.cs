// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>What a page draws its skin with.</summary>
internal readonly record struct SettingsSkinPass(
    SpriteBatch SpriteBatch,
    NineSliceUiSkin Skin,
    Vector2? Mouse,
    ModPackIconCache? Icons = null,
    IGraphicsDevice? Device = null);
