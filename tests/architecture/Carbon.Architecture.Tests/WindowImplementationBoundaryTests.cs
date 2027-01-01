// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-221 D5: the window is an interface and an implementation. Only a project of a machine references the
/// implementation, so that nothing below a machine brings the windowing and input libraries with it.
/// </summary>
public sealed class WindowImplementationBoundaryTests
{
    private const string Interface = "Carbon.Graphics.Windowing";

    private const string Implementation = "Carbon.Graphics.Windowing.Silk";

    /// <summary>The layers whose projects are a machine's.</summary>
    private static readonly string[] s_machines = ["desktop", "wasm"];

    [Fact]
    public void OnlyAMachine_ReachesTheImplementation()
    {
        Dictionary<string, ProductionProject> projects = RepositoryLayout.Projects.ToDictionary(p => Path.GetFullPath(p.ProjectPath), StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<string>> references = projects.Values.ToDictionary(
            p => p.AssemblyName,
            p => (IReadOnlyList<string>)[.. p.ProjectReferences.Select(path => projects[path].AssemblyName)],
            StringComparer.Ordinal);
        string[] below = [.. projects.Values.Where(p => !s_machines.Contains(p.Layer) && p.AssemblyName != Implementation).Select(p => p.AssemblyName)];

        below.Should().Contain(["Carbon.App", Interface]);
        Reaches("Carbon.Desktop", references).Should().BeTrue("the guard has to see the reference the executable has");
        Violations.ShouldBeEmpty(
            below.Where(project => Reaches(project, references)),
            $"only a project of a machine references {Implementation}; take what is needed from {Interface}, or have the machine hand it in");
    }

    [Theory]
    [InlineData("Carbon.App>Carbon.Graphics.Windowing.Silk", true)]
    [InlineData("Carbon.App>Carbon.App.Ui;Carbon.App.Ui>Carbon.Graphics.Windowing.Silk", true)]
    [InlineData("Carbon.App>Carbon.Graphics.Windowing;Carbon.Graphics.Windowing.Silk>Carbon.Graphics.Windowing", false)]
    public void Rule_FindsAReferenceDirectOrThroughAnother(string graph, bool reaches)
    {
        ArgumentNullException.ThrowIfNull(graph);
        Dictionary<string, IReadOnlyList<string>> references = graph.Split(';').Select(edge => edge.Split('>'))
            .ToDictionary(edge => edge[0], edge => (IReadOnlyList<string>)[edge[1]], StringComparer.Ordinal);

        Reaches("Carbon.App", references).Should().Be(reaches);
    }

    [Fact]
    public void TheInterface_ReferencesNoPackage() =>
        RepositoryLayout.Projects.Single(p => p.AssemblyName == Interface).PackageReferences.Should().BeEmpty("the interface stands apart from every library (ADR-221 D5)");

    private static bool Reaches(string project, IReadOnlyDictionary<string, IReadOnlyList<string>> references)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        Stack<string> left = new([project]);
        while (left.TryPop(out string? next))
        {
            foreach (string reference in references.GetValueOrDefault(next, []))
            {
                if (reference == Implementation)
                {
                    return true;
                }

                if (seen.Add(reference))
                {
                    left.Push(reference);
                }
            }
        }

        return false;
    }
}
