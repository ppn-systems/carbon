// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.ArtStudio.Authoring;
using Carbon.ArtStudio.Catalog;
using Carbon.ArtStudio.Rendering;
using Carbon.ArtStudio.Validation;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;

namespace Carbon.ArtStudio;

/// <summary>CLI entry point for Carbon's engine-true C#/.NET 10 OpenGL Art Studio.</summary>
public static class Program
{
    /// <summary>Dispatches <c>inspect</c>, <c>fix</c>, <c>check</c>, and <c>proof</c> commands.</summary>
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Length < 2)
        {
            return PrintUsage();
        }

        WorkspacePaths paths = WorkspacePaths.Discover();
        Environment.CurrentDirectory = paths.RepoRoot;

        string command = args[0].ToLowerInvariant();
        if (string.Equals(command, "build", StringComparison.Ordinal))
        {
            return RunBuild(paths, args[1], args.Length >= 3 ? Path.GetFullPath(args[2]) : null);
        }

        string targetArg = paths.ResolveAssetInput(args[1]);
        List<string> files = CollectCvgFiles(targetArg);
        if (files.Count == 0)
        {
            Console.Error.WriteLine($"No .cvg.json files found at '{targetArg}'.");
            return 1;
        }

        return command switch
        {
            "inspect" => RunInspect(paths, files),
            "fix" => RunFix(files),
            "check" => RunCheck(paths, files),
            "proof" => RunProof(paths, files, args.Length >= 3 ? Path.GetFullPath(args[2]) : Path.GetDirectoryName(files[0])!),
            _ => PrintUsage(),
        };
    }

    private static int RunBuild(WorkspacePaths paths, string inputArg, string? explicitOutDir)
    {
        string resolved = paths.ResolveAssetInput(inputArg);
        List<string> sketches = [];
        if (File.Exists(resolved))
        {
            sketches.Add(resolved);
        }
        else if (Directory.Exists(resolved))
        {
            foreach (string f in Directory.EnumerateFiles(resolved, "*.sketch.json", SearchOption.AllDirectories))
            {
                sketches.Add(f);
            }

            sketches.Sort(StringComparer.OrdinalIgnoreCase);
        }

        if (sketches.Count == 0)
        {
            Console.Error.WriteLine($"No .sketch.json files found at '{resolved}'.");
            return 1;
        }

        foreach (string sketch in sketches)
        {
            string outDir = explicitOutDir ?? Path.GetDirectoryName(sketch)!;
            string outCvg = SketchCompiler.CompileFile(sketch, outDir);
            Console.WriteLine($"[BUILD] {Path.GetFileName(sketch)} -> {outCvg}");
        }

        return 0;
    }

    private static int RunInspect(WorkspacePaths paths, List<string> files)
    {
        foreach (string file in files)
        {
            CompiledTarget target = OverlayWorkspace.Compile(paths.ArtRoot, file);
            AssetInspector.PrintSummary(target);
        }

        return 0;
    }

    private static int RunFix(List<string> files)
    {
        int totalSplits = 0;
        foreach (string file in files)
        {
            int splits = GeometryNormalizer.NormalizeFile(file);
            totalSplits += splits;
            Console.WriteLine($"fixed {Path.GetFileName(file)} (concave splits: {splits})");
        }

        Console.WriteLine($"Normalized {files.Count} file(s), {totalSplits} concave polygon(s) triangulated.");
        return 0;
    }

    private static int RunCheck(WorkspacePaths paths, List<string> files)
    {
        int errors = 0;
        int warnings = 0;

        foreach (string file in files)
        {
            try
            {
                CompiledTarget target = OverlayWorkspace.Compile(paths.ArtRoot, file);
                List<AuditFinding> findings = QualityAuditor.Audit(target);
                Console.WriteLine($"[COMPILED] {target.Id} ({target.Category})");
                foreach (AuditFinding f in findings)
                {
                    if (f.Severity == AuditSeverity.Error)
                    {
                        errors++;
                    }
                    else if (f.Severity == AuditSeverity.Warning)
                    {
                        warnings++;
                    }

                    Console.WriteLine($"  [{f.Severity.ToString().ToUpperInvariant()}] {f.Rule}: {f.Message}");
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                errors++;
                Console.Error.WriteLine($"[FAIL] {Path.GetFileName(file)}: {ex.Message}");
            }
        }

        Console.WriteLine($"Checked {files.Count} asset(s): {errors} error(s), {warnings} warning(s).");
        return errors > 0 ? 1 : 0;
    }

    private static int RunProof(WorkspacePaths paths, List<string> files, string outputDir)
    {
        _ = Directory.CreateDirectory(outputDir);
        WindowSettings settings = new()
        {
            Title = "Carbon Art Studio Proof",
            Width = ProofSheetComposer.SheetWidth,
            Height = ProofSheetComposer.SheetHeight,
            IsVSyncEnabled = false,
            IsResizable = false,
        };

        int exitCode = 0;
        using GameWindow window = new(settings);
        bool done = false;

        window.Render += (w, _) =>
        {
            if (done)
            {
                return;
            }

            done = true;
            using ProofSheetComposer composer = new(w.Device);
            foreach (string file in files)
            {
                try
                {
                    CompiledTarget target = OverlayWorkspace.Compile(paths.ArtRoot, file);
                    string outPng = Path.Combine(outputDir, target.Id + ".png");
                    (float? iou, string? closest, List<AuditFinding> findings) = composer.RenderSheet(target, outPng);

                    string iouNote = iou is float v ? string.Create(CultureInfo.InvariantCulture, $" | IoU={v:P1} ({closest})") : string.Empty;
                    Console.WriteLine($"[PROOF] {target.Id} ({target.Category}){iouNote} -> {outPng}");
                    foreach (AuditFinding f in findings)
                    {
                        if (f.Severity == AuditSeverity.Error)
                        {
                            exitCode = 1;
                        }

                        Console.WriteLine($"  [{f.Severity.ToString().ToUpperInvariant()}] {f.Rule}: {f.Message}");
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    exitCode = 1;
                    Console.Error.WriteLine($"[FAIL] {Path.GetFileName(file)}: {ex.Message}");
                }
            }

            w.Close();
        };

        window.Run();
        return exitCode;
    }

    private static List<string> CollectCvgFiles(string path)
    {
        List<string> results = [];
        if (File.Exists(path))
        {
            results.Add(path);
            return results;
        }

        if (Directory.Exists(path))
        {
            foreach (string file in Directory.EnumerateFiles(path, "*.cvg.json", SearchOption.AllDirectories))
            {
                if (!AssetClassifier.IsFrontCompanion(file) && !AssetClassifier.IsCatalogFile(file))
                {
                    results.Add(file);
                }
            }

            results.Sort(StringComparer.OrdinalIgnoreCase);
        }

        return results;
    }

    private static int PrintUsage()
    {
        Console.WriteLine("Carbon.ArtStudio — Engine-true .cvg.json compiler, auditor & OpenGL proof renderer");
        Console.WriteLine("Usage:");
        Console.WriteLine("  dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- build <sketch.json|dir> [outDir]");
        Console.WriteLine("  dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- inspect <file|dir|id>");
        Console.WriteLine("  dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- fix <file|dir>");
        Console.WriteLine("  dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- check <file|dir>");
        Console.WriteLine("  dotnet run --project tools/art-studio/Carbon.ArtStudio -c Release -- proof <file|dir> [outDir]");
        return 1;
    }
}
