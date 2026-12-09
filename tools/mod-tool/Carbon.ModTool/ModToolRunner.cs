// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.ModTool;

/// <summary>
/// Command-line dispatcher for <c>mod-validate</c> and <c>mod-pack</c> workflows.
/// </summary>
public static class ModToolRunner
{
    /// <summary>Executes the requested CLI subcommand and returns an exit code (<c>0</c> on success).</summary>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        if (args.Length == 0 || IsHelpFlag(args[0]))
        {
            PrintUsage(stdout);
            return args.Length == 0 ? 1 : 0;
        }

        if (string.Equals(args[0], "validate", StringComparison.OrdinalIgnoreCase)
            || string.Equals(args[0], "mod-validate", StringComparison.OrdinalIgnoreCase))
        {
            return RunValidate(args, stdout, stderr);
        }

        if (string.Equals(args[0], "pack", StringComparison.OrdinalIgnoreCase)
            || string.Equals(args[0], "mod-pack", StringComparison.OrdinalIgnoreCase))
        {
            return RunPack(args, stdout, stderr);
        }

        stderr.WriteLine($"Unknown subcommand '{args[0]}'.");
        PrintUsage(stderr);
        return 1;
    }

    private static int RunValidate(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length < 2)
        {
            stderr.WriteLine("Missing <path> argument for validate.");
            return 1;
        }

        ModValidationReport report = ModPackValidator.ValidatePath(args[1]);
        for (int i = 0; i < report.Warnings.Count; i++)
        {
            stdout.WriteLine($"[WARN] {report.Warnings[i]}");
        }

        for (int i = 0; i < report.Errors.Count; i++)
        {
            stderr.WriteLine($"[ERROR] {report.Errors[i]}");
        }

        if (!report.IsValid)
        {
            return 1;
        }

        string label = report.Manifest is not null ? $"{report.Manifest.Id} v{report.Manifest.Version}" : "unknown";
        stdout.WriteLine($"OK: {label} ({report.FileCount} files, {report.TotalBytes} bytes).");
        return 0;
    }

    private static int RunPack(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length < 2)
        {
            stderr.WriteLine("Missing <dir> argument for pack.");
            return 1;
        }

        string sourceDir = args[1];
        string? outputPath = null;
        for (int i = 2; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--out", StringComparison.OrdinalIgnoreCase)
                || string.Equals(args[i], "-o", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    stderr.WriteLine("Missing path after --out.");
                    return 1;
                }

                outputPath = args[++i];
            }
        }

        try
        {
            string built = ModPackBuilder.Pack(sourceDir, outputPath);
            stdout.WriteLine($"Packed: {built}");
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            stderr.WriteLine($"[ERROR] {ex.Message}");
            return 1;
        }
    }

    private static bool IsHelpFlag(string arg) =>
        string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase)
        || string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase);

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Carbon.ModTool - Community mod validator and .cpack builder");
        writer.WriteLine("Usage:");
        writer.WriteLine("  validate <path>            Validate a mod directory or .zip/.cpack archive");
        writer.WriteLine("  pack <dir> [--out <file>]  Validate and package a mod directory into a .cpack archive");
    }
}
