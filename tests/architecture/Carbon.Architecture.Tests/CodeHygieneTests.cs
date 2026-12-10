// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// Cross-layer hygiene rules: no <c>async void</c>, no static mutable state in contracts/engine/server. Naming rules live in
/// <see cref="NamingConventionTests"/>.
/// </summary>
public sealed class CodeHygieneTests
{
    /// <summary>Generic collection types whose <c>static readonly</c> instances are still shared mutable state.</summary>
    private static readonly HashSet<string> s_mutableCollectionDefinitions = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.List`1",
        "System.Collections.Generic.Dictionary`2",
        "System.Collections.Generic.HashSet`1",
        "System.Collections.Generic.Queue`1",
        "System.Collections.Generic.Stack`1",
        "System.Collections.Generic.SortedDictionary`2",
        "System.Collections.Generic.SortedSet`1",
        "System.Collections.Generic.LinkedList`1",
        "System.Collections.Concurrent.ConcurrentDictionary`2",
        "System.Collections.Concurrent.ConcurrentQueue`1",
        "System.Collections.Concurrent.ConcurrentBag`1",
    };

    /// <summary>
    /// Existing static mutable fields in contracts/, engine/, and server/. Entry format: <c>Namespace.Type.field</c>.
    /// Do NOT add new entries: inject state through instances owned by the world/host instead.
    /// </summary>
    private static readonly HashSet<string> s_staticMutableStateAllowlist = new(StringComparer.Ordinal)
    {
        // --- Accepted by design ---
        // Process-wide generic type-id counters (Interlocked); ids are per-type, not per-world state.
        "Carbon.Simulation.ECS.EntityRegistry.s_nextAttachmentTypeId",
        "Carbon.Simulation.ECS.EntityRegistry.s_nextComponentTypeId",
        "Carbon.Simulation.World.WorldSimulation.s_nextEventTypeId",

        // [ThreadStatic] per-thread scratch buffers for world generation (no cross-thread sharing; s_ prefix enforced by .editorconfig IDE1006).
        "Carbon.Maps.Building.Rooms.RoomDetector.s_enclosureScratch",
        "Carbon.Maps.Generators.ProceduralWorldGenerator.s_chunkSamples",
    };

    [Fact]
    public void ProductionCode_ShouldNotDeclareAsyncVoidMethods()
    {
        List<string> violations = [];
        foreach ((ProductionProject _, Assembly assembly) in RepositoryLayout.Assemblies)
        {
            foreach (Type type in RepositoryLayout.GetTypesSafe(assembly))
            {
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (method.ReturnType == typeof(void) && method.IsDefined(typeof(AsyncStateMachineAttribute), false))
                    {
                        violations.Add($"{type.FullName}.{method.Name}");
                    }
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "async void swallows exceptions into the synchronization context and cannot be awaited; return Task/ValueTask");
    }

    [Fact]
    public void EngineAndServer_ShouldNotHoldStaticMutableState()
    {
        List<string> violations = [.. FindStaticMutableFields()
            .Where(key => !s_staticMutableStateAllowlist.Contains(key))];

        Violations.ShouldBeEmpty(violations, "static mutable state breaks multi-world hosting, test isolation, and thread safety");
    }

    [Fact]
    public void StaticMutableStateAllowlist_ShouldNotContainStaleEntries()
    {
        HashSet<string> found = [.. FindStaticMutableFields()];
        Violations.ShouldBeEmpty(s_staticMutableStateAllowlist.Where(e => !found.Contains(e)), "fixed entries must be removed from the allowlist");
    }

    private static IEnumerable<string> FindStaticMutableFields() => FindStaticMutableFields("contracts", "engine", "server");

    /// <summary>Non-readonly statics and <c>static readonly</c> mutable collections declared in <paramref name="layers"/>.</summary>
    internal static IEnumerable<string> FindStaticMutableFields(params string[] layers)
    {
        foreach ((ProductionProject _, Assembly assembly) in RepositoryLayout.AssembliesIn(layers))
        {
            foreach (Type type in RepositoryLayout.GetTypesSafe(assembly))
            {
                if (IsCompilerOrToolGenerated(type))
                {
                    continue;
                }

                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsLiteral)
                    {
                        continue;
                    }

                    bool mutableReference = !field.IsInitOnly;
                    bool mutableCollection = field.IsInitOnly && field.FieldType.IsGenericType &&
                        s_mutableCollectionDefinitions.Contains(field.FieldType.GetGenericTypeDefinition().FullName!);

                    if (mutableReference || mutableCollection)
                    {
                        yield return $"{type.FullName}.{field.Name}";
                    }
                }
            }
        }
    }

    // Coverlet (CI "XPlat Code Coverage") injects Coverlet.Core.Instrumentation.Tracker.* types with static hit counters.
    private static bool IsCoverageInstrumentation(Type type) =>
        type.Namespace?.StartsWith("Coverlet.", StringComparison.Ordinal) == true;

    internal static bool IsCompilerOrToolGenerated(Type type)
    {
        for (Type? cursor = type; cursor is not null; cursor = cursor.DeclaringType)
        {
            // PacketRegistryGenerated (*.AutoGenerated) and codec formatters (*.AutoGenerated.Formatter)
            // are emitted by Nalix source generators without [GeneratedCode].
            if (cursor.IsDefined(typeof(CompilerGeneratedAttribute), false) ||
                cursor.IsDefined(typeof(GeneratedCodeAttribute), false) ||
                typeof(JsonSerializerContext).IsAssignableFrom(cursor) ||
                cursor.Name.StartsWith('<') ||
                IsCoverageInstrumentation(cursor) ||
                IsNalixGeneratedType(cursor))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNalixGeneratedType(Type cursor) =>
        cursor.Namespace is string ns &&
        ((cursor.Name == "PacketRegistryGenerated" && ns.EndsWith(".AutoGenerated", StringComparison.Ordinal)) ||
         ns.EndsWith(".AutoGenerated.Formatter", StringComparison.Ordinal));
}
