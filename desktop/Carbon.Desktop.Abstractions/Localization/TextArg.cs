// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;
using Carbon.Desktop.Abstractions.Localization.Text;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>
/// Named argument substituted into a <c>{name}</c> placeholder of a localized template (ADR-023 D2). Numbers are
/// written by the <see cref="NumberText"/> of the language that formats the template (ADR-141).
/// </summary>
public readonly struct TextArg
{
    private readonly string? _text;
    private readonly long _number;
    private readonly byte _decimals;
    private readonly Kind _kind;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextArg"/> struct with a text value.
    /// </summary>
    /// <param name="name">Placeholder name without braces.</param>
    /// <param name="value">Substituted text (already localized when it is player-facing).</param>
    public TextArg(string name, string? value)
        : this(name, value ?? string.Empty, 0, 0, Kind.Text)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TextArg"/> struct with a quantity, grouped from four digits.
    /// </summary>
    /// <param name="name">Placeholder name without braces.</param>
    /// <param name="value">Substituted quantity.</param>
    public TextArg(string name, long value)
        : this(name, null, value, 0, Kind.Quantity)
    {
    }

    /// <summary>Initializes a quantity beyond <see cref="long"/>, such as uncapped Power.</summary>
    /// <param name="name">Placeholder name without braces.</param>
    /// <param name="value">Substituted quantity.</param>
    public TextArg(string name, ulong value)
        : this(name, null, unchecked((long)value), 0, Kind.Large)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TextArg"/> struct with a decimal such as a cooldown, written with at
    /// most <paramref name="decimals"/> places. The value is stored scaled, so comparing and caching it never allocates.
    /// </summary>
    /// <param name="name">Placeholder name without braces.</param>
    /// <param name="value">Substituted value.</param>
    /// <param name="decimals">The most digits after the decimal mark (0..3).</param>
    public TextArg(string name, double value, int decimals)
        : this(name, null, Scale(value, decimals), (byte)decimals, Kind.Decimal)
    {
    }

    private TextArg(string name, string? text, long number, byte decimals, Kind kind)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, nameof(name));
        this.Name = name;
        _text = text;
        _number = number;
        _decimals = decimals;
        _kind = kind;
    }

    private enum Kind : byte
    {
        Text,
        Quantity,
        Large,
        Ungrouped,
        Decimal,
        Compact,
    }

    /// <summary>A number that is not a quantity (a coordinate, seed, port or id): never grouped.</summary>
    public static TextArg Ungrouped(string name, long value) => new(name, null, value, 0, Kind.Ungrouped);

    /// <summary>A quantity written compactly (<c>1.9M</c>), never rounded up.</summary>
    public static TextArg Compact(string name, ulong value) => new(name, null, unchecked((long)value), 0, Kind.Compact);

    /// <summary>
    /// A quantity that arrived as a digit string (a server notice): grouped when it is digits with an optional minus sign,
    /// else kept as it is.
    /// </summary>
    public static TextArg Digits(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number) && value[0] != '+'
            ? new TextArg(name, number)
            : new TextArg(name, value);
    }

    /// <summary>Gets the placeholder name.</summary>
    public string Name { get; }

    /// <summary>Returns whether this argument has the same name and value as <paramref name="other"/> (no allocation).</summary>
    /// <param name="other">The argument to compare.</param>
    /// <returns><see langword="true"/> when name and value match.</returns>
    public bool SameAs(in TextArg other) =>
        string.Equals(this.Name, other.Name, StringComparison.Ordinal)
        && _kind == other._kind
        && _number == other._number
        && _decimals == other._decimals
        && string.Equals(_text, other._text, StringComparison.Ordinal);

    /// <summary>Returns the substituted text, numbers with the marks of English; for a test double or a log line.</summary>
    public override string ToString()
    {
        StringBuilder builder = new();
        this.AppendTo(builder, NumberText.English);
        return builder.ToString();
    }

    /// <summary>Appends the argument value to <paramref name="builder"/> without boxing.</summary>
    /// <param name="builder">Destination builder.</param>
    /// <param name="numbers">The number marks of the language.</param>
    internal void AppendTo(StringBuilder builder, NumberText numbers)
    {
        if (_kind == Kind.Text)
        {
            _ = builder.Append(_text);
            return;
        }

        Span<char> digits = stackalloc char[NumberText.MaxLength];
        int length = _kind switch
        {
            Kind.Quantity => numbers.Quantity(_number, digits),
            Kind.Large => numbers.Quantity(unchecked((ulong)_number), digits),
            Kind.Ungrouped => NumberText.Ungrouped(_number, digits),
            Kind.Compact => numbers.Compact(unchecked((ulong)_number), digits),
            Kind.Decimal or Kind.Text or _ => numbers.Fraction(_number / Math.Pow(10, _decimals), _decimals, digits),
        };
        _ = builder.Append(digits[..length]);
    }

    private static long Scale(double value, int decimals)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)decimals, (uint)NumberText.MaxDecimals, nameof(decimals));
        return (long)Math.Round(value * Math.Pow(10, decimals), MidpointRounding.AwayFromZero);
    }
}
