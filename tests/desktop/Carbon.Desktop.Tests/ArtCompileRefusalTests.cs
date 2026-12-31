// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.VectorArt.Compilation.Rigs;
using Carbon.Desktop.VectorArt.Compilation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the art compilers refuse, each from a small document.</summary>
public sealed class ArtCompileRefusalTests : IDisposable
{
    private const string Shape = """{"kind":"rect","x":-2,"y":-10,"w":4,"h":10,"color":"#808080"}""";
    private const string Clips = """ "animations":{"idle":{"duration":1,"tracks":[]}} """;

    private readonly string _folder = Directory.CreateTempSubdirectory("art-refusals-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("rig")]
    [InlineData("item")]
    [InlineData("prop")]
    [InlineData("biome")]
    [InlineData("structure")]
    public void Compile_AMissingFile_IsRefusedWithItsKindAndPath(string kind)
    {
        string path = Path.Combine(_folder, "absent.cvg.json");

        Action compile = () => Compile(kind, path);

        compile.Should().Throw<FileNotFoundException>().Which.Message.ToLowerInvariant().Should().Contain(kind).And.Contain("absent.cvg.json");
    }

    [Theory]
    [InlineData("rig")]
    [InlineData("item")]
    [InlineData("prop")]
    [InlineData("biome")]
    [InlineData("structure")]
    public void Compile_AnEmptyDocument_IsRefusedWithItsKindAndPath(string kind)
    {
        string path = this.Document("null");

        Action compile = () => Compile(kind, path);

        compile.Should().Throw<InvalidDataException>().Which.Message.ToLowerInvariant().Should().Contain(kind).And.Contain("doc.cvg.json");
    }

    [Theory]
    [InlineData("rig")]
    [InlineData("item")]
    public void Compile_ABlankFile_IsRefusedAsAnEmptyDocument(string kind)
    {
        string path = this.Document("  ");

        Action compile = () => Compile(kind, path);

        compile.Should().Throw<InvalidDataException>().WithMessage("*empty*doc.cvg.json*");
    }

    [Theory]
    [InlineData("\"deathStyle\":\"Topple\"")]
    [InlineData("\"deathStyle\":\"2\"")]
    [InlineData("\"impactMaterial\":\"Stone\"")]
    [InlineData("\"skillClips\":{\"SpinSlash\":\"idle\"}")]
    public void CompileRig_AWordSpeltAnyOtherWay_IsRefusedWithTheWordsThatAre(string part)
    {
        string path = this.Document($$"""{"id":"t","shapes":[{{Shape}}],{{Clips}},{{part}}}""");

        Action compile = () => Compile("rig", path);

        compile.Should().Throw<InvalidDataException>().WithMessage("*is none of *");
    }

    [Theory]
    [InlineData("\"heldRest\":\"free\"", "*none of sword, shoulder, staff, bow, rod in*")]
    [InlineData("\"armorVisual\":{\"style\":\"none\"}", "*none of cap, hood*")]
    [InlineData("\"armorVisual\":{\"style\":\"TallBoot\"}", "*tall_boot*")]
    public void CompileItem_AWordThatIsNotOne_NamesTheOnesThatAre(string part, string named)
    {
        string path = this.Document($$"""{"id":"t","shapes":[{{Shape}}],{{part}}}""");

        Action compile = () => Compile("item", path);

        compile.Should().Throw<InvalidDataException>().WithMessage(named);
    }

    [Theory]
    [InlineData("rig", """{"id":"t",""" + Clips + "}", "shapes")]
    [InlineData("item", """{"id":"t"}""", "shapes")]
    [InlineData("prop", """{"id":"t"}""", "groundShapes")]
    [InlineData("structure", """{"id":"t"}""", "shapes")]
    [InlineData("biome", """{"id":"t","displayName":"T"}""", "detailVariants")]
    [InlineData("biome", """{"id":"t","displayName":"T","detailVariants":[{"shapes":[]}]}""", "no shapes")]
    [InlineData("rig", """{"id":"t","shapes":[""" + Shape + "]}", "animations")]
    [InlineData("prop", """{"id":"t","groundShapes":[""" + Shape + """],"hasCanopy":true}""", "canopyShapes")]
    [InlineData("prop", """{"id":"t","groundShapes":[""" + Shape + """],"canopyShapes":[""" + Shape + """],"canopyVariants":[[]]}""", "empty canopy variant")]
    [InlineData("structure", """{"id":"t","shapes":[""" + Shape + """],"size":[8,1]}""", "size")]
    [InlineData("structure", """{"id":"t","shapes":[""" + Shape + """],"size":[1,0]}""", "size")]
    [InlineData("structure", """{"id":"t","shapes":[""" + Shape + """],"northShapes":[""" + Shape + """]}""", "none of them")]
    public void Compile_ADocumentWithoutWhatItsKindNeeds_IsRefused(string kind, string json, string named)
    {
        string path = this.Document(json);

        Action compile = () => Compile(kind, path);

        compile.Should().Throw<InvalidDataException>().WithMessage($"*{named}*");
    }

    [Theory]
    [InlineData("\"deathStyle\":\"melt\"", "melt")]
    [InlineData("\"impactMaterial\":\"cheese\"", "cheese")]
    [InlineData("\"skillClips\":{\"backflip\":\"idle\"}", "backflip")]
    [InlineData("\"skillClips\":{\"spin_slash\":\"spin\"}", "spin")]
    [InlineData("\"meleeClip\":\"bite\"", "bite")]
    [InlineData("\"torsoWidthScale\":2", "torsoWidthScale")]
    [InlineData("\"lights\":[{\"radius\":0}]", "light 0")]
    [InlineData("\"lights\":[{\"intensity\":1.5}]", "light 0")]
    [InlineData("\"lights\":[{\"breathSeconds\":-1}]", "light 0")]
    [InlineData("\"lights\":[{\"windupScale\":0.5}]", "light 0")]
    public void CompileRig_APartOutsideItsRules_IsRefused(string part, string named)
    {
        string path = this.Document($$"""{"id":"t","shapes":[{{Shape}}],{{Clips}},{{part}}}""");

        Action compile = () => Compile("rig", path);

        compile.Should().Throw<InvalidDataException>().WithMessage($"*{named}*");
    }

    [Fact]
    public void CompileRig_ClipsFromARigThatIsNotThere_IsRefused()
    {
        string path = this.Document($$"""{"id":"t","shapes":[{{Shape}}],"animationsFrom":"gone.cvg.json"}""");

        Action compile = () => Compile("rig", path);

        compile.Should().Throw<FileNotFoundException>().WithMessage("*gone.cvg.json*");
    }

    [Theory]
    [InlineData("\"heldRest\":\"belt\"", "belt")]
    [InlineData("\"armorVisual\":{\"style\":\"tricorn\"}", "tricorn")]
    public void CompileItem_AnUnknownWord_IsRefused(string part, string named)
    {
        string path = this.Document($$"""{"id":"t","shapes":[{{Shape}}],{{part}}}""");

        Action compile = () => Compile("item", path);

        compile.Should().Throw<InvalidDataException>().WithMessage($"*{named}*");
    }

    private static object Compile(string kind, string path) => kind switch
    {
        "rig" => RigCompiler.Compile(path, "t", 1, "#FFFFFF"),
        "item" => ItemArtCompiler.Compile(path),
        "prop" => PropArtCompiler.Compile(path),
        "biome" => BiomeArtCompiler.Compile(path),
        "structure" => StructureArtCompiler.Compile(path),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private string Document(string json)
    {
        string path = Path.Combine(_folder, "doc.cvg.json");
        File.WriteAllText(path, json);
        return path;
    }
}
