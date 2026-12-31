// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>The element classes of one <see cref="HudComposition"/> list, in its order.</summary>
internal static class HudLists
{
    public static Type[] Of(Func<HudComposition, HudElementView[]> list)
    {
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState());
        return [.. list(hud.Elements.Composition).Select(element => element.GetType())];
    }
}
