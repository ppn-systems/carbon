// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;

namespace Carbon.Desktop.Rendering.Capture;

/// <summary>A folder of pictures named after when they were taken; a second picture of the same second gets a number.</summary>
public sealed class PictureFolder
{
    private readonly string _path;
    private readonly Func<string, Stream> _create;

    /// <summary>Keeps pictures in <paramref name="path"/>, made when the first one is written.</summary>
    public PictureFolder(string path)
        : this(path, static file => new FileStream(file, FileMode.CreateNew, FileAccess.Write))
    {
    }

    /// <summary>Makes each new file with <paramref name="create"/>, which refuses a name that is taken (tests).</summary>
    internal PictureFolder(string path, Func<string, Stream> create)
    {
        _path = path ?? throw new ArgumentNullException(nameof(path));
        _create = create;
    }

    /// <summary>Writes <paramref name="png"/> as a new file and returns its name; nothing is ever written over.</summary>
    public string Add(ReadOnlySpan<byte> png, DateTime taken)
    {
        _ = Directory.CreateDirectory(_path);
        string stamp = taken.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        for (int number = 1; ; number++)
        {
            string name = number == 1 ? $"{stamp}.png" : string.Create(CultureInfo.InvariantCulture, $"{stamp}_{number}.png");
            string file = Path.Combine(_path, name);
            Stream stream;
            try
            {
                stream = _create(file);
            }
            catch (IOException) when (File.Exists(file))
            {
                // An earlier picture holds the name.
                continue;
            }

            Write(stream, file, png);
            return name;
        }
    }

    // Half a picture is no picture: what could not be written is taken away again.
    private static void Write(Stream stream, string file, ReadOnlySpan<byte> png)
    {
        bool written = false;
        try
        {
            using (stream)
            {
                stream.Write(png);
            }

            written = true;
        }
        finally
        {
            if (!written)
            {
                File.Delete(file);
            }
        }
    }
}
