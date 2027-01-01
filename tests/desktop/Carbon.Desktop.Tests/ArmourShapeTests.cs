// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Characters.Armor;
using Carbon.App.VectorArt.Compilation.World;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Painting;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Armour is told apart by its shape: in solid black, at game size.</summary>
public sealed class ArmourShapeTests
{
    // One art pixel at 900p, in design units.
    private const float Cell = 1.5f;

    private static readonly ArmourStyle[] s_heads =
        [ArmourStyle.Cap, ArmourStyle.Hood, ArmourStyle.Greathelm, ArmourStyle.Crown, ArmourStyle.Circlet, ArmourStyle.Horned, ArmourStyle.Chitin];

    private static readonly ArmourStyle[] s_chests =
        [ArmourStyle.Tunic, ArmourStyle.Jerkin, ArmourStyle.Cuirass, ArmourStyle.Scale, ArmourStyle.Robe];

    private static readonly ArmourStyle[] s_legs = [ArmourStyle.Wrap, ArmourStyle.Greaves, ArmourStyle.Plate, ArmourStyle.Skirt, ArmourStyle.Apron];

    private static readonly ArmourStyle[] s_feet = [ArmourStyle.Shoe, ArmourStyle.TallBoot, ArmourStyle.Sabaton];

    [Fact]
    public void Heads_EveryStyle_HasItsOwnOutline() => ShouldAllDiffer(s_heads, s => Outline(HeadArmorModels.Of(s, RigView.Front), HeadArmorModels.Of(s, RigView.Side)));

    [Fact]
    public void Chests_EveryStyle_HasItsOwnOutline() => ShouldAllDiffer(s_chests, s => Outline(TorsoArmorModels.Of(s, RigView.Front), TorsoArmorModels.Shoulder(s)));

    [Fact]
    public void Legs_EveryStyle_HasItsOwnOutline() => ShouldAllDiffer(s_legs, s => Outline(LegArmorModels.Leg(s), []));

    [Theory]
    [InlineData("chitin_greaves", "Greaves")]
    [InlineData("crystal_leggings", "Skirt")]
    [InlineData("stormscale_legguards", "Apron")]
    public void Legs_OfOneCutEach(string item, string style)
    {
        string file = Path.Combine(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!, "items", item + ".cvg.json");

        ItemArtCompiler.Compile(file).ArmorStyle.ToString().Should().Be(style);
    }

    [Fact]
    public void Feet_EveryStyle_HasItsOwnOutline() => ShouldAllDiffer(s_feet, s => Outline(LegArmorModels.Foot(s, RigView.Front), LegArmorModels.Foot(s, RigView.Side)));

    // A part is filled as a fan from its first point: every triangle of that fan has to turn the same way. The chests are
    // not held to it: parts of the jerkin and the scale coat still spill over their notches.
    [Fact]
    public void EveryPart_FillsWhatItOutlines()
    {
        List<string> spilling = [];
        foreach (RigView view in new[] { RigView.Front, RigView.Side, RigView.Back })
        {
            foreach (ArmourStyle style in s_heads)
            {
                Spilling(HeadArmorModels.Of(style, view), $"head {style} {view}", spilling);
            }

            foreach (ArmourStyle style in s_legs)
            {
                Spilling(LegArmorModels.Leg(style), $"leg {style}", spilling);
            }

            foreach (ArmourStyle style in s_feet)
            {
                Spilling(LegArmorModels.Foot(style, view), $"foot {style} {view}", spilling);
            }
        }

        spilling.Distinct().Should().BeEmpty();
    }

    [Fact]
    public void ShippedArmour_EveryPiece_NamesAStyle()
    {
        string items = Path.Combine(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!, "items");
        foreach (string file in Directory.GetFiles(items, "*.cvg.json"))
        {
            string json = File.ReadAllText(file);
            if (json.Contains("\"armorVisual\"", StringComparison.Ordinal))
            {
                json.Should().Contain("\"style\"", Path.GetFileName(file));
            }
        }
    }

    [Fact]
    public void Compile_AnUnknownStyle_IsRejected()
    {
        string file = Path.Combine(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!, "items", "iron_helmet.cvg.json");
        string odd = Path.Combine(Path.GetTempPath(), $"odd_hat_{Guid.NewGuid():N}.cvg.json");
        File.WriteAllText(odd, File.ReadAllText(file).Replace("\"greathelm\"", "\"tricorn\"", StringComparison.Ordinal));
        try
        {
            Action compile = () => ItemArtCompiler.Compile(odd);

            compile.Should().Throw<InvalidDataException>().WithMessage("*tricorn*");
        }
        finally
        {
            File.Delete(odd);
        }
    }

    [Fact]
    public void PieceOutline_IsTheDarkInk_WhateverTheForgeLevel() =>
        ArmorFinish.PieceOutline(0f).Should().Be(RigInk.Outline);

    [Theory]
    [InlineData((ushort)18, 0xA6, 0x1E, 0x2B)]
    [InlineData((ushort)14, 0x8A, 0x4B, 0x22)]
    public void Cape_Colour_IsTheItemsOrThePlainRed(ushort chest, int r, int g, int b) =>
        CapeRenderer.Colours(chest, HeroArt.Library).Main.Should().Be(new ColorRgba((byte)r, (byte)g, (byte)b, 255));

    private static void Spilling(ReadOnlySpan<RigPart> parts, string name, List<string> spilling)
    {
        for (int index = 0; index < parts.Length; index++)
        {
            Vector2[] points = parts[index].Points;
            bool left = false;
            bool right = false;
            for (int i = 1; i < points.Length - 1; i++)
            {
                Vector2 a = points[i] - points[0];
                Vector2 b = points[i + 1] - points[0];
                float turn = (a.X * b.Y) - (a.Y * b.X);
                left |= turn > 1e-3f;
                right |= turn < -1e-3f;
            }

            if (left && right)
            {
                spilling.Add($"{name}, part {index}");
            }
        }
    }

    private static HashSet<(int, int)> Outline(ReadOnlySpan<RigPart> first, ReadOnlySpan<RigPart> second)
    {
        HashSet<(int, int)> cells = [];
        Fill(first, 0, cells);
        Fill(second, 100, cells);
        return cells;
    }

    // Marks the grid cells whose centre lies inside an outlined part.
    private static void Fill(ReadOnlySpan<RigPart> parts, int column, HashSet<(int, int)> cells)
    {
        foreach (RigPart part in parts)
        {
            if (!part.Outlined)
            {
                continue;
            }

            for (int x = -20; x < 20; x++)
            {
                for (int y = -40; y < 30; y++)
                {
                    if (Inside(part.Points, new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell)))
                    {
                        cells.Add((column + x, y));
                    }
                }
            }
        }
    }

    private static bool Inside(Vector2[] polygon, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if ((polygon[i].Y > p.Y) != (polygon[j].Y > p.Y)
                && p.X < ((polygon[j].X - polygon[i].X) * (p.Y - polygon[i].Y) / (polygon[j].Y - polygon[i].Y)) + polygon[i].X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static void ShouldAllDiffer(ArmourStyle[] styles, Func<ArmourStyle, HashSet<(int, int)>> outline)
    {
        for (int i = 0; i < styles.Length; i++)
        {
            for (int j = i + 1; j < styles.Length; j++)
            {
                HashSet<(int, int)> difference = outline(styles[i]);
                difference.SymmetricExceptWith(outline(styles[j]));
                difference.Count.Should().BeGreaterThanOrEqualTo(3, $"{styles[i]} and {styles[j]} differ by shape");
            }
        }
    }
}
