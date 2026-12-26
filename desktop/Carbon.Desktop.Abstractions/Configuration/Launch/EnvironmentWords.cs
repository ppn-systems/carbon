// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Abstractions.Configuration.Launch;

/// <summary>
/// Reads a word of the environment, one shape per method. A word that cannot be used reads as <see langword="null"/>,
/// so the caller keeps its own value. Numbers are written with the invariant culture.
/// </summary>
/// <param name="get">The environment's reader.</param>
public sealed class EnvironmentWords(Func<string, string?> get)
{
    private readonly Func<string, string?> _get = get ?? throw new ArgumentNullException(nameof(get));

    /// <summary>Gets the variable as it is, <see langword="null"/> only when it is not set.</summary>
    public string? Value(string name) => _get(name);

    /// <summary>Gets the variable as written, <see langword="null"/> when unset or empty.</summary>
    public string? Raw(string name) => _get(name) is { Length: > 0 } value ? value : null;

    /// <summary>Gets <see cref="Raw"/> without the spaces around it.</summary>
    public string? Text(string name) => this.Raw(name)?.Trim();

    /// <summary>Gets <see cref="Text"/> in lower case.</summary>
    public string? Word(string name) => this.Text(name)?.ToLowerInvariant();

    /// <summary>Gets whether the variable is exactly <c>1</c>.</summary>
    public bool Switch(string name) => string.Equals(_get(name), "1", StringComparison.Ordinal);

    /// <summary>Gets a whole number.</summary>
    public int? Whole(string name) =>
        int.TryParse(_get(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : null;

    /// <summary>Gets a number.</summary>
    public float? Number(string name) => NumberOf(_get(name));

    /// <summary>Gets an <c>x,y</c> pair.</summary>
    public (float X, float Y)? Point(string name) => PointOf(_get(name));

    /// <summary>Gets an <c>x,y</c> pair of whole numbers.</summary>
    public (int X, int Y)? Tile(string name) =>
        _get(name)?.Split(',') is [string x, string y] &&
        int.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out int column) &&
        int.TryParse(y, NumberStyles.Integer, CultureInfo.InvariantCulture, out int row)
            ? (column, row)
            : null;

    /// <summary>Gets a <c>WxH</c> size between 320 × 200 and 7680 × 4320.</summary>
    public (int Width, int Height)? Size(string name) =>
        this.Word(name)?.Split('x') is [string w, string h] &&
        int.TryParse(w, NumberStyles.Integer, CultureInfo.InvariantCulture, out int width) &&
        int.TryParse(h, NumberStyles.Integer, CultureInfo.InvariantCulture, out int height) &&
        width is >= 320 and <= 7680 && height is >= 200 and <= 4320
            ? (width, height)
            : null;

    /// <summary>Gets an <c>x,y[,seconds]</c> walk; without usable seconds the whole word is the direction and it does not end.</summary>
    public ((float X, float Y)? Direction, float Seconds) Walk(string name)
    {
        string? value = _get(name);
        return value?.Split(',') is [string x, string y, string seconds] && NumberOf(seconds) is float lasts
            ? (PointOf($"{x},{y}"), lasts)
            : (PointOf(value), float.PositiveInfinity);
    }

    private static float? NumberOf(string? value) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) ? number : null;

    private static (float X, float Y)? PointOf(string? value) =>
        value?.Split(',') is [string x, string y] && NumberOf(x) is float column && NumberOf(y) is float row ? (column, row) : null;
}
