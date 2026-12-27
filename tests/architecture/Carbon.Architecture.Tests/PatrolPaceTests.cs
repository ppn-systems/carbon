// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Reflection;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// The client times a monster's steps to the pace the server walks its patrol at (ADR-179 D4). The client has no
/// reference to <c>Carbon.AI</c>, so the two numbers are held together here.
/// </summary>
public sealed class PatrolPaceTests
{
    [Fact]
    public void TheClientsPatrolShare_IsTheServers() =>
        Constant("Carbon.Desktop.Rendering", "Carbon.Desktop.Rendering.World.Actors.Motion.PatrolPaces", "Share")
            .Should().Be(Constant("Carbon.AI", "Carbon.AI.States.PatrolState", "PaceShare"));

    private static float Constant(string assembly, string type, string field) =>
        (float)Assembly.Load(assembly).GetType(type, throwOnError: true)!
            .GetField(field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!
            .GetRawConstantValue()!;
}
