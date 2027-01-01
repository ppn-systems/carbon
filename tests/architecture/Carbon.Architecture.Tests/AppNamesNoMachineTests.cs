// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-221 D4: <c>app/</c> names no machine. It names no windowing or input library and not the window built on them,
/// starts no process, asks no question about the operating system, calls no native code and asks for no folder of the
/// executable or of the system: the project of a machine hands those in. The guard reads the names written in
/// <c>app/</c>; what a library it calls does is not seen.
/// </summary>
public sealed class AppNamesNoMachineTests
{
    private const string Layer = "app";

    /// <summary>The library of the game itself, whose files never stand on the list.</summary>
    private const string Game = "app/Carbon.App/";

    /// <summary>What still breaks the rule, by file, with the reason. The list only shrinks.</summary>
    private static readonly Dictionary<string, string> s_stillBreaks = new(StringComparer.Ordinal)
    {
        ["app/Carbon.App.Abstractions/Configuration/Profiles/PlayerDataFolder.cs"] = "asks the system where the player's files are kept",
        ["app/Carbon.App.Abstractions/Configuration/ResourcePathLocator.cs"] = "looks for the resources from the executable's folder",
    };

    private static readonly string[] s_libraries = ["Silk.NET.Windowing", "Silk.NET.Input", "Silk.NET.GLFW"];

    // Types that are the window, a process or a question to the machine, whatever is done with them.
    private static readonly HashSet<string> s_types = new(StringComparer.Ordinal)
    {
        "GameWindow", "Process", "ProcessStartInfo", "OperatingSystem", "RuntimeInformation", "NativeLibrary", "SpecialFolder",
        "DllImport", "LibraryImport",
    };

    private static readonly HashSet<string> s_members = new(StringComparer.Ordinal)
    {
        "Process.Start", "AppContext.BaseDirectory", "CurrentDomain.BaseDirectory", "Environment.ProcessPath",
        "Environment.CurrentDirectory", "Environment.OSVersion", "Environment.GetFolderPath", "Directory.GetCurrentDirectory",
        "Path.GetTempPath", "Assembly.Location", "Diagnostics.Process",
    };

    [Fact]
    public void App_NamesNoMachine()
    {
        Violations.ShouldBeEmpty(
            Found().Where(file => !s_stillBreaks.ContainsKey(file.Path)).SelectMany(file => file.Names.Select(name => $"{file.Path}: {name}")),
            "app/ names no machine (ADR-221 D4): have the project of the machine hand in what is needed; do not add to the list");
    }

    [Fact]
    public void List_HoldsOnlyFilesThatStillBreakTheRule() =>
        s_stillBreaks.Keys.Except(Found().Select(file => file.Path)).Should().BeEmpty("a file that breaks nothing leaves the list");

    [Fact]
    public void List_HoldsNothingOfTheGame() =>
        s_stillBreaks.Keys.Where(path => path.StartsWith(Game, StringComparison.Ordinal)).Should().BeEmpty();

    [Fact]
    public void AppProjects_ReferenceNoWindowingOrInputPackage()
    {
        ProductionProject[] projects = [.. RepositoryLayout.Projects.Where(project => project.Layer == Layer)];

        projects.Should().NotBeEmpty();
        Violations.ShouldBeEmpty(
            projects.SelectMany(project => project.PackageReferences.Where(IsLibrary).Select(package => $"{project.AssemblyName} -> {package}")),
            "only the project of a machine brings a window (ADR-221 D4)");
    }

    [Theory]
    [InlineData("using Silk.NET.Windowing;", true)]
    [InlineData("class A { Silk.NET.Input.IInputContext? B; }", true)]
    [InlineData("class A { GameWindow? B; }", true)]
    [InlineData("class A { void B() => System.Diagnostics.Process.Start(\"a\"); }", true)]
    [InlineData("class A { object B() => new Process(); }", true)]
    [InlineData("class A { object B() => new ProcessStartInfo(); }", true)]
    [InlineData("class A { System.Diagnostics.Process? B; }", true)]
    [InlineData("class A { List<Process> B = []; }", true)]
    [InlineData("class A { object B() => System.Diagnostics.Process.GetCurrentProcess(); }", true)]
    [InlineData("using P = System.Diagnostics.Process;", true)]
    [InlineData("using E = System.Environment; class A { string? B => E.ProcessPath; }", true)]
    [InlineData("class A { bool B() => OperatingSystem.IsWindows(); }", true)]
    [InlineData("class A { object B() => RuntimeInformation.OSDescription; }", true)]
    [InlineData("class A { [LibraryImport(\"a\")] static partial void B(); }", true)]
    [InlineData("class A { [DllImport(\"a\")] static extern void B(); }", true)]
    [InlineData("class A { string B => AppContext.BaseDirectory; }", true)]
    [InlineData("class A { string B => global::System.AppContext.BaseDirectory; }", true)]
    [InlineData("class A { string B => AppDomain.CurrentDomain.BaseDirectory; }", true)]
    [InlineData("class A { string B => Environment.GetFolderPath(0); }", true)]
    [InlineData("class A { string B => typeof(A).Assembly.Location; }", true)]
    [InlineData("class A { string B => Directory.GetCurrentDirectory(); }", true)]
    [InlineData("using Silk.NET.OpenGL;", false)]
    [InlineData("class A { IGameWindow? B; }", false)]
    [InlineData("// Process.Start and AppContext.BaseDirectory\nclass A { }", false)]
    [InlineData("class A { void B(Timer timer) => timer.Start(); }", false)]
    [InlineData("class A { void Process() { } void B() { Process(); this.Process(); } }", false)]
    public void Rule_FindsANameOfTheMachine(string source, bool found) => Names(source).Any().Should().Be(found);

    private static bool IsLibrary(string name) => s_libraries.Any(library => name.StartsWith(library, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<(string Path, List<string> Names)> Found() =>
        RepositoryLayout.ScannedFiles(Layer)
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) && File.Exists(Path.Combine(RepositoryLayout.Root, file)))
            .Select(file => (file, Names: Names(File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))).ToList()))
            .Where(file => file.Names.Count > 0);

    private static IEnumerable<string> Names(string source)
    {
        SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();

        // "using P = System.Diagnostics.Process;": what is written as P is read as Process.
        Dictionary<string, string> aliases = root.DescendantNodes().OfType<UsingDirectiveSyntax>()
            .Where(used => used.Alias is not null && used.Name is not null)
            .ToDictionary(used => used.Alias!.Name.Identifier.ValueText, used => used.Name!.ToString().Split('.', ':')[^1], StringComparer.Ordinal);
        string Meant(string written) => aliases.GetValueOrDefault(written, written);

        foreach (SyntaxNode node in root.DescendantNodes())
        {
            string? name = node switch
            {
                UsingDirectiveSyntax { Name: { } used } when IsLibrary(used.ToString()) => used.ToString(),
                QualifiedNameSyntax qualified when IsLibrary(qualified.ToString()) && qualified.Parent is not (QualifiedNameSyntax or UsingDirectiveSyntax) => qualified.ToString(),
                MemberAccessExpressionSyntax access => Member(access, Meant),
                ObjectCreationExpressionSyntax { Type: var type } when Meant(type.ToString()).EndsWith("Process", StringComparison.Ordinal) => "new Process",
                AttributeSyntax attribute when s_types.Contains(attribute.Name.ToString()) => attribute.Name.ToString(),
                IdentifierNameSyntax identifier when s_types.Contains(Meant(identifier.Identifier.ValueText)) && !NamesAMember(identifier) =>
                    Meant(identifier.Identifier.ValueText),
                _ => null,
            };

            if (name is not null)
            {
                yield return name;
            }
        }
    }

    // A method may be called Process: "Process()" and "job.Process" hold none. A property of that name read alone is still taken for one.
    private static bool NamesAMember(IdentifierNameSyntax identifier) =>
        (identifier.Parent is MemberAccessExpressionSyntax access && access.Name == identifier)
        || identifier.Parent is MemberBindingExpressionSyntax
        || (identifier.Parent is InvocationExpressionSyntax call && call.Expression == identifier);

    // "System.AppContext.BaseDirectory" and "typeof(A).Assembly.Location" are read by their last two names.
    private static string? Member(MemberAccessExpressionSyntax access, Func<string, string> meant)
    {
        string owner = access.Expression switch
        {
            MemberAccessExpressionSyntax inner => inner.Name.Identifier.ValueText,
            SimpleNameSyntax simple => meant(simple.Identifier.ValueText),
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            _ => string.Empty,
        };
        string pair = $"{owner}.{access.Name.Identifier.ValueText}";
        return s_members.Contains(pair) ? pair : null;
    }
}
