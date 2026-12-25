// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Graphics.Scenes.Tests;

/// <summary>
/// A minimized or 0x0 window has no framebuffer: the director must not render any scene (no GL work at all) while
/// still updating them, and must render again once the window is restored.
/// </summary>
public sealed class SceneDirectorRenderGuardTests
{
    // Render never touches the batch itself; scenes do. A batch needs a GL context, so the tests pass a bare instance
    // and assert that no scene (hence no draw) is reached.
    private static readonly SpriteBatch s_batch = (SpriteBatch)RuntimeHelpers.GetUninitializedObject(typeof(SpriteBatch));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 720)]
    [InlineData(1280, 0)]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Disposed by SceneDirector")]
    public void Render_ZeroSizeWindow_RendersNoSceneAndTouchesNoDevice(int width, int height)
    {
        IGameWindow window = Window(width, height, minimized: false);
        using SceneDirector director = new(window, new Camera2D(800f, 600f));
        IScene scene = Substitute.For<IScene>();
        director.ChangeScene(scene);

        director.Render(s_batch, 0.016);

        scene.DidNotReceive().Render(Arg.Any<SceneContext>(), Arg.Any<SpriteBatch>(), Arg.Any<double>());
        _ = window.DidNotReceive().Device;
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Disposed by SceneDirector")]
    public void Render_MinimizedWindowWithStaleSize_RendersNoScene()
    {
        IGameWindow window = Window(1280, 720, minimized: true);
        using SceneDirector director = new(window, new Camera2D(800f, 600f));
        IScene scene = Substitute.For<IScene>();
        director.ChangeScene(scene);

        director.Render(s_batch, 0.016);

        scene.DidNotReceive().Render(Arg.Any<SceneContext>(), Arg.Any<SpriteBatch>(), Arg.Any<double>());
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Disposed by SceneDirector")]
    public void UpdateAndRender_MinimizedThenRestored_KeepsUpdatingAndRendersAgain()
    {
        IGameWindow window = Window(0, 0, minimized: true);
        using SceneDirector director = new(window, new Camera2D(800f, 600f));
        IScene scene = Substitute.For<IScene>();
        director.ChangeScene(scene);

        director.Update(0.016);
        director.Render(s_batch, 0.016);
        scene.Received(1).Update(Arg.Any<SceneContext>(), 0.016);
        scene.DidNotReceive().Render(Arg.Any<SceneContext>(), Arg.Any<SpriteBatch>(), Arg.Any<double>());

        window.IsMinimized.Returns(false);
        window.Width.Returns(1280);
        window.Height.Returns(720);
        director.Render(s_batch, 0.016);

        scene.Received(1).Render(Arg.Any<SceneContext>(), s_batch, 0.016);
    }

    private static IGameWindow Window(int width, int height, bool minimized)
    {
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(width);
        window.Height.Returns(height);
        window.IsMinimized.Returns(minimized);
        return window;
    }
}
