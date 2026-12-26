// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The GL calls of the world's post pass over frames that repeat, change and resize, against the recording of them: a
/// change of what the picture is made with is a change of the recording.
/// </summary>
public sealed class RecordedPostPassTests
{
    private static readonly ColorGrade s_noon = new(new Vector3(0.004f, 0.008f, 0.016f), new Vector3(0.97f, 0.98f, 0.98f), 1.10f, 0.88f, 0.30f);
    private static readonly ColorGrade s_night = new(new Vector3(0.012f, 0.020f, 0.055f), new Vector3(0.88f, 0.95f, 1.08f), 1.08f, 0.66f, 0.55f);
    private static readonly Vector3 s_day = new(1f, 1f, 1f);
    private static readonly Vector3 s_dark = new(0.21f, 0.24f, 0.42f);

    [Fact]
    public void PostPass_FramesThatRepeatChangeAndResize_MakeTheRecordedCalls()
    {
        (PassGl pass, GL gl) = PassGl.Create();
        using GraphicsDevice device = new(gl);
        PostPassPlan high = PostPassPlan.For(GraphicsQuality.High);
        PostPassPlan medium = PostPassPlan.For(GraphicsQuality.Medium);

        using (WorldPostPipeline post = new(device))
        {
            Frame(pass, post, "noon, no lights", in high, in s_noon, s_day, 1280, 720, 1, lights: false);
            Frame(pass, post, "the same again", in high, in s_noon, s_day, 1280, 720, 1, lights: false);
            Frame(pass, post, "night with lights", in high, in s_night, s_dark, 1280, 720, 1, lights: true);
            Frame(pass, post, "the same again", in high, in s_night, s_dark, 1280, 720, 1, lights: true);
            Frame(pass, post, "resized", in high, in s_night, s_dark, 800, 600, 1, lights: true);
            Frame(pass, post, "pixel art", in high, in s_night, s_dark, 800, 600, 3, lights: true);
            Frame(pass, post, "pixel art again", in high, in s_night, s_dark, 800, 600, 3, lights: true);
            Frame(pass, post, "pixel art, no lights", in high, in s_noon, s_day, 800, 600, 3, lights: false);
            Frame(pass, post, "full resolution after pixel art", in high, in s_noon, s_day, 800, 600, 1, lights: false);
            Frame(pass, post, "medium", in medium, in s_night, s_dark, 800, 600, 1, lights: true);
            Frame(pass, post, "no viewport", in medium, in s_night, s_dark, 0, 0, 1, lights: true);
            pass.Note("dispose");
        }

        Recording("postpass.txt", pass.ToString());
    }

    private static void Frame(
        PassGl pass,
        WorldPostPipeline post,
        string name,
        in PostPassPlan plan,
        in ColorGrade grade,
        Vector3 ambient,
        int width,
        int height,
        int pixelScale,
        bool lights)
    {
        pass.Note(name);
        post.BeginScene(in plan, width, height, pixelScale, new Vector4(0.1f, 0.2f, 0.3f, 1f));
        if (lights)
        {
            post.BeginLightMap(ambient);
        }

        post.Composite(in plan, in grade, ambient, width, height, pixelScale, lights);
    }

    private static void Recording(string name, string actual)
    {
        using Stream stream = typeof(RecordedPostPassTests).Assembly
            .GetManifestResourceStream($"Carbon.Desktop.Tests.Recorded.{name}")
            ?? throw new InvalidOperationException($"No recording {name}. The calls:\n{actual}");
        using StreamReader reader = new(stream);
        string expected = reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
        if (Environment.GetEnvironmentVariable("CARBON_RECORD_OUT") is { Length: > 0 } folder)
        {
            File.WriteAllText(Path.Combine(folder, name), actual);
        }

        actual.Should().Be(expected, "the post pass must ask the driver for the same as before");
    }
}
