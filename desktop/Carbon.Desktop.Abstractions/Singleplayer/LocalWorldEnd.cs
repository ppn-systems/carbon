// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// How a one-life world ended for its owner, as the host left it in the world's folder (ADR-202 D12). The list reads it;
/// what holds the end is the world's own database.
/// </summary>
/// <param name="Day">The day of the world the life ended on.</param>
/// <param name="RealmCode">The code of the power realm reached.</param>
public sealed record LocalWorldEnd(int Day, string RealmCode)
{
    /// <summary>The name of the file in the world's folder.</summary>
    public const string FileName = "end.ini";

    /// <summary>Reads the end of the world in <paramref name="worldDirectory"/>; <see langword="null"/> when it goes on.</summary>
    public static LocalWorldEnd? Read(string worldDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldDirectory);
        string path = Path.Combine(worldDirectory, FileName);
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            int day = 0;
            string realm = string.Empty;
            foreach (string line in File.ReadLines(path))
            {
                int equals = line.IndexOf('=', StringComparison.Ordinal);
                if (equals < 0)
                {
                    continue;
                }

                ReadOnlySpan<char> key = line.AsSpan(0, equals).Trim();
                string value = line[(equals + 1)..].Trim();
                if (key is "day")
                {
                    _ = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out day);
                }
                else if (key is "realm")
                {
                    realm = value;
                }
            }

            return day > 0 ? new LocalWorldEnd(day, realm) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
