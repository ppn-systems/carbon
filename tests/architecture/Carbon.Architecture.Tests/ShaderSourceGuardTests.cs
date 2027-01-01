// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// One shader source serves both OpenGL profiles (ADR-221 D6): a source holds no version, every sampler type has a
/// precision in the ES header, and the screenshot tool links every program.
/// </summary>
public sealed partial class ShaderSourceGuardTests
{
    // The one place that writes a version.
    private const string Rules = "graphics/Carbon.Graphics.OpenGL/Device/GraphicsProfileRules.cs";

    private const string Check = "tools/screenshots/Carbon.ScreenshotTool/ShaderCheck.cs";

    private static readonly string[] s_areas = ["graphics", "app", "desktop", "tools"];

    [Fact]
    public void Sources_HoldNoVersion()
    {
        List<string> violations = [.. Sources().Where(static source => HoldsVersion(source.Path, source.Text)).Select(static source => source.Path)];

        Violations.ShouldBeEmpty(violations, $"a shader source holds no version: {Rules} writes it from the profile");
    }

    [Fact]
    public void SamplerTypes_HaveAPrecisionInTheEsHeader()
    {
        string rules = File.ReadAllText(Path.Combine(RepositoryLayout.Root, Rules));
        List<string> violations = [.. Sources()
            .SelectMany(source => Samplers(source.Text).Where(type => !Declares(rules, type)).Select(type => $"{source.Path}: {type}"))];

        Violations.ShouldBeEmpty(violations, $"ES samples in lowp unless told: declare the type highp in {Rules}");
    }

    [Fact]
    public void EveryProgram_IsLinkedByTheShaderCheck()
    {
        string check = File.ReadAllText(Path.Combine(RepositoryLayout.Root, Check));
        List<string> sources = [.. Sources().Where(static source => HoldsStage(source.Text)).Select(static source => source.Path)];

        sources.Should().NotBeEmpty("the scan must find the shader sources");
        Violations.ShouldBeEmpty(
            [.. sources.Where(path => !Uses(check, path))],
            $"add the program to {Check}, so that CI links it in both profiles");
    }

    [Fact]
    public void Rules_FindAViolation()
    {
        HoldsVersion("app/Carbon.App.Rendering/A.cs", "    #version 330 core").Should().BeTrue();
        HoldsVersion(Rules, "#version 300 es").Should().BeFalse();
        Samplers("uniform sampler2D uA;\nuniform highp usampler3D uB;").Should().Equal("sampler2D", "usampler3D");
        Declares("precision highp sampler2D;", "usampler2D").Should().BeFalse();
        const string check = "using Carbon.Graphics.Batching.Shaders;\n// Sprite.\n(nameof(BuiltinShaders) + \" sprite\", BuiltinShaders.CreateSpriteShader),\nnew CompositeShader(device)";
        Uses(check, "graphics/A/BuiltinShaders.cs").Should().BeTrue();
        Uses(check, "app/A/CompositeShader.Draw.cs").Should().BeTrue();
        Uses(check, "app/A/Sprite.cs").Should().BeFalse("the name is only a part of other words, or stands in a comment");
        Uses(check, "app/A/Shader.cs").Should().BeFalse();
        Uses(check, "app/A/Batching.cs").Should().BeFalse("a namespace builds nothing");
        HoldsStage("        void main()\n        {").Should().BeTrue();
        HoldsStage("public static void Main()").Should().BeFalse();
    }

    private static IEnumerable<(string Path, string Text)> Sources() => s_areas
        .SelectMany(RepositoryLayout.ScannedFiles)
        .Where(static file => file.EndsWith(".cs", StringComparison.Ordinal) && File.Exists(Path.Combine(RepositoryLayout.Root, file)))
        .Select(static file => (file, File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))));

    private static bool HoldsVersion(string file, string text) =>
        !string.Equals(file, Rules, StringComparison.Ordinal) && text.Contains("#version", StringComparison.Ordinal);

    private static IEnumerable<string> Samplers(string text) => SamplerUniform().Matches(text).Select(static match => match.Groups[1].Value);

    private static bool Declares(string rules, string sampler) => rules.Contains($"precision highp {sampler};", StringComparison.Ordinal);

    // The check builds the type the file declares: comments, usings and longer names that hold its name do not count.
    private static bool Uses(string check, string file)
    {
        string type = Regex.Escape(Path.GetFileName(file).Split('.')[0]);
        return Regex.IsMatch(NotCode().Replace(check, string.Empty), $@"\bnameof\({type}\)|\bnew\s+{type}\(|\b{type}\.");
    }

    private static bool HoldsStage(string text) => StageEntry().IsMatch(text);

    [GeneratedRegex(@"^\s*(?://|using |namespace ).*$", RegexOptions.Multiline)]
    private static partial Regex NotCode();

    [GeneratedRegex(@"\buniform\s+(?:(?:lowp|mediump|highp)\s+)?([iu]?sampler\w+)")]
    private static partial Regex SamplerUniform();

    // The entry point of a stage stands alone on its line, inside a literal.
    [GeneratedRegex(@"^\s*void main\(\)", RegexOptions.Multiline)]
    private static partial Regex StageEntry();
}
