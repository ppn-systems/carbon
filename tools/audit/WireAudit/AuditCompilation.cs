// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace WireAudit;

/// <summary>One compilation of every source, with the runtime and the built third-party libraries as references.</summary>
internal static class AuditCompilation
{
    /// <param name="root">Repository whose build output supplies library types; <see langword="null"/> for the runtime alone.</param>
    /// <param name="sources">Repository-relative path and text of every source file.</param>
    public static CSharpCompilation Create(string? root, IEnumerable<(string Path, string Source)> sources)
    {
        List<SyntaxTree> trees = [];
        CSharpParseOptions options = new(LanguageVersion.Preview);
        foreach ((string path, string source) in sources)
        {
            trees.Add(CSharpSyntaxTree.ParseText(source, options, path));
        }

        Dictionary<string, MetadataReference> refs = new(StringComparer.OrdinalIgnoreCase);
        string runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        AddReferences(refs, Directory.EnumerateFiles(runtimeDir, "*.dll"));
        string? artifacts = root is null ? null : Path.Combine(root, "artifacts", "bin");
        if (Directory.Exists(artifacts))
        {
            AddReferences(refs, Directory.EnumerateFiles(artifacts, "*.dll", SearchOption.AllDirectories)
                .Where(static f => !Path.GetFileName(f).StartsWith("Carbon.", StringComparison.Ordinal)));
        }

        return CSharpCompilation.Create(
            "WireAudit",
            trees,
            refs.Values,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
    }

    private static void AddReferences(Dictionary<string, MetadataReference> refs, IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            if (refs.ContainsKey(name))
            {
                continue;
            }

            try
            {
                using FileStream stream = File.OpenRead(file);
                using System.Reflection.PortableExecutable.PEReader pe = new(stream);
                if (pe.HasMetadata)
                {
                    refs[name] = MetadataReference.CreateFromFile(file);
                }
            }
            catch (BadImageFormatException)
            {
                // Native library next to the managed ones.
            }
        }
    }
}
