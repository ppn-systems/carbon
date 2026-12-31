// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// One way from a position to the grid (prompt 408): engine and server ask <c>TileSpace</c> for the tile of a position,
/// the middle of a tile and the chunk of a position, and <c>TileKey</c> for a tile as one number. A place that must keep
/// its own arithmetic is listed below, as it is written, with the reason.
/// </summary>
public sealed partial class TileArithmeticGuardTests
{
    private const string Remedy =
        "use TileSpace.TileOf, TileSpace.Middle, TileSpace.ChunkOf or TileKey.Pack, or list the place with its reason in this guard";

    /// <summary>The two files that hold the arithmetic.</summary>
    private static readonly string[] s_homes = ["engine/Carbon.Maps/Data/TileSpace.cs", "engine/Carbon.Maps/Data/TileKey.cs"];

    /// <summary>The places that keep their own arithmetic: the file, the expression as written and the reason.</summary>
    private static readonly (string File, string Expression, string Reason)[] s_kept =
    [
        ("engine/Carbon.Creatures/Spawning/AnchorIndex.cs",
            "((ulong)(uint)x << 32) | (uint)y",
            "a cell of its own hash grid, mixed into a hash, not a tile"),
        ("engine/Carbon.Creatures/Systems/BossLairSystem.cs",
            "MathF.Floor(at.X / chunk)",
            "its lair source tells a chunk's size in world units and no tile size"),
        ("engine/Carbon.Creatures/Systems/BossLairSystem.cs",
            "MathF.Floor(at.Y / chunk)",
            "its lair source tells a chunk's size in world units and no tile size"),
        ("engine/Carbon.Creatures/Systems/BossLairSystem.cs",
            "MathF.Floor(anchors[i].X / chunk)",
            "its lair source tells a chunk's size in world units and no tile size"),
        ("engine/Carbon.Creatures/Systems/BossLairSystem.cs",
            "MathF.Floor(anchors[i].Y / chunk)",
            "its lair source tells a chunk's size in world units and no tile size"),
        ("engine/Carbon.Maps/Data/TileCircle.cs",
            "(radius + 0.5f) * tileSize",
            "a reach of some tiles and a half, not the middle of a tile"),
        ("engine/Carbon.Maps/Generators/CavernWorldGenerator.cs",
            "((long)cellX << 32) | (uint)cellY",
            "a cell of the cavern grid, not a tile"),
        ("engine/Carbon.Maps/Landmarks/PointOfInterestResolver.cs",
            "((long)siteX << 32) | (uint)siteY",
            "a site of the landmark grid, not a tile"),
        ("engine/Carbon.Maps/Streaming/BuildingCollision.cs",
            "MathF.Floor((position.X - radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/BuildingCollision.cs",
            "MathF.Floor((position.X + radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/BuildingCollision.cs",
            "MathF.Floor((position.Y - radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/BuildingCollision.cs",
            "MathF.Floor((position.Y + radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/CliffLipCollision.cs",
            "MathF.Floor((position.X - radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/CliffLipCollision.cs",
            "MathF.Floor((position.X + radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/CliffLipCollision.cs",
            "MathF.Floor((position.Y - radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/CliffLipCollision.cs",
            "MathF.Floor((position.Y + radius + cliffH) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/GroundCollision.cs",
            "MathF.Floor((position.X - radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/GroundCollision.cs",
            "MathF.Floor((position.X + radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/GroundCollision.cs",
            "MathF.Floor((position.Y - radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Maps/Streaming/GroundCollision.cs",
            "MathF.Floor((position.Y + radius) / _tileSize)",
            "the first and last tile of a radius"),
        ("engine/Carbon.Simulation/Spatial/CellCoord.cs",
            "((ulong)(uint)this.X << 32) | (uint)this.Y",
            "a cell of the spatial grid; Carbon.Simulation does not reference Carbon.Maps"),
        ("server/Carbon.Application/World/Admin/Acts/AdminSummons.cs",
            "(tileX + 0.5f) * tileSize",
            "the admin's tile is a float and may name a point between two tiles"),
        ("server/Carbon.Application/World/Admin/Acts/AdminSummons.cs",
            "(tileY + 0.5f) * tileSize",
            "the admin's tile is a float and may name a point between two tiles"),
        ("server/Carbon.Application/World/Admin/Navigation/WorldAdminNavigationService.cs",
            "(tileX + 0.5f) * _tileSize",
            "the admin's tile is a float and may name a point between two tiles"),
        ("server/Carbon.Application/World/Admin/Navigation/WorldAdminNavigationService.cs",
            "(tileY + 0.5f) * _tileSize",
            "the admin's tile is a float and may name a point between two tiles"),
        ("server/Carbon.Application/World/Admin/Navigation/DebugSpawnResolver.cs",
            "MathF.Floor(from.X / (float)PointOfInterestResolver.SiteSize)",
            "the landmark site of a place already counted in tiles"),
        ("server/Carbon.Application/World/Admin/Navigation/DebugSpawnResolver.cs",
            "MathF.Floor(from.Y / (float)PointOfInterestResolver.SiteSize)",
            "the landmark site of a place already counted in tiles"),
        ("server/Carbon.Application/World/WorldBoss/Spawning/WorldBossSpotSearch.cs",
            "MathF.Floor((origin.X / tileSize) + (MathF.Cos(angle) * tiles))",
            "a step counted in tiles from a point; summing in world units first would round otherwise"),
        ("server/Carbon.Application/World/WorldBoss/Spawning/WorldBossSpotSearch.cs",
            "MathF.Floor((origin.Y / tileSize) + (MathF.Sin(angle) * tiles))",
            "a step counted in tiles from a point; summing in world units first would round otherwise"),
    ];

    [Fact]
    public void EngineAndServer_AskOneFunctionForTilesAndKeys() =>
        Violations.ShouldBeEmpty(
            Found().Where(found => !s_kept.Any(kept => kept.File == found.File && kept.Expression == found.Expression))
                .Select(found => $"{found.File}:{found.Line}: {found.Expression}"),
            Remedy);

    [Fact]
    public void KeptList_NamesOnlyPlacesThatStillStandAndSaysWhy()
    {
        List<(string File, int Line, string Expression)> found = [.. Found()];
        Violations.ShouldBeEmpty(
            s_kept.Where(kept => kept.Reason.Length == 0 || !found.Any(f => f.File == kept.File && f.Expression == kept.Expression))
                .Select(kept => $"{kept.File}: {kept.Expression}"),
            "an entry that is no longer needed is removed from the list, and every entry has a reason");
    }

    [Theory]
    [InlineData("int x = (int)MathF.Floor(position.X / tileSize);")]
    [InlineData("int x = (int)MathF.Floor(position.X / _world.TileSize);")]
    [InlineData("int x = (int)float.Floor(position.X / tile);")]
    [InlineData("int x = (int)Math.Floor(position.X / (double)tileSize);")]
    [InlineData("int x = (int)MathF.Floor(position.X * invTile);")]
    [InlineData("int x = (int)(position.X / _tileSize);")]
    [InlineData("int x = (int)MathF.Floor(left.X / MathF.Max(1f, source.TileSize));")]
    [InlineData("int c = (int)MathF.Floor(min.X / chunkSizeWorld);")]
    [InlineData("int x = (int)MathF.Floor(from.X / size);")]
    [InlineData("int c = Chunk2D.ToChunkCoord(TileSpace.TileOf(position.X, tileSize));")]
    [InlineData("Vector2 m = new((tileX + 0.5f) * tileSize, y);")]
    [InlineData("float m = _tileSize * (0.5f + tileX);")]
    [InlineData("float m = (sx * _tileSize) + (_tileSize * 0.5f);")]
    [InlineData("Vector2 m = new Vector2(x + 0.5f, y + 0.5f) * tileSize;")]
    [InlineData("long k = ((long)x << 32) | (uint)y;")]
    [InlineData("ulong k = ((ulong)(uint)tileX << 32) | (uint)tileY;")]
    [InlineData("ulong k = (uint)tileY | ((ulong)(uint)tileX << 32);")]
    public void Rule_WhenTheArithmeticIsWrittenByHand_ReportsIt(string statement) =>
        Find($"class C {{ void M() {{ {statement} }} }}").Should().ContainSingle();

    [Theory]
    [InlineData("var t = TileSpace.TileOf(position, tileSize);")]
    [InlineData("float reach = (radius + 0.25f) * tileSize;")]
    [InlineData("float tiles = Vector2.Distance(a, b) / tileSize;")]
    [InlineData("int day = (int)MathF.Floor(hours / 24f);")]
    [InlineData("float minX = tx * _tileSize;")]
    [InlineData("ulong entity = ((ulong)(uint)eater.Generation << 32) | (uint)eater.Id;")]
    [InlineData("ulong target = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);")]
    public void Rule_WhenItIsSomethingElse_ReportsNothing(string statement) =>
        Find($"class C {{ void M() {{ {statement} }} }}").Should().BeEmpty();

    private static IEnumerable<(string File, int Line, string Expression)> Found() =>
        RepositoryLayout.TrackedFiles("engine").Concat(RepositoryLayout.TrackedFiles("server"))
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) && !s_homes.Contains(file, StringComparer.Ordinal))
            .Where(file => File.Exists(Path.Combine(RepositoryLayout.Root, file)))
            .SelectMany(file => Find(File.ReadAllText(Path.Combine(RepositoryLayout.Root, file)))
                .Select(found => (file, found.Line, found.Expression)));

    private static List<(int Line, string Expression)> Find(string source) =>
        [.. CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<ExpressionSyntax>()
            .Where(node => IsTileOfPosition(node) || IsChunkOfPosition(node) || IsMiddle(node) || IsKey(node))
            .Select(node => (node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, Whitespace().Replace(node.ToString(), " ")))];

    // A floor or a cut to int of something divided by the size of a tile or of a chunk, or multiplied by its inverse; a
    // bare X or Y divided by anything counts too, since a size is often held under another name.
    private static bool IsTileOfPosition(ExpressionSyntax node)
    {
        ExpressionSyntax? cut = node switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Floor" } } call
                => call.ArgumentList.Arguments.FirstOrDefault()?.Expression,
            CastExpressionSyntax { Type: PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.IntKeyword } } cast
                when Bare(cast.Expression) is BinaryExpressionSyntax => cast.Expression,
            _ => null,
        };
        return cut?.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>().Any(part =>
            (part.IsKind(SyntaxKind.DivideExpression) && (Mentions(part.Right, GridSize()) || IsAxis(Bare(part.Left)))) ||
            (part.IsKind(SyntaxKind.MultiplyExpression) && (Mentions(part.Left, InverseSize()) || Mentions(part.Right, InverseSize())))) == true;
    }

    private static bool IsAxis(ExpressionSyntax node) => node is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "X" or "Y" };

    private static bool IsChunkOfPosition(ExpressionSyntax node) =>
        node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToChunkCoord" } } call &&
        call.ArgumentList.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(access => access.Name.Identifier.ValueText == "TileOf");

    // (n + 0.5f) * size, a point of two such halves times the size, or n * size + size * 0.5f.
    private static bool IsMiddle(ExpressionSyntax node)
    {
        if (node is not BinaryExpressionSyntax binary)
        {
            return false;
        }

        ExpressionSyntax left = Bare(binary.Left);
        ExpressionSyntax right = Bare(binary.Right);
        if (binary.IsKind(SyntaxKind.MultiplyExpression))
        {
            return (IsPlusHalf(left) && Mentions(right, TileSize())) || (IsPlusHalf(right) && Mentions(left, TileSize()));
        }

        return binary.IsKind(SyntaxKind.AddExpression) && ((IsHalfTile(left) && IsTileProduct(right)) || (IsHalfTile(right) && IsTileProduct(left)));
    }

    private static bool IsPlusHalf(ExpressionSyntax node) => node switch
    {
        BinaryExpressionSyntax sum when sum.IsKind(SyntaxKind.AddExpression) => IsHalf(sum.Left) || IsHalf(sum.Right),
        BaseObjectCreationExpressionSyntax point => point.ArgumentList?.Arguments.Any(argument => IsPlusHalf(Bare(argument.Expression))) == true,
        _ => false,
    };

    private static bool IsHalf(ExpressionSyntax node) => Bare(node) is LiteralExpressionSyntax { Token.Value: 0.5f };

    private static bool IsTileProduct(ExpressionSyntax node) =>
        node is BinaryExpressionSyntax product && product.IsKind(SyntaxKind.MultiplyExpression) &&
        (Mentions(product.Left, TileSize()) || Mentions(product.Right, TileSize()));

    private static bool IsHalfTile(ExpressionSyntax node) =>
        IsTileProduct(node) && node is BinaryExpressionSyntax half && (IsHalf(half.Left) || IsHalf(half.Right));

    // TileKey's layout: X in the high half and Y in the low half.
    private static bool IsKey(ExpressionSyntax node) =>
        node is BinaryExpressionSyntax or && or.IsKind(SyntaxKind.BitwiseOrExpression) &&
        (IsXInTheHighHalf(Bare(or.Left)) || IsXInTheHighHalf(Bare(or.Right)));

    private static bool IsXInTheHighHalf(ExpressionSyntax node) =>
        node is BinaryExpressionSyntax shift && shift.IsKind(SyntaxKind.LeftShiftExpression) &&
        Bare(shift.Right) is LiteralExpressionSyntax { Token.Value: 32 } &&
        Name(Bare(shift.Left)).EndsWith("X", StringComparison.OrdinalIgnoreCase);

    // Without parentheses and casts.
    private static ExpressionSyntax Bare(ExpressionSyntax node) => node switch
    {
        ParenthesizedExpressionSyntax parenthesized => Bare(parenthesized.Expression),
        CastExpressionSyntax cast => Bare(cast.Expression),
        _ => node,
    };

    private static string Name(ExpressionSyntax node) => node switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };

    private static bool Mentions(ExpressionSyntax node, Regex name) =>
        node.DescendantNodesAndSelf().OfType<SimpleNameSyntax>().Any(simple => name.IsMatch(simple.Identifier.ValueText));

    [GeneratedRegex("^_?[Tt]ile(Size(Px)?)?$")]
    private static partial Regex TileSize();

    [GeneratedRegex("^_?([Tt]ile(Size(Px)?)?|[Cc]hunk(Size(World)?|Span))$")]
    private static partial Regex GridSize();

    [GeneratedRegex("^_?[Ii]nv(erse)?[Tt]ile(Size)?$")]
    private static partial Regex InverseSize();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
