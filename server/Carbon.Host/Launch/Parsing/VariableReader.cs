// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Runtime.Launch;
using System;
using System.Globalization;
using System.Linq;

namespace Carbon.Host.Launch.Parsing;

/// <summary>
/// The one reader of words: a variable is read as text, a number in a range, a switch or a word of a list. A variable
/// that is unset or blank is not set; one that holds anything else than it may refuses the start (ADR-128).
/// </summary>
public sealed class VariableReader(Func<string, string?> readEnv)
{
    private readonly Func<string, string?> _readEnv = readEnv ?? throw new ArgumentNullException(nameof(readEnv));

    /// <summary>The trimmed text, or <see langword="null"/> when the variable is not set.</summary>
    public string? Text(string name) => _readEnv(name) is { } raw && !string.IsNullOrWhiteSpace(raw) ? raw.Trim() : null;

    /// <summary>
    /// The trimmed text of a secret, or <see langword="null"/> when it is unset or empty. Blank text is returned as empty,
    /// so that the secret's own rule refuses it instead of another secret being taken in its place.
    /// </summary>
    public string? SecretText(string name) => _readEnv(name) is { Length: > 0 } raw ? raw.Trim() : null;

    /// <summary>A whole number from <paramref name="min"/> to <paramref name="max"/>.</summary>
    public ulong? Number(string name, ulong min, ulong max) =>
        this.Text(name) is not { } raw
            ? null
            : ulong.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong value) && value >= min && value <= max
                ? value
                : throw Refusal(name, string.Create(CultureInfo.InvariantCulture, $"a whole number from {min} to {max}"), raw);

    /// <summary><c>1</c>, <c>0</c>, <c>true</c> or <c>false</c>, in any case.</summary>
    public bool? Switch(string name) => this.Word<bool>(name, [("1", true), ("0", false), ("true", true), ("false", false)]);

    /// <summary>The value of one of <paramref name="words"/>, in any case.</summary>
    /// <param name="name">Variable name.</param>
    /// <param name="words">The words and what each means.</param>
    /// <param name="quote">
    /// Whether the refusal shows what stood there; off where a secret could have been pasted into the wrong variable.
    /// </param>
    public T? Word<T>(string name, ReadOnlySpan<(string Word, T Value)> words, bool quote = true)
        where T : struct
    {
        if (this.Text(name) is not { } raw)
        {
            return null;
        }

        foreach ((string word, T value) in words)
        {
            if (string.Equals(word, raw, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        string[] offered = [.. words.ToArray().Select(static w => $"'{w.Word}'")];
        string list = offered.Length == 1 ? offered[0] : $"{string.Join(", ", offered[..^1])} or {offered[^1]}";
        throw quote ? Refusal(name, list, raw) : new RefusedSettingException($"{name} must be {list}.");
    }

    /// <summary>The sentence that stops the start: the variable, what it may be and what stood there.</summary>
    public static RefusedSettingException Refusal(string name, string expected, string stood) =>
        RefusedSettingException.Of(name, expected, stood);
}
