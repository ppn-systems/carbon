// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// A method of <c>engine/</c> or <c>server/</c> takes at most seven parameters. One that takes more passes values that travel together,
/// or does more than one job: name the values as a <c>readonly record struct</c>, split the method, or give a chain
/// that hands the same values on a type that holds them. Not counted: what the compiler makes, a method that carries
/// <c>[LoggerMessage]</c> (the generator gives its shape: one parameter for each named value), and overrides and
/// implementations whose shape a type outside these two layers gives. The methods that were over when the rule came to
/// <c>server/</c> are listed, and that list only shrinks.
/// </summary>
public sealed partial class MethodSizeTests
{
    private const int MostParameters = 7;
    private const string AllowlistPath = "tests/architecture/Carbon.Architecture.Tests/MethodSizeAllowlist.txt";

    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private interface IShapedElsewhere
    {
        int Take(int a, int b, int c, int d, int e, int f, int g, int h);
    }

    [Fact]
    public void Methods_ShouldTakeAtMostSevenParameters()
    {
        HashSet<string> allowed = ReadAllowlist();

        Violations.ShouldBeEmpty(
            OversizedMethods().Where(name => !allowed.Contains(name)),
            "a method takes at most seven parameters: group the values that travel together, do not add it to the list");
    }

    [Fact]
    public void Allowlist_ShouldNameOnlyMethodsStillOverTheLimit()
    {
        HashSet<string> oversized = [.. OversizedMethods()];

        Violations.ShouldBeEmpty(
            ReadAllowlist().Where(name => !oversized.Contains(name)),
            $"the list only shrinks: remove from {AllowlistPath} what is no longer over the limit");
    }

    [Theory]
    [InlineData(typeof(Takers), nameof(Takers.Eight), true)]
    [InlineData(typeof(Takers), nameof(Takers.Seven), false)]
    [InlineData(typeof(Takers), nameof(Takers.Take), false)]
    [InlineData(typeof(Overriding), nameof(Overriding.Shaped), false)]
    [InlineData(typeof(Carried), "Deconstruct", false)]
    [InlineData(typeof(Logging), nameof(Logging.Eight), false)]
    public void Guard_CountsTheParametersOfAMethodDeclaredInSource(Type type, string method, bool oversized)
    {
        ArgumentNullException.ThrowIfNull(type);

        Assembly[] owned = [typeof(object).Assembly];

        IsOversized(type.GetMethod(method, Declared)!, owned).Should().Be(oversized);
    }

    private static IEnumerable<string> OversizedMethods()
    {
        Assembly[] owned = [.. RepositoryLayout.AssembliesIn("engine", "server").Select(a => a.Assembly)];

        return owned
            .SelectMany(RepositoryLayout.GetTypesSafe)
            .Where(type => !type.IsDefined(typeof(CompilerGeneratedAttribute), false))
            .SelectMany(type => type.GetMethods(Declared))
            .Where(method => IsOversized(method, owned))
            .Select(method => $"{method.DeclaringType!.FullName}.{method.Name}({method.GetParameters().Length})");
    }

    private static bool IsOversized(MethodInfo method, Assembly[] owned) =>
        method.GetParameters().Length > MostParameters
        && !method.IsDefined(typeof(CompilerGeneratedAttribute), false)
        && !method.IsDefined(typeof(LoggerMessageAttribute), false)
        && method.Name is not ("BeginInvoke" or "EndInvoke")
        && method.GetBaseDefinition() == method
        && !IsShapedOutside(method, owned);

    private static bool IsShapedOutside(MethodInfo method, Assembly[] owned)
    {
        Type type = method.DeclaringType!;

        return !type.IsInterface
            && type.GetInterfaces()
                .Where(contract => !owned.Contains(contract.Assembly))
                .Any(contract => type.GetInterfaceMap(contract).TargetMethods.Contains(method));
    }

    private static HashSet<string> ReadAllowlist() =>
        [.. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, AllowlistPath))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))];

    private record Carried(int A, int B, int C, int D, int E, int F, int G, int H);

    private static partial class Logging
    {
        [LoggerMessage(Level = LogLevel.Debug, Message = "{A} {B} {C} {D} {E} {F} {G}")]
        public static partial void Eight(ILogger logger, int a, int b, int c, int d, int e, int f, int g);
    }

    private abstract class Base
    {
        public abstract int Shaped(int a, int b, int c, int d, int e, int f, int g, int h);
    }

    private sealed class Overriding : Base
    {
        public override int Shaped(int a, int b, int c, int d, int e, int f, int g, int h) => a + b + c + d + e + f + g + h;
    }

    private sealed class Takers : IShapedElsewhere
    {
        public static int Eight(int a, int b, int c, int d, int e, int f, int g, int h) => a + b + c + d + e + f + g + h;

        public static int Seven(int a, int b, int c, int d, int e, int f, int g) => a + b + c + d + e + f + g;

        public int Take(int a, int b, int c, int d, int e, int f, int g, int h) => Eight(a, b, c, d, e, f, g, h);
    }
}
