// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>The element classes of one <see cref="HudComposition"/> list, in its order.</summary>
internal static class HudLists
{
    public static Type[] Of(Func<HudComposition, HudElementView[]> list)
    {
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), new HudUiState());
        return [.. list(hud.Elements.Composition).Select(element => element.GetType())];
    }
}
