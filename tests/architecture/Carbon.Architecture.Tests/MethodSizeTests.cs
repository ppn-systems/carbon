// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// A method of <c>engine/</c> takes at most seven parameters. One that takes more passes values that travel together,
/// or does more than one job: name the values as a <c>readonly record struct</c>, split the method, or give a chain
/// that hands the same values on a type that holds them. Not counted: what the compiler makes, and overrides and
/// implementations whose shape a type outside <c>engine/</c> gives.
/// </summary>
public sealed class MethodSizeTests
{
    private const int MostParameters = 7;

    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private interface IShapedElsewhere
    {
        int Take(int a, int b, int c, int d, int e, int f, int g, int h);
    }

    [Fact]
    public void Methods_ShouldTakeAtMostSevenParameters() =>
        Violations.ShouldBeEmpty(OversizedMethods(), "a method takes at most seven parameters: group the values that travel together");

    [Theory]
    [InlineData(typeof(Takers), nameof(Takers.Eight), true)]
    [InlineData(typeof(Takers), nameof(Takers.Seven), false)]
    [InlineData(typeof(Takers), nameof(Takers.Take), false)]
    [InlineData(typeof(Overriding), nameof(Overriding.Shaped), false)]
    [InlineData(typeof(Carried), "Deconstruct", false)]
    public void Guard_CountsTheParametersOfAMethodDeclaredInSource(Type type, string method, bool oversized)
    {
        ArgumentNullException.ThrowIfNull(type);

        Assembly[] owned = [typeof(object).Assembly];

        IsOversized(type.GetMethod(method, Declared)!, owned).Should().Be(oversized);
    }

    private static IEnumerable<string> OversizedMethods()
    {
        Assembly[] engine = [.. RepositoryLayout.AssembliesIn("engine").Select(a => a.Assembly)];

        return engine
            .SelectMany(RepositoryLayout.GetTypesSafe)
            .Where(type => !type.IsDefined(typeof(CompilerGeneratedAttribute), false))
            .SelectMany(type => type.GetMethods(Declared))
            .Where(method => IsOversized(method, engine))
            .Select(method => $"{method.DeclaringType!.FullName}.{method.Name}({method.GetParameters().Length})");
    }

    private static bool IsOversized(MethodInfo method, Assembly[] owned) =>
        method.GetParameters().Length > MostParameters
        && !method.IsDefined(typeof(CompilerGeneratedAttribute), false)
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

    private record Carried(int A, int B, int C, int D, int E, int F, int G, int H);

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
