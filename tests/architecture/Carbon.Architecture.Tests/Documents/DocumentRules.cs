// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Builds the rules over one tree, and finds its living documents.</summary>
internal sealed partial class DocumentRules
{
    private static readonly string[] s_records = ["docs/execution/", "docs/archive/", "docs/adr/"];

    private readonly Lazy<DeclaredNames> _names;

    public DocumentRules(TrackedTree tree)
    {
        this.Tree = tree;
        this.Documents = [.. tree.Files
            .Where(static f => f.EndsWith(".md", StringComparison.Ordinal) && !s_records.Any(r => f.StartsWith(r, StringComparison.Ordinal)))
            .Select(f => MarkdownReader.Read(f, tree.Text(f).ReplaceLineEndings("\n")))];
        _names = new Lazy<DeclaredNames>(this.Declared);
        this.Link = new LinkRule(tree);
        this.Path = new PathRule(tree);
        this.ConfigKey = new ConfigKeyRule(new ConfigFiles(tree));
    }

    public TrackedTree Tree { get; }

    public IReadOnlyList<LivingDocument> Documents { get; }

    public LinkRule Link { get; }

    public PathRule Path { get; }

    public ConfigKeyRule ConfigKey { get; }

    public SymbolRule Symbol => new(_names.Value);

    public EnvironmentNameRule EnvironmentName => new(EnvironmentNameRule.NamesIn(this.Tree));

    public CommandRule Command => new(RegisteredCommands.Read(this.Tree));

    public OpcodeRule Opcode => new(PacketOpcodes.Read());

    public TranslationTwinRule Twin => new([this.Link, this.Path, this.Symbol, this.ConfigKey, this.EnvironmentName, this.Command]);

    public ShownPictureRule ShownPicture => new(this.Tree);

    public SourceDocumentPathRule SourceDocumentPath => new(this.Tree);

    private DeclaredNames Declared()
    {
        // A package without managed code is named by its id alone.
        HashSet<string> packages = new(StringComparer.Ordinal);
        foreach (string props in this.Tree.Files.Where(static f => f.EndsWith("Directory.Packages.props", StringComparison.Ordinal)))
        {
            packages.UnionWith(Package().Matches(this.Tree.Text(props)).Select(static m => m.Groups[1].Value));
        }

        Lazy<TypeCatalog> assemblies = new(AssemblyDeclarations.Read);
        Lazy<TypeCatalog> sources = new(() => new SourceSearch(this.Tree, new DeclaredNames(assemblies, new Lazy<TypeCatalog>(new TypeCatalog()), packages)).Read(this.Documents));
        return new DeclaredNames(assemblies, sources, packages);
    }

    [GeneratedRegex("PackageVersion Include=\"([^\"]+)\"")]
    private static partial Regex Package();
}
