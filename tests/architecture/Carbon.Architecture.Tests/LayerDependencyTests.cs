// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// Enforces AGENTS.md rule 3 (layer boundaries) on both the <c>.csproj</c> graph and the compiled assembly metadata.
/// </summary>
public sealed class LayerDependencyTests
{
    /// <summary>Which layers each layer may reference (itself included).</summary>
    private static readonly Dictionary<string, string[]> s_allowedLayerReferences = new(StringComparer.Ordinal)
    {
        ["contracts"] = ["contracts"],
        ["engine"] = ["contracts", "engine"],
        ["graphics"] = ["contracts", "engine", "graphics"],
        ["server"] = ["contracts", "engine", "server"],
        ["desktop"] = ["contracts", "engine", "graphics", "desktop"],
        ["wasm"] = ["contracts", "engine", "graphics", "wasm"],
    };

    /// <summary>Placeholder layers declared in <see cref="RepositoryLayout.Layers"/> that hold no projects yet.</summary>
    private static readonly HashSet<string> s_placeholderLayers = new(StringComparer.Ordinal) { "wasm" };

    /// <summary>NuGet package id prefixes that are only allowed in specific layers.</summary>
    private static readonly (string PackagePrefix, string[] AllowedLayers)[] s_restrictedPackages =
    [
        ("Silk.NET", ["graphics", "desktop"]),
        ("StbImageSharp", ["graphics", "desktop"]),
        ("Npgsql", ["server"]),
        ("Microsoft.Data.Sqlite", ["server"]),
        ("SQLitePCLRaw", ["server"]),
        ("Nalix.Hosting", ["server"]),
        ("Nalix.Network", ["server"]),
        ("Nalix.Runtime", ["server"]),
        ("Nalix.SDK", ["desktop"]),
        ("Microsoft.Extensions.", ["server"]),
    ];

    /// <summary>Allowed server-layer project references within <c>server/</c> (audit LAY-4).</summary>
    private static readonly Dictionary<string, string[]> s_allowedServerProjectReferences = new(StringComparer.Ordinal)
    {
        ["Carbon.Abstractions"] = [],
        ["Carbon.Application"] = ["Carbon.Abstractions"],
        ["Carbon.Infrastructure"] = ["Carbon.Abstractions"],
        ["Carbon.Infrastructure.Config"] = ["Carbon.Abstractions"],
        ["Carbon.Handlers"] = ["Carbon.Abstractions"],
        ["Carbon.Host"] = ["Carbon.Abstractions", "Carbon.Application", "Carbon.Handlers", "Carbon.Infrastructure", "Carbon.Infrastructure.Config"],
    };

    /// <summary>Allowed desktop-layer project references within <c>desktop/</c>.</summary>
    private static readonly Dictionary<string, string[]> s_allowedDesktopProjectReferences = new(StringComparer.Ordinal)
    {
        ["Carbon.Desktop.Abstractions"] = [],
        ["Carbon.Desktop.Audio"] = ["Carbon.Desktop.Abstractions"],
        ["Carbon.Desktop.Networking"] = ["Carbon.Desktop.Abstractions"],
        ["Carbon.Desktop.VectorArt"] = ["Carbon.Desktop.Abstractions"],
        ["Carbon.Desktop.Ui"] = ["Carbon.Desktop.Abstractions", "Carbon.Desktop.VectorArt"],
        ["Carbon.Desktop.Rendering"] = ["Carbon.Desktop.Abstractions", "Carbon.Desktop.Ui", "Carbon.Desktop.VectorArt"],
        ["Carbon.Desktop.Hud"] = ["Carbon.Desktop.Abstractions", "Carbon.Desktop.Rendering", "Carbon.Desktop.Ui", "Carbon.Desktop.VectorArt"],
        ["Carbon.Desktop"] = ["Carbon.Desktop.Abstractions", "Carbon.Desktop.Audio", "Carbon.Desktop.Hud", "Carbon.Desktop.Networking", "Carbon.Desktop.Rendering", "Carbon.Desktop.Ui", "Carbon.Desktop.VectorArt"],
    };

    /// <summary>Desktop assemblies that must remain graphics-free (no <c>graphics/</c> dependencies).</summary>
    private static readonly HashSet<string> s_graphicsFreeDesktopProjects = new(StringComparer.Ordinal)
    {
        "Carbon.Desktop.Abstractions",
        "Carbon.Desktop.Networking",
    };

    [Fact]
    public void ProductionProjects_ShouldBeDiscovered()
    {
        RepositoryLayout.Projects.Should().NotBeEmpty();
        foreach (string layer in RepositoryLayout.Layers)
        {
            if (s_placeholderLayers.Contains(layer))
            {
                continue;
            }

            RepositoryLayout.Projects.Should().Contain(p => p.Layer == layer, "layer '{0}' should contain at least one project", layer);
        }
    }

    [Fact]
    public void ProductionProjects_ShouldAllBeReferencedByArchitectureTests()
    {
        string testProject = Path.Combine(RepositoryLayout.Root, "tests", "architecture", "Carbon.Architecture.Tests", "Carbon.Architecture.Tests.csproj");
        string content = File.ReadAllText(testProject).Replace('\\', '/');

        List<string> missing = [.. RepositoryLayout.Projects
            .Select(p => RepositoryLayout.Relative(p.ProjectPath))
            .Where(rel => !content.Contains("../../../" + rel, StringComparison.Ordinal))];

        Violations.ShouldBeEmpty(missing, "every production project must be referenced by Carbon.Architecture.Tests so its assembly is checked");
    }

    [Fact]
    public void ProjectReferences_ShouldRespectLayerBoundaries()
    {
        List<string> violations = [];
        foreach (ProductionProject project in RepositoryLayout.Projects)
        {
            string[] allowed = s_allowedLayerReferences[project.Layer];
            foreach (string reference in project.ProjectReferences)
            {
                string? targetLayer = RepositoryLayout.LayerOf(reference);
                if (targetLayer is null || !allowed.Contains(targetLayer, StringComparer.Ordinal))
                {
                    violations.Add($"{RepositoryLayout.Relative(project.ProjectPath)} ({project.Layer}) -> {RepositoryLayout.Relative(reference)} ({targetLayer ?? "outside layers"})");
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "AGENTS.md rule 3 defines which layers may reference each other");
    }

    [Fact]
    public void CompiledAssemblies_ShouldRespectLayerBoundaries()
    {
        Dictionary<string, string> layerByAssembly = RepositoryLayout.Projects.ToDictionary(p => p.AssemblyName, p => p.Layer, StringComparer.Ordinal);
        List<string> violations = [];

        foreach ((ProductionProject project, Assembly assembly) in RepositoryLayout.Assemblies)
        {
            string[] allowed = s_allowedLayerReferences[project.Layer];
            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name is { } name && layerByAssembly.TryGetValue(name, out string? targetLayer) &&
                    !allowed.Contains(targetLayer, StringComparer.Ordinal))
                {
                    violations.Add($"{project.AssemblyName} ({project.Layer}) -> {name} ({targetLayer})");
                }
            }
        }

        Violations.ShouldBeEmpty(violations, string.Empty);
    }

    [Fact]
    public void PackageReferences_ShouldStayInTheirLayer()
    {
        List<string> violations = [];
        foreach (ProductionProject project in RepositoryLayout.Projects)
        {
            foreach (string package in project.PackageReferences)
            {
                foreach ((string prefix, string[] allowedLayers) in s_restrictedPackages)
                {
                    if (package.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !allowedLayers.Contains(project.Layer, StringComparer.Ordinal))
                    {
                        violations.Add($"{RepositoryLayout.Relative(project.ProjectPath)} ({project.Layer}) references {package}");
                    }
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "rendering, windowing, database, and hosting packages belong to specific layers");
    }

    [Fact]
    public void AssemblyReferences_ShouldRespectLayerBoundaries()
    {
        List<string> violations = [];
        foreach (ProductionProject project in RepositoryLayout.Projects)
        {
            string[] allowed = s_allowedLayerReferences[project.Layer];
            foreach (string reference in project.AssemblyReferences)
            {
                if (project.Layer == "contracts")
                {
                    violations.Add($"{RepositoryLayout.Relative(project.ProjectPath)} (contracts) references {reference}");
                    continue;
                }

                if (Path.IsPathRooted(reference))
                {
                    string? targetLayer = RepositoryLayout.LayerOf(reference);
                    if (targetLayer is not null && !allowed.Contains(targetLayer, StringComparer.Ordinal))
                    {
                        violations.Add($"{RepositoryLayout.Relative(project.ProjectPath)} ({project.Layer}) -> {RepositoryLayout.Relative(reference)} ({targetLayer})");
                    }
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "contracts must have zero binary references and prebuilt HintPaths cannot cross disallowed layer boundaries");
    }

    [Fact]
    public void ServerProjects_ShouldRespectIntraLayerDirection()
    {
        Dictionary<string, string> assemblyByPath = RepositoryLayout.Projects
            .ToDictionary(p => Path.GetFullPath(p.ProjectPath), p => p.AssemblyName, StringComparer.OrdinalIgnoreCase);

        List<string> violations = [];
        foreach (ProductionProject project in RepositoryLayout.Projects.Where(p => p.Layer == "server"))
        {
            if (!s_allowedServerProjectReferences.TryGetValue(project.AssemblyName, out string[]? allowed))
            {
                violations.Add($"{project.AssemblyName} is not registered in {nameof(s_allowedServerProjectReferences)}");
                continue;
            }

            foreach (string reference in project.ProjectReferences)
            {
                if (RepositoryLayout.LayerOf(reference) != "server")
                {
                    continue;
                }

                string targetName = assemblyByPath[Path.GetFullPath(reference)];
                if (!allowed.Contains(targetName, StringComparer.Ordinal))
                {
                    violations.Add($"{project.AssemblyName} -> {targetName}");
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "server projects must point inward toward Abstractions/ConfigStore, never across or from Abstractions outward");
    }

    [Fact]
    public void DesktopProjects_ShouldRespectIntraLayerDirectionAndGraphicsBoundary()
    {
        Dictionary<string, string> assemblyByPath = RepositoryLayout.Projects
            .ToDictionary(p => Path.GetFullPath(p.ProjectPath), p => p.AssemblyName, StringComparer.OrdinalIgnoreCase);

        List<string> violations = [];
        foreach (ProductionProject project in RepositoryLayout.Projects.Where(p => p.Layer == "desktop"))
        {
            if (!s_allowedDesktopProjectReferences.TryGetValue(project.AssemblyName, out string[]? allowed))
            {
                violations.Add($"{project.AssemblyName} is not registered in {nameof(s_allowedDesktopProjectReferences)}");
                continue;
            }

            foreach (string reference in project.ProjectReferences)
            {
                string? targetLayer = RepositoryLayout.LayerOf(reference);
                string targetName = assemblyByPath[Path.GetFullPath(reference)];

                if (targetLayer == "graphics" && s_graphicsFreeDesktopProjects.Contains(project.AssemblyName))
                {
                    violations.Add($"{project.AssemblyName} -> {targetName} (graphics)");
                    continue;
                }

                if (targetLayer == "desktop" && !allowed.Contains(targetName, StringComparer.Ordinal))
                {
                    violations.Add($"{project.AssemblyName} -> {targetName}");
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "desktop Networking and Rendering depend only on Abstractions, and Abstractions/Networking must stay graphics-free");
    }
}
