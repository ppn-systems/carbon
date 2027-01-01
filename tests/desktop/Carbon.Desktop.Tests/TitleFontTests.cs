// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Ui.Fonts;
using Carbon.Configuration.Ini;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The faces of titles: one wordmark for every language, and one atlas for equal stacks (ADR-023 D5).</summary>
public sealed class TitleFontTests
{
    private const string English = "[locale.en]\nname = English\nfonts = a.ttf@16\n";

    [Fact]
    public void Manifest_WithoutTheWordmark_IsRefusedAndSaysWhatIsMissing()
    {
        Action read = () => Read("[general]\ndefault = en\n" + English);

        read.Should().Throw<IniFormatException>().WithMessage("*[general]*wordmark = file@pixelSize*");
    }

    [Theory]
    [InlineData("wordmark")]
    [InlineData("fonts.wordmark")]
    public void Manifest_ALanguageThatNamesTheWordmark_IsRefused(string key)
    {
        Action read = () => Read("[general]\nwordmark = w.ttf@16\n" + English + key + " = b.ttf@16\n");

        read.Should().Throw<IniFormatException>().WithMessage($"*[locale.en] cannot name '{key}'*one face in every language*");
    }

    [Fact]
    public void Manifest_AWordmarkOfTwoFaces_IsRefused()
    {
        Action read = () => Read("[general]\nwordmark = w.ttf@16, x.ttf@16\n" + English);

        read.Should().Throw<IniFormatException>().WithMessage("*exactly one*");
    }

    [Fact]
    public void Wordmark_IsTheSameFaceForEveryLanguageOfTheManifest()
    {
        string directory = LocaleCatalog.TryFindDirectory(TestMachine.Resources) ?? throw new InvalidOperationException("resources/localization not found");
        Localizer localizer = new(LocaleCatalog.Load(directory));
        List<(string File, float PixelSize)> faces = [];

        foreach (LocaleInfo locale in localizer.Locales)
        {
            localizer.SetLanguage(locale.Code).Should().BeTrue();
            localizer.Wordmark.Should().NotBeNull();
            faces.Add((localizer.Wordmark!.File, localizer.Wordmark.PixelSize));
        }

        faces.Should().HaveCountGreaterThan(1).And.AllBeEquivalentTo(("cinzel_bold.ttf", 16f));
    }

    [Fact]
    public void StackCache_EqualStacksShareOneFont_DifferentOnesDoNot_AndTheSetFreesEachOnce()
    {
        List<ITexture> textures = [];
        FontStackCache cache = new();
        BitmapFont Get(params (string File, float Size)[] stack) =>
            cache.Get(Stack(stack), () => Font(textures));

        BitmapFont ui = Get(("inter.ttf", 16f));
        BitmapFont display = Get(("serif.ttf", 16f), ("inter.ttf", 16f));
        BitmapFont arcane = Get(("serif.ttf", 16f), ("inter.ttf", 16f));
        BitmapFont numeric = Get(("inter.ttf", 16f));
        BitmapFont otherSize = Get(("inter.ttf", 12f));
        BitmapFont otherOrder = Get(("inter.ttf", 16f), ("serif.ttf", 16f));

        arcane.Should().BeSameAs(display);
        numeric.Should().BeSameAs(ui);
        new[] { ui, display, otherSize, otherOrder }.Should().OnlyHaveUniqueItems();
        textures.Should().HaveCount(4, "four distinct stacks bake four atlases");

        GameFontSet set = new(ui, display, arcane, numeric, otherOrder, otherSize, numeric);
        cache.Release();
        cache.Dispose();
        textures.ForEach(t => t.DidNotReceive().Dispose());

        set.Dispose();
        textures.ForEach(t => t.Received(1).Dispose());
    }

    [Fact]
    public void StackCache_DisposedBeforeRelease_FreesWhatItBaked()
    {
        List<ITexture> textures = [];
        using (FontStackCache cache = new())
        {
            cache.Get(Stack(("a.ttf", 16f)), () => Font(textures));
            cache.Get(Stack(("b.ttf", 16f)), () => Font(textures));
            cache.Find(Stack(("c.ttf", 16f)), static () => null).Should().BeNull();
        }

        textures.Should().HaveCount(2);
        textures.ForEach(t => t.Received(1).Dispose());
    }

    private static LocaleManifest Read(string ini) => LocaleManifest.FromIni(IniDocument.Parse(ini));

    private static List<LocaleFontFace> Stack(params (string File, float Size)[] faces)
    {
        List<LocaleFontFace> stack = [];
        foreach ((string file, float size) in faces)
        {
            stack.Add(new LocaleFontFace { File = file, PixelSize = size });
        }

        return stack;
    }

    private static BitmapFont Font(List<ITexture> textures)
    {
        ITexture texture = Substitute.For<ITexture>();
        textures.Add(texture);
        return new BitmapFont("fake", new BitmapFontAtlas(texture, 1f), new FontMetrics(20f, 20f, 16f, 8f));
    }
}
