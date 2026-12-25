// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;

namespace Carbon.Desktop.Rendering.Capture;

/// <summary>A folder of pictures named after when they were taken; a second picture of the same second gets a number.</summary>
public sealed class PictureFolder(string path)
{
    private readonly string _path = path ?? throw new ArgumentNullException(nameof(path));

    /// <summary>Writes <paramref name="png"/> as a new file and returns its name; nothing is ever written over.</summary>
    public string Add(ReadOnlySpan<byte> png, DateTime taken)
    {
        _ = Directory.CreateDirectory(_path);
        string stamp = taken.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        for (int number = 1; ; number++)
        {
            string name = number == 1 ? $"{stamp}.png" : string.Create(CultureInfo.InvariantCulture, $"{stamp}_{number}.png");
            string file = Path.Combine(_path, name);
            try
            {
                using FileStream stream = new(file, FileMode.CreateNew, FileAccess.Write);
                stream.Write(png);
                return name;
            }
            catch (IOException) when (File.Exists(file))
            {
                // An earlier picture holds the name.
            }
        }
    }
}
