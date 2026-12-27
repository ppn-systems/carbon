// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.Testing;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-191 D1: a type of the contracts lives with its feature, a packet in the feature's <c>C2S</c> or <c>S2C</c>, and
/// the namespace is the folder.
/// </summary>
public sealed partial class ContractNamespaceTests
{
    /// <summary>
    /// What may stand at a module's root beside its opcode class: a type three or more of its features use, and the one
    /// reply every module shares.
    /// </summary>
    private static readonly HashSet<string> s_sharedByAModule = new(StringComparer.Ordinal)
    {
        "Carbon.Contracts.Common.MutationResult",
        "Carbon.Contracts.Common.OpStatus",
        "Carbon.Contracts.Items.BagItemWire", // a trade offer, a letter and a sale name the same bag lines
        "Carbon.Contracts.Social.SocialLimits",
    };

    [Fact]
    public void Packets_ShouldLiveInTheDirectionOfAFeature()
    {
        string[] misplaced =
        [
            .. ContractAssemblies.Packets
                .Where(static t => !s_sharedByAModule.Contains(t.FullName!))
                .Where(static t => Parts(t) is not [_, "C2S" or "S2C"])
                .Select(static t => t.FullName!),
        ];
        Assert.Empty(misplaced);
    }

    [Fact]
    public void OtherTypes_ShouldLiveWithTheirFeature_AndTheModuleRootHoldsOnlyWhatIsShared()
    {
        HashSet<Type> packets = [.. ContractAssemblies.Packets];
        HashSet<Type> opCodes = [.. ContractAssemblies.OpCodeClasses];
        string[] misplaced =
        [
            .. ContractAssemblies.Types
                .Where(t => !packets.Contains(t) && !opCodes.Contains(t) && !s_sharedByAModule.Contains(t.FullName!))
                .Where(static t => Parts(t) is not [not ("C2S" or "S2C")])
                .Select(static t => t.FullName!),
        ];
        Assert.Empty(misplaced);
    }

    [Fact]
    public void ContractProjects_ShouldAllBeChecked()
    {
        // The tests here find the modules next to their binaries: a project they do not reference would go unchecked.
        string[] projects = Directory.GetDirectories(Path.Combine(RepositoryPaths.Root, "contracts"), "Carbon.Contracts.*");

        Assert.Equal(projects.Length, ContractAssemblies.All.Count);
    }

    [Fact]
    public void Namespaces_ShouldBeTheFolders()
    {
        string contracts = Path.Combine(RepositoryPaths.Root, "contracts");
        string[] wrong =
        [
            .. Directory.EnumerateFiles(contracts, "*.cs", SearchOption.AllDirectories)
                .Select(file => (File: file, Folder: Path.GetDirectoryName(Path.GetRelativePath(contracts, file))!
                    .Replace(Path.DirectorySeparatorChar, '.')))
                .Where(static f => Namespace().Match(System.IO.File.ReadAllText(f.File)).Groups[1].Value != f.Folder)
                .Select(static f => f.File),
        ];
        Assert.Empty(wrong);
    }

    /// <summary>The segments of a type's namespace below its module.</summary>
    private static string[] Parts(Type type) =>
        type.Namespace![type.Assembly.GetName().Name!.Length..].Split('.', StringSplitOptions.RemoveEmptyEntries);

    [GeneratedRegex(@"^namespace ([\w.]+);", RegexOptions.Multiline)]
    private static partial Regex Namespace();
}
