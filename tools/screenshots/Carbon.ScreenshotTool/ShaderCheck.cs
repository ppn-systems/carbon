// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Rendering.PostProcessing;
using Carbon.App.Rendering.World.Terrain;
using Carbon.Graphics.Batching.Shaders;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Silk.Window;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Compiles and links every program of the game with the driver, in the profile of <c>CARBON_GL_PROFILE</c>
/// (<c>--shaders</c>; CI runs it once in each profile from <c>smoke.sh</c>, as a process opens one window). A new program
/// is added to <see cref="s_programs"/> (<c>ShaderSourceGuardTests</c>).
/// </summary>
internal static class ShaderCheck
{
    private static readonly (string Name, Func<IGraphicsDevice, IDisposable> Create)[] s_programs =
    [
        (nameof(BuiltinShaders) + " sprite", BuiltinShaders.CreateSpriteShader),
        (nameof(BuiltinShaders) + " colour", BuiltinShaders.CreateColorShader),
        (nameof(TerrainShader), TerrainShader.Create),
        (nameof(CompositeShader), static device => new CompositeShader(device)),
    ];

    /// <summary>Runs the check; 0 when every program linked in a context of <paramref name="profile"/>.</summary>
    public static int Run(GraphicsProfile profile)
    {
        List<string> failures = [];
        Check(profile, failures);
        foreach (string failure in failures)
        {
            Console.Error.WriteLine($"shaders: {failure}");
        }

        return failures.Count == 0 ? 0 : 1;
    }

    private static void Check(GraphicsProfile profile, List<string> failures)
    {
        using GameWindow window = new(new WindowSettings { Title = "Carbon shader check", IsVSyncEnabled = false, Profile = profile });
        bool ran = false;
        window.Load += w =>
        {
            ran = true;
            string version = w.Device.Capabilities.Version;

            // A driver may hand out another context than the one asked for; that check would prove nothing.
            if (version.StartsWith("OpenGL ES", StringComparison.Ordinal) != (profile == GraphicsProfile.Es30))
            {
                failures.Add($"{profile}: the context is '{version}'");
            }

            foreach ((string name, Func<IGraphicsDevice, IDisposable> create) in s_programs)
            {
                try
                {
                    create(w.Device).Dispose();
                    Console.WriteLine($"shaders: {profile}: {name} linked ({version})");
                }
                catch (InvalidOperationException ex)
                {
                    failures.Add($"{profile}: {name}: {ex.Message}");
                }
            }

            w.Close();
        };

        window.Run();
        if (!ran)
        {
            failures.Add($"{profile}: the window never loaded");
        }
    }
}
