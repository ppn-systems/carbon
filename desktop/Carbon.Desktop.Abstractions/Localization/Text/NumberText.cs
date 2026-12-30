// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Abstractions.Localization.Text;

/// <summary>
/// Writes every number a player reads with the marks of one language (ADR-141). The span forms allocate nothing.
/// A number that is not a quantity (a coordinate, seed, port or id) goes through <see cref="Ungrouped(long)"/>.
/// </summary>
public sealed class NumberText
{
    /// <summary>The longest number the span forms write; a destination this long always fits.</summary>
    public const int MaxLength = 32;

    /// <summary>The most decimal places <see cref="Fraction(double, int)"/> writes.</summary>
    public const int MaxDecimals = 3;

    private static readonly string[] s_decimalFormats = ["#,0", "#,0.#", "#,0.##", "#,0.###"];
    private static readonly char[] s_compactSuffixes = ['K', 'M', 'B', 'T'];

    private readonly NumberFormatInfo _marks;

    /// <summary>Initializes a new instance of the <see cref="NumberText"/> class.</summary>
    /// <param name="group">The mark between each three digits of a quantity.</param>
    /// <param name="decimalMark">The mark before the decimals.</param>
    public NumberText(char group, char decimalMark)
    {
        if (group == decimalMark || char.IsAsciiDigit(group) || char.IsAsciiDigit(decimalMark))
        {
            throw new ArgumentException("The group and decimal marks must be two different characters, neither a digit.", nameof(group));
        }

        _marks = new NumberFormatInfo
        {
            NumberGroupSeparator = group.ToString(),
            NumberDecimalSeparator = decimalMark.ToString(),
        };
    }

    /// <summary>Gets the marks of English, those of a locale that was not read from <c>locales.ini</c>.</summary>
    public static NumberText English { get; } = new(',', '.');

    /// <summary>Writes a quantity, grouped from four digits.</summary>
    /// <param name="value">The quantity.</param>
    /// <param name="destination">Where to write, <see cref="MaxLength"/> long.</param>
    /// <returns>The characters written.</returns>
    public int Quantity(long value, Span<char> destination) =>
        value.TryFormat(destination, out int written, s_decimalFormats[0], _marks) ? written : 0;

    /// <inheritdoc cref="Quantity(long, Span{char})"/>
    public int Quantity(ulong value, Span<char> destination) =>
        value.TryFormat(destination, out int written, s_decimalFormats[0], _marks) ? written : 0;

    /// <summary>Returns a quantity, grouped from four digits.</summary>
    public string Quantity(long value) => value.ToString(s_decimalFormats[0], _marks);

    /// <inheritdoc cref="Quantity(long)"/>
    public string Quantity(ulong value) => value.ToString(s_decimalFormats[0], _marks);

    /// <summary>Writes a number that is not a quantity: digits only, in every language.</summary>
    /// <param name="value">The coordinate, seed, port or id.</param>
    /// <param name="destination">Where to write, <see cref="MaxLength"/> long.</param>
    /// <returns>The characters written.</returns>
    public static int Ungrouped(long value, Span<char> destination) =>
        value.TryFormat(destination, out int written, default, CultureInfo.InvariantCulture) ? written : 0;

    /// <summary>Returns a number that is not a quantity: digits only, in every language.</summary>
    public static string Ungrouped(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc cref="Ungrouped(long)"/>
    public static string Ungrouped(ulong value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Writes <paramref name="value"/> rounded to at most <paramref name="places"/> decimals, without a tail.</summary>
    /// <param name="value">The value.</param>
    /// <param name="places">The most decimals (0 to <see cref="MaxDecimals"/>).</param>
    /// <param name="destination">Where to write, <see cref="MaxLength"/> long.</param>
    /// <returns>The characters written.</returns>
    public int Fraction(double value, int places, Span<char> destination)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)places, (uint)MaxDecimals, nameof(places));

        // Rounded as a decimal, so 7.45 is 7,5 and nothing is written as -0.
        decimal rounded = Math.Round((decimal)value, places, MidpointRounding.AwayFromZero);
        return rounded.TryFormat(destination, out int written, s_decimalFormats[places], _marks) ? written : 0;
    }

    /// <summary>Returns <paramref name="value"/> rounded to at most <paramref name="places"/> decimals, without a tail.</summary>
    public string Fraction(double value, int places)
    {
        Span<char> buffer = stackalloc char[MaxLength];
        return new string(buffer[..this.Fraction(value, places, buffer)]);
    }

    /// <summary>Returns <paramref name="percent"/> (35 for 35%) with at most <paramref name="places"/> decimals and the sign.</summary>
    public string Percent(double percent, int places)
    {
        Span<char> buffer = stackalloc char[MaxLength + 1];
        int length = this.Fraction(percent, places, buffer);
        buffer[length++] = '%';
        return new string(buffer[..length]);
    }

    /// <summary>
    /// Writes <paramref name="value"/> compactly: whole below a thousand, else one truncated decimal and K, M, B or T.
    /// It never says more than there is.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="destination">Where to write, <see cref="MaxLength"/> long.</param>
    /// <returns>The characters written.</returns>
    public int Compact(ulong value, Span<char> destination)
    {
        if (value < 1_000UL)
        {
            return this.Quantity(value, destination);
        }

        ulong unit = 1_000UL;
        int step = 0;
        while (step < s_compactSuffixes.Length - 1 && value / unit >= 1_000UL)
        {
            unit *= 1_000UL;
            step++;
        }

        ulong tenths = value / (unit / 10UL);
        int length = this.Quantity(tenths / 10UL, destination);
        if (tenths % 10UL != 0UL)
        {
            destination[length++] = _marks.NumberDecimalSeparator[0];
            destination[length++] = (char)('0' + (tenths % 10UL));
        }

        destination[length++] = s_compactSuffixes[step];
        return length;
    }

    /// <summary>Returns <paramref name="value"/> as <see cref="Compact(ulong, Span{char})"/> writes it.</summary>
    public string Compact(ulong value)
    {
        Span<char> buffer = stackalloc char[MaxLength];
        return new string(buffer[..this.Compact(value, buffer)]);
    }
}
