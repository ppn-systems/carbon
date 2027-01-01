// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// Extends the static-mutable-state rule of <see cref="CodeHygieneTests"/> to the client (app/, desktop/, graphics/), as the
/// first audit suggested once TS-11 was known (audit round 2, TS-11 / COUP-*).
/// </summary>
public sealed class ClientStaticStateTests
{
    /// <summary>Existing static mutable fields in app/, desktop/ and graphics/. Entry format: <c>Namespace.Type.field</c>. Do NOT add entries.</summary>
    private static readonly HashSet<string> s_allowlist = new(StringComparer.Ordinal)
    {
        // Ambient "current" global written on locale change and read by widgets directly.
        // Audit round 2 COUP-2: expose through an injected ILocalizer instead.
        "Carbon.App.Abstractions.Localization.GameText.s_current",

        // [ThreadStatic] per-thread StringBuilder scratch (no cross-thread sharing; s_ prefix enforced by .editorconfig IDE1006).
        "Carbon.App.Abstractions.Localization.TextTemplate.s_builder",
    };

    [Fact]
    public void DesktopAndGraphics_ShouldNotHoldStaticMutableState()
    {
        Violations.ShouldBeEmpty(
            CodeHygieneTests.FindStaticMutableFields("app", "desktop", "graphics").Where(key => !s_allowlist.Contains(key)),
            "static mutable state is shared by every renderer and scene instance; own it on an instance (audit TS-11)");
    }

    [Fact]
    public void DesktopAndGraphics_ShouldNotHoldStaticTextCaches()
    {
        IEnumerable<Type> client = RepositoryLayout.AssembliesIn("app", "desktop", "graphics")
            .SelectMany(static entry => RepositoryLayout.GetTypesSafe(entry.Assembly));

        Violations.ShouldBeEmpty(
            FindStaticTextCaches(client),
            "a cached text belongs to the widget instance that draws it, or two of them overwrite each other");
    }

    [Fact]
    public void TextCacheRule_FindsAStaticCacheHeldAloneInAnArrayOrInACollection() =>
        Assert.Equal(
            [".s_array", ".s_label", ".s_list", ".s_text"],
            FindStaticTextCaches([typeof(TextCacheViolations)]).Select(static key => key[key.LastIndexOf('.')..]).Order(StringComparer.Ordinal));

    [Fact]
    public void Allowlist_ShouldNotContainStaleEntries()
    {
        HashSet<string> found = [.. CodeHygieneTests.FindStaticMutableFields("app", "desktop", "graphics")];
        Violations.ShouldBeEmpty(s_allowlist.Where(e => !found.Contains(e)), "fixed entries must be removed from the allowlist");
    }

    // A readonly static is still one cache for every instance, so initonly does not excuse a field here.
    private static IEnumerable<string> FindStaticTextCaches(IEnumerable<Type> types) =>
        from type in types
        where !CodeHygieneTests.IsCompilerOrToolGenerated(type)
        from field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
        where HoldsTextCache(field.FieldType)
        select $"{type.FullName}.{field.Name}";

    private static bool HoldsTextCache(Type type) =>
        type.Name is "CachedText" or "CachedLabel`1" ||
        (type.HasElementType && HoldsTextCache(type.GetElementType()!)) ||
        (type.IsGenericType && type.GetGenericArguments().Any(HoldsTextCache));

    private sealed class CachedText;

    private sealed class CachedLabel<TKey>;

    private static class TextCacheViolations
    {
        private static readonly CachedText s_text = new();
        private static readonly CachedLabel<int> s_label = new();
        private static readonly CachedText[] s_array = [s_text];
        private static readonly List<CachedLabel<int>> s_list = [s_label];

        internal static int Count => s_array.Length + s_list.Count;
    }
}
