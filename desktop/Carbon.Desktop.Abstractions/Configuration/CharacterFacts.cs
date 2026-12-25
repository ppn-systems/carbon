// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>One fact a character keeps on this client, a line per character: <c>prefix.id = value</c>.</summary>
/// <param name="prefix">The group's part of the keys.</param>
public abstract class CharacterFacts<T>(string prefix) : IPlayerFileGroup
    where T : notnull
{
    private readonly Dictionary<string, T> _byCharacter = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public string Prefix => prefix;

    /// <summary>Gets what is kept of <paramref name="characterId"/>.</summary>
    public bool TryGet(Guid characterId, out T value) => _byCharacter.TryGetValue(Key(characterId), out value!);

    /// <summary>Keeps <paramref name="value"/> for <paramref name="characterId"/>.</summary>
    public void Set(Guid characterId, T value) => _byCharacter[Key(characterId)] = value;

    /// <summary>Forgets what was kept of <paramref name="characterId"/>.</summary>
    public void Remove(Guid characterId) => _byCharacter.Remove(Key(characterId));

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        if (!Guid.TryParseExact(name, "n", out _) || !this.TryParse(value, out T? read))
        {
            return false;
        }

        _byCharacter[name] = read;
        return true;
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries()
    {
        foreach (KeyValuePair<string, T> entry in _byCharacter)
        {
            if (this.Format(entry.Value) is { Length: > 0 } text)
            {
                yield return (entry.Key, text);
            }
        }
    }

    private protected abstract bool TryParse(string value, [MaybeNullWhen(false)] out T result);

    private protected abstract string Format(T value);

    private static string Key(Guid characterId) => characterId.ToString("n");
}
