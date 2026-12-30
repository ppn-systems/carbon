// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Reflection;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What every way of mixing two colours gives, byte for byte: a painter must not move by one step.</summary>
public sealed class ColourMixTests
{
    private const string Rendering = "Carbon.Desktop.Rendering.";
    private const string VectorArt = "Carbon.Desktop.VectorArt.";
    private const string Hud = "Carbon.Desktop.Hud.";

    private static readonly ColorRgba s_from = new(200, 40, 10, 90);
    private static readonly ColorRgba s_to = new(15, 230, 101, 220);

    // Red, green and blue after shares 0, 0.3, 0.5 and 1.
    private static readonly (byte R, byte G, byte B)[] s_cut = [(200, 40, 10), (144, 97, 37), (107, 135, 55), (15, 230, 101)];
    private static readonly (byte R, byte G, byte B)[] s_rounded = [(200, 40, 10), (144, 97, 37), (108, 135, 56), (15, 230, 101)];
    private static readonly (byte R, byte G, byte B)[] s_white = [(200, 40, 10), (216, 104, 83), (227, 147, 132), (255, 255, 255)];
    private static readonly float[] s_shares = [0f, 0.3f, 0.5f, 1f];

    [Theory]
    [InlineData(VectorArt + "Animation.Poses.Arrivals.ArrivalCurves", "Mix")]
    [InlineData(VectorArt + "Items.EnchantAura", "Lerp")]
    [InlineData(VectorArt + "Characters.FaceRenderer", "Mix")]
    [InlineData(Rendering + "World.Arenas.GroundRingPainter", "Mix")]
    [InlineData(Rendering + "World.Bosses.WorldBossOmen", "Mix")]
    [InlineData(Rendering + "World.Terrain.Cliffs.CliffRock", "Mix")]
    [InlineData(Rendering + "World.Weathering.PuddlePainter", "Toward")]
    [InlineData(Rendering + "Effects.Forge.SmithMath", "Blend")]
    [InlineData(Rendering + "Overlays.FightInstrument", "Mix")]
    public void Mix_KeepingTheFirstAlpha_GivesTheRecordedBytes(string type, string method) =>
        Check(type, method, s_cut, [90, 90, 90, 90]);

    [Theory]
    [InlineData(Rendering + "World.Terrain.TerrainSurface", "Lerp")]
    [InlineData(Hud + "Character.SkillGlyphRenderer", "Mix")]
    [InlineData(Hud + "Minimap.Land.ChunkBaker", "Lerp")]
    [InlineData(Rendering + "World.Underground.MotherlodePalette", "Mix")]
    [InlineData(Rendering + "World.Underground.SoulFlame", "Mix")]
    [InlineData(Rendering + "Effects.Moments.BreakthroughPainter", "Mix")]
    public void Mix_Opaque_GivesTheRecordedBytes(string type, string method) => Check(type, method, s_cut, [255, 255, 255, 255]);

    [Fact]
    public void Mix_AllChannels_GivesTheRecordedBytes() =>
        Check(Rendering + "World.Sky.CellColors", "Mix", s_cut, [90, 129, 155, 220]);

    [Fact]
    public void Mix_Rounded_GivesTheRecordedBytes()
    {
        Check(VectorArt + "Rendering.ShadeRamp", "Mix", s_rounded, [90, 90, 90, 90]);
        Check("Carbon.Desktop.Ui.Menu.MenuPalette", "Lerp", s_rounded, [90, 129, 155, 220]);
    }

    [Fact]
    public void Mix_TowardWhite_GivesTheRecordedBytes()
    {
        MethodInfo lighten = Find(Rendering + "World.Underground.MotherlodeSeam", "Lighten", typeof(ColorRgba), typeof(float));
        for (int i = 0; i < s_shares.Length; i++)
        {
            (byte r, byte g, byte b) = s_white[i];
            lighten.Invoke(null, [s_from, s_shares[i]]).Should().Be(new ColorRgba(r, g, b, 255));
        }
    }

    [Fact]
    public void Mix_WithAFixedShareOrTarget_GivesTheRecordedBytes()
    {
        Find(Rendering + "World.Terrain.Underground.MineStones", "Mix", typeof(ColorRgba), typeof(ColorRgba))
            .Invoke(null, [s_from, s_to]).Should().Be(new ColorRgba(79, 163, 69, 90));
        Find(Rendering + "World.Actors.ActContactEffects", "Mixed", typeof(ColorRgba), typeof(ColorRgba))
            .Invoke(null, [s_from, s_to]).Should().Be(new ColorRgba(107, 135, 55, 255));
        MethodInfo rank = Find(Hud + "Bounties.BountyRankSign", "Mix", typeof(ColorRgba), typeof(byte), typeof(float));
        rank.Invoke(null, [s_from, (byte)255, 0.3f]).Should().Be(new ColorRgba(216, 104, 83, 90));
        rank.Invoke(null, [s_from, (byte)0, 0.5f]).Should().Be(new ColorRgba(100, 20, 5, 90));
    }

    private static void Check(string type, string method, (byte R, byte G, byte B)[] expected, byte[] alpha)
    {
        MethodInfo mix = Find(type, method, typeof(ColorRgba), typeof(ColorRgba), typeof(float));
        for (int i = 0; i < s_shares.Length; i++)
        {
            (byte r, byte g, byte b) = expected[i];
            mix.Invoke(null, [s_from, s_to, s_shares[i]]).Should().Be(new ColorRgba(r, g, b, alpha[i]), "{0} at {1}", type, s_shares[i]);
        }
    }

    private static MethodInfo Find(string type, string method, params Type[] parameters)
    {
        Type[] anchors = [typeof(ArrivalCurves), typeof(CellColors), typeof(SkillGlyphRenderer), typeof(MenuPalette)];
        foreach (Type anchor in anchors)
        {
            if (anchor.Assembly.GetType(type) is { } found)
            {
                return found.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, parameters)!;
            }
        }

        throw new InvalidOperationException(type);
    }
}
