// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Menu.Widgets;
using System.Numerics;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>What a page draws its geometry with.</summary>
internal readonly record struct SettingsGeometryPass(
    GeometryBatch Geometry,
    BitmapFont Font,
    Vector2? Mouse,
    ModPackIconCache? Icons = null,
    IGraphicsDevice? Device = null);
