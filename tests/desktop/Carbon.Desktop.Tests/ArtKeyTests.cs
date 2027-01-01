// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compilation;
using Carbon.App.VectorArt.Compilation.World;
using Carbon.App.VectorArt.Dtos;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A key an art document has that no reader knows is refused, never dropped in silence (prompt 280, D1).</summary>
public sealed class ArtKeyTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("art-keys-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void An_art_file_with_an_unknown_key_is_refused_by_name()
    {
        string path = Path.Combine(_folder, "typo.cvg.json");
        File.WriteAllText(path, """{"id":"t","groundShapes":[{"kind":"capsule","x1":1,"y1":2,"x2":3,"y2":4,"color":"#808080"}]}""");

        Action compile = () => PropArtCompiler.Compile(path);

        compile.Should().Throw<InvalidDataException>().WithMessage("*typo.cvg.json*x1*");
    }

    [Fact]
    public void An_override_catalogue_that_is_there_but_blank_is_refused_with_kind_and_path()
    {
        File.WriteAllText(Path.Combine(_folder, "catalog.cvg.json"), "  ");

        Action apply = () => VectorArtCatalogLoader.ApplyOverlayDirectory(new VectorArtLibrary(), _folder);

        apply.Should().Throw<InvalidDataException>().WithMessage("*Catalog*empty*catalog.cvg.json*");
    }

    [Fact]
    public void Every_shipped_art_file_reads_without_an_unknown_key()
    {
        string root = VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources, null)!;

        Action load = () => VectorArtLibrary.LoadFromDirectory(root);

        // The loader reads what a catalogue lists; a file no catalogue lists yet is read as the kind its folder holds.
        load.Should().NotThrow();
        foreach (string file in Directory.EnumerateFiles(root, "*.cvg.json", SearchOption.AllDirectories))
        {
            Action read = () => ReadAsItsFolderSays(root, file);
            read.Should().NotThrow();
        }
    }

    private static void ReadAsItsFolderSays(string root, string file)
    {
        string folder = Path.GetRelativePath(root, file).Replace('\\', '/').Split('/')[0];
        bool rides = folder is "mounts" or "boats";
        if (Path.GetFileName(file) == "catalog.cvg.json")
        {
            if (rides)
            {
                _ = ArtDocument.Read(file, ArtKind.Catalog, CvgJsonContext.Default.CvgRideCatalogDto);
            }
            else
            {
                _ = ArtDocument.Read(file, ArtKind.Catalog, CvgJsonContext.Default.CvgCatalogDto);
            }

            return;
        }

        _ = folder switch
        {
            "biomes" => (object)ArtDocument.Read(file, ArtKind.Biome, CvgJsonContext.Default.CvgBiomeBlueprintDto),
            "builds" => ArtDocument.Read(file, ArtKind.Build, CvgJsonContext.Default.CvgBuildDto),
            "props" => ArtDocument.Read(file, ArtKind.Prop, CvgJsonContext.Default.CvgPropBlueprintDto),
            "structures" => ArtDocument.Read(file, ArtKind.Structure, CvgJsonContext.Default.CvgStructureBlueprintDto),
            "houses" => ArtDocument.Read(file, ArtKind.House, CvgJsonContext.Default.CvgHouseBlueprintDto),
            "items" or "ui" or "camp" => ArtDocument.Read(file, ArtKind.Item, CvgJsonContext.Default.CvgItemBlueprintDto),
            _ => ArtDocument.Read(file, ArtKind.Rig, CvgJsonContext.Default.CvgEntityRigDto),
        };
    }
}
