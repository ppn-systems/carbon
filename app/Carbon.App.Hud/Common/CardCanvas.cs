// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Common;

/// <summary>What an item card is painted with, in screen space.</summary>
internal readonly record struct CardCanvas(
    SpriteBatch SpriteBatch,
    GeometryBatch Geometry,
    NineSliceUiSkin Skin,
    GameFontSet Fonts,
    IVectorArtLibrary? Art,
    Matrix4x4 ScreenProj);
