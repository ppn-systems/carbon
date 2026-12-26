// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>
/// Process-wide access to the client <see cref="ILocalizer"/> (ADR-023 D3), so widgets created with <c>new()</c>
/// can localize without constructor changes. The localizer loads <c>resources/localization</c> on first use;
/// the composition root picks the language with <see cref="Initialize(string?, Func{string, string?}?)"/>.
/// </summary>
public static class GameText
{
    private static readonly KeyBindings s_defaultKeys = new();

    /// <summary>Environment variable that forces the client language (e.g. <c>CARBON_LANG=vi</c>).</summary>
    public const string LanguageEnvironmentVariable = "CARBON_LANG";

    private static readonly Lock s_gate = new();
    private static readonly string[] s_structureKeys = BuildStructureKeys();
    private static readonly string[] s_structureHintKeys = [.. s_structureKeys.Select(k => k.Length > 0 ? k + ".hint" : k)];
    private static ILocalizer? s_current;

    /// <summary>Gets or sets the active localizer (tests may replace it).</summary>
    public static ILocalizer Current
    {
        get
        {
            ILocalizer? current = s_current;
            if (current is not null)
            {
                return current;
            }

            lock (s_gate)
            {
                s_current ??= CreateDefault();
                return s_current;
            }
        }

        set
        {
            ArgumentNullException.ThrowIfNull(value);
            s_current = value;
        }
    }

    /// <summary>Gets how the active language writes numbers (ADR-141).</summary>
    public static NumberText Numbers => Current.Locale.Numbers;

    /// <summary>
    /// Selects the startup language: <c>CARBON_LANG</c> wins, then <paramref name="savedLanguage"/>, then the manifest default (<c>en</c>).
    /// Unknown codes are ignored.
    /// </summary>
    /// <param name="savedLanguage">The language saved in the player's settings, if any.</param>
    /// <param name="readEnv">Optional environment reader (defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>).</param>
    /// <returns>The active locale code.</returns>
    public static string Initialize(string? savedLanguage, Func<string, string?>? readEnv = null) =>
        SelectLanguage(Current, savedLanguage, readEnv);

    /// <summary>
    /// Builds the startup localizer with <paramref name="overlayDirectories"/> applied in a single pass before
    /// selecting language, avoiding redundant template recompilation on modded boots (ADR-069).
    /// </summary>
    public static string Initialize(
        string? savedLanguage,
        IReadOnlyList<string>? overlayDirectories,
        Func<string, string?>? readEnv = null)
    {
        if (overlayDirectories is not { Count: > 0 })
        {
            return Initialize(savedLanguage, readEnv);
        }

        lock (s_gate)
        {
            if (s_current is null)
            {
                s_current = CreateDefault(overlayDirectories);
                return SelectLanguage(s_current, savedLanguage, readEnv);
            }
        }

        _ = ApplyModOverlays(overlayDirectories);
        return SelectLanguage(Current, savedLanguage, readEnv);
    }

    /// <summary>Applies the startup language precedence of <see cref="Initialize(string?, Func{string, string?}?)"/> to <paramref name="localizer"/>.</summary>
    /// <param name="localizer">The localizer to configure.</param>
    /// <param name="savedLanguage">The language saved in the player's settings, if any.</param>
    /// <param name="readEnv">Optional environment reader.</param>
    /// <returns>The active locale code.</returns>
    public static string SelectLanguage(ILocalizer localizer, string? savedLanguage, Func<string, string?>? readEnv = null)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        Func<string, string?> get = readEnv ?? Environment.GetEnvironmentVariable;
        if (get(LanguageEnvironmentVariable) is { Length: > 0 } forced && localizer.SetLanguage(forced))
        {
            return localizer.Language;
        }

        if (savedLanguage is { Length: > 0 })
        {
            _ = localizer.SetLanguage(savedLanguage);
        }

        return localizer.Language;
    }

    /// <summary>
    /// Merges overlay localization directories from community mod packs onto the active <see cref="Current"/> catalog (ADR-069).
    /// </summary>
    /// <returns>Total localized entries added or overridden across active mods.</returns>
    public static int ApplyModOverlays(IReadOnlyList<string> localizationDirectories)
    {
        ArgumentNullException.ThrowIfNull(localizationDirectories);
        return localizationDirectories.Count == 0 || Current is not IOverlayLocalizer target
            ? 0
            : target.ApplyOverlays(localizationDirectories);
    }

    /// <inheritdoc cref="Localizer.UseKeys"/>
    public static void UseKeys(KeyBindings keys)
    {
        if (Current is Localizer localizer)
        {
            localizer.UseKeys(keys);
        }
    }

    /// <summary>Gets the bindings in use, as last given to <see cref="UseKeys"/>. Read them; do not change them.</summary>
    public static KeyBindings Keys => Current is Localizer localizer ? localizer.Keys : s_defaultKeys;

    /// <summary>Gets the name of the key of <paramref name="action"/> as hints write it; allocation-free.</summary>
    public static string KeyName(GameAction action) => Current is Localizer localizer
        ? localizer.KeyName(action)
        : KeyNames.Of(KeyBindings.Default(action), Get);

    /// <inheritdoc cref="Localizer.CompactKeyName"/>
    public static string CompactKeyName(GameAction action) => Current is Localizer localizer
        ? localizer.CompactKeyName(action)
        : KeyNames.Compact(KeyBindings.Default(action));

    /// <inheritdoc cref="ILocalizer.Text(string)"/>
    public static string Get(string key) => Current.Text(key);

    /// <inheritdoc cref="ILocalizer.Format(string, ReadOnlySpan{TextArg})"/>
    public static string Format(string key, params ReadOnlySpan<TextArg> args) => Current.Format(key, args);

    /// <inheritdoc cref="ILocalizer.Plural(string, long, ReadOnlySpan{TextArg})"/>
    public static string Plural(string key, long count, params ReadOnlySpan<TextArg> args) => Current.Plural(key, count, args);

    /// <summary>Returns the localized name of an item (<c>item.&lt;code&gt;.name</c>), or <paramref name="fallbackName"/> when unknown.</summary>
    /// <param name="code">Stable item code from <c>items.json</c>.</param>
    /// <param name="fallbackName">The config <c>name</c> used when no locale has the key.</param>
    /// <returns>The display name.</returns>
    public static string ItemName(string code, string fallbackName) => Derived("item.", code, ".name", fallbackName);

    /// <summary>Returns the localized usage hint of an item (<c>item.&lt;code&gt;.hint</c>), or <paramref name="fallbackHint"/> when unknown.</summary>
    /// <param name="code">Stable item code from <c>items.json</c>.</param>
    /// <param name="fallbackHint">The config <c>actionHint</c> used when no locale has the key.</param>
    /// <returns>The hint text.</returns>
    public static string ItemHint(string code, string fallbackHint) => Derived("item.", code, ".hint", fallbackHint);

    /// <summary>Returns the localized name of a monster (<c>monster.&lt;id&gt;.name</c>), or <paramref name="fallbackName"/> when unknown.</summary>
    /// <param name="monsterId">Stable monster id from <c>monsters.json</c>.</param>
    /// <param name="fallbackName">The config <c>displayName</c> used when no locale has the key.</param>
    /// <returns>The display name.</returns>
    public static string MonsterName(string monsterId, string fallbackName) => Derived("monster.", monsterId, ".name", fallbackName);

    /// <summary>Returns the localized structure name (<c>structure.&lt;snake_case&gt;</c>, e.g. <c>structure.wood_wall</c>).</summary>
    /// <param name="type">The structure type.</param>
    /// <returns>The display name.</returns>
    public static string StructureName(StructureKind type)
    {
        int index = (int)type;
        return index > 0 && index < s_structureKeys.Length && s_structureKeys[index].Length > 0
            ? Current.Text(s_structureKeys[index])
            : type.ToString();
    }

    /// <summary>Returns what a structure does (<c>structure.&lt;snake_case&gt;.hint</c>), or an empty string when it says nothing.</summary>
    /// <param name="type">The structure type.</param>
    /// <returns>The hint.</returns>
    public static string StructureHint(StructureKind type)
    {
        int index = (int)type;
        return index > 0 && index < s_structureHintKeys.Length && s_structureHintKeys[index].Length > 0 &&
            Current.TryGet(s_structureHintKeys[index], out string hint)
            ? hint
            : string.Empty;
    }

    /// <summary>Returns the localization key of <paramref name="type"/> (<c>structure.wood_wall</c>).</summary>
    /// <param name="type">The structure type.</param>
    /// <returns>The key.</returns>
    public static string StructureKey(StructureKind type) => "structure." + ToSnakeCase(type.ToString());

    /// <summary>Returns the localization key of <paramref name="biome"/> (<c>biome.lush_plains</c>).</summary>
    /// <param name="biome">The biome.</param>
    /// <returns>The key.</returns>
    public static string BiomeKey(BiomeKind biome) => "biome." + ToSnakeCase(biome.ToString());

    /// <summary>Returns the localization key of a Dark Fantasy power realm (<c>power_realm.dreadlord_of_dusk.name</c>).</summary>
    public static string PowerRealmKey(string code) => $"power_realm.{code}.name";

    /// <summary>Resolves the localized Dark Fantasy power realm display name for <paramref name="code"/>.</summary>
    public static string PowerRealmName(string code) =>
        !string.IsNullOrEmpty(code) && Current.TryGet(PowerRealmKey(code), out string localized)
            ? localized
            : code;

    /// <summary>Converts a PascalCase identifier to <c>snake_case</c>.</summary>
    /// <param name="pascal">PascalCase text such as <c>LushPlains</c>.</param>
    /// <returns><c>lush_plains</c>.</returns>
    public static string ToSnakeCase(string pascal)
    {
        ArgumentNullException.ThrowIfNull(pascal);
        StringBuilder builder = new(pascal.Length + 4);
        for (int i = 0; i < pascal.Length; i++)
        {
            char c = pascal[i];
            if (char.IsUpper(c))
            {
                if (i > 0)
                {
                    _ = builder.Append('_');
                }

                _ = builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                _ = builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static string Derived(string prefix, string id, string suffix, string fallback)
    {
        ArgumentNullException.ThrowIfNull(id);
        ILocalizer current = Current;
        if (current is Localizer localizer)
        {
            return localizer.TryGetDerived(prefix, id, suffix, out string text) ? text : fallback;
        }

        return current.TryGet(string.Concat(prefix, id, suffix), out string fallbackText) ? fallbackText : fallback;
    }

    private static string[] BuildStructureKeys()
    {
        StructureKind[] values = Enum.GetValues<StructureKind>();
        int max = 0;
        for (int i = 0; i < values.Length; i++)
        {
            max = Math.Max(max, (int)values[i]);
        }

        string[] keys = new string[max + 1];
        Array.Fill(keys, string.Empty);
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] != StructureKind.None)
            {
                keys[(int)values[i]] = StructureKey(values[i]);
            }
        }

        return keys;
    }

    private static ILocalizer CreateDefault(IReadOnlyList<string>? overlayDirectories = null)
    {
        string? directory = LocaleCatalog.TryFindDirectory();
        if (directory is null)
        {
            Console.Error.WriteLine("[i18n] resources/localization not found; showing raw keys.");
            LocaleManifest manifest = new() { Locales = [new LocaleInfo { Code = LocaleCatalog.FallbackLocale, NativeName = "English" }] };
            return new Localizer(LocaleCatalog.FromTables(manifest, new Dictionary<string, IReadOnlyDictionary<string, string>>()));
        }

        return new Localizer(LocaleCatalog.Load(directory, overlayDirectories));
    }
}
