// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// <c>Carbon.Runtime</c> is a server that any program can start (ADR-221 D8). What belongs to a program (its console,
/// process, environment, signals and folder) stays in the shell, <c>Carbon.Host</c>, and is handed over as values.
/// </summary>
public sealed class RuntimeBoundaryTests
{
    private const string Library = "server/Carbon.Runtime";

    // Types a library of the server never names.
    private static readonly HashSet<string> s_types = new(StringComparer.Ordinal)
    {
        "Console", "Process", "ProcessStartInfo", "PosixSignal", "PosixSignalRegistration", "AppContext", "AppDomain",
    };

    // Members of System.Environment and others that read or change the program around the library.
    private static readonly HashSet<string> s_members = new(StringComparer.Ordinal)
    {
        "Environment.CommandLine", "Environment.CurrentDirectory", "Environment.Exit", "Environment.ExitCode",
        "Environment.ExpandEnvironmentVariables", "Environment.FailFast", "Environment.GetCommandLineArgs",
        "Environment.GetEnvironmentVariable", "Environment.GetEnvironmentVariables", "Environment.GetFolderPath",
        "Environment.ProcessId", "Environment.ProcessPath", "Environment.SetEnvironmentVariable",
        "Directory.GetCurrentDirectory", "Assembly.GetEntryAssembly",
    };

    [Fact]
    public void Runtime_NamesNothingThatBelongsToTheProgram()
    {
        string[] files =
        [
            .. RepositoryLayout.TrackedFiles(Library)
                .Where(file => file.EndsWith(".cs", StringComparison.Ordinal))
                .Where(file => File.Exists(Path.Combine(RepositoryLayout.Root, file))),
        ];

        files.Should().NotBeEmpty("the guard must read the library");
        Violations.ShouldBeEmpty(
            files.SelectMany(file => Find(File.ReadAllText(Path.Combine(RepositoryLayout.Root, file)))
                .Select(found => $"{file}:{found}")),
            "the shell reads it and hands it to the library as a value (ADR-221 D8)");
    }

    [Theory]
    [InlineData("class C { void M() => Console.WriteLine(1); }")]
    [InlineData("class C { void M() => System.Console.In.ReadLine(); }")]
    [InlineData("class C { object M() => Process.GetCurrentProcess(); }")]
    [InlineData("class C { System.Diagnostics.Process? _parent; }")]
    [InlineData("class C { string? M() => Environment.GetEnvironmentVariable(\"A\"); }")]
    [InlineData("class C { string M() => System.Environment.CurrentDirectory; }")]
    [InlineData("class C { string M() => AppContext.BaseDirectory; }")]
    [InlineData("class C { PosixSignalRegistration? _term; }")]
    [InlineData("class C { void M() => AppDomain.CurrentDomain.ProcessExit += null; }")]
    [InlineData("class C { object M() => new ProcessStartInfo(\"a\"); }")]
    [InlineData("class C { string M() => typeof(C).Assembly.Location; }")]
    [InlineData("class C { string M() => Assembly.GetExecutingAssembly().Location; }")]
    public void Rule_WhenTheLibraryNamesWhatBelongsToTheProgram_ReportsIt(string source) => Find(source).Should().ContainSingle();

    [Theory]
    [InlineData("class C { long M() => Environment.TickCount64; }")]
    [InlineData("using Nalix.Environment.Configuration; class C { }")]
    [InlineData("class C { void Process() { } void M() => this.Process(); }")]
    [InlineData("/// <summary>The Console of the shell.</summary>\nclass C { string S = \"Console\"; }")]
    public void Rule_WhenTheLibraryKeepsToItself_ReportsNothing(string source) => Find(source).Should().BeEmpty();

    private static List<string> Find(string source) =>
        [.. CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(IsForbidden)
            .Select(name => $"{name.GetLocation().GetLineSpan().StartLinePosition.Line + 1}: {name.Parent}")];

    private static bool IsForbidden(IdentifierNameSyntax name)
    {
        string word = name.Identifier.ValueText;
        string owner = name.Parent switch
        {
            MemberAccessExpressionSyntax access when access.Name == name => Last(access.Expression.ToString()),
            QualifiedNameSyntax qualified when qualified.Right == name => Last(qualified.Left.ToString()),
            _ => string.Empty,
        };
        // The folder of the executable, however the assembly was reached.
        if (word == "Location" && name.Parent is MemberAccessExpressionSyntax located && located.Name == name &&
            located.Expression.ToString().Contains("Assembly", StringComparison.Ordinal))
        {
            return true;
        }

        if (s_members.Contains($"{owner}.{word}"))
        {
            return true;
        }

        // A method of our own may share a type's name; what is called on an object is not the type.
        bool ownMethod = name.Parent is InvocationExpressionSyntax ||
            (name.Parent is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member && member.Name == name);
        return !ownMethod && s_types.Contains(word);
    }

    private static string Last(string qualified) => qualified[(qualified.LastIndexOf('.') + 1)..];
}
