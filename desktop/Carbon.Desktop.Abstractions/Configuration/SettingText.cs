// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>How a yes or no and a whole number stand in a player's file.</summary>
internal static class SettingText
{
    public static string Of(bool value) => value ? "true" : "false";

    public static string Of(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static bool TryRead(string value, out int number) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
}
