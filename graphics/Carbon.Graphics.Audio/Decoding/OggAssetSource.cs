// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using NVorbis;

namespace Carbon.Graphics.Audio.Decoding;

/// <summary>Ogg Vorbis files under an audio root directory, decoded with NVorbis (MIT, fully managed, ADR-057).</summary>
public sealed class OggAssetSource : IAudioAssetSource
{
    private readonly string _root;

    /// <summary>Initializes a new instance of the <see cref="OggAssetSource"/> class.</summary>
    /// <param name="root">The <c>resources/audio</c> directory.</param>
    public OggAssetSource(string root) => _root = root ?? throw new ArgumentNullException(nameof(root));

    /// <inheritdoc />
    public bool TryLoadClip(string file, out PcmClip clip)
    {
        clip = null!;
        string path = Path.Combine(_root, file);
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using VorbisReader reader = new(path);
            int channels = reader.Channels;
            long total = reader.TotalSamples * channels;
            if (channels is < 1 or > 2 || total <= 0 || total > int.MaxValue)
            {
                return false;
            }

            float[] floats = new float[total];
            int read = 0;
            while (read < floats.Length)
            {
                int n = reader.ReadSamples(floats, read, floats.Length - read);
                if (n <= 0)
                {
                    break;
                }

                read += n;
            }

            short[] samples = new short[read];
            Convert(floats.AsSpan(0, read), samples);
            clip = new PcmClip(samples, channels, reader.SampleRate);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public IPcmSource? OpenStream(string file)
    {
        string path = Path.Combine(_root, file);
        if (!File.Exists(path))
        {
            return null;
        }

        VorbisReader? reader = null;
        try
        {
            reader = new VorbisReader(path);
            if (reader.Channels is < 1 or > 2)
            {
                reader.Dispose();
                return null;
            }

            OggPcmSource stream = new(reader);
            reader = null;
            return stream;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            reader?.Dispose();
            return null;
        }
    }

    /// <summary>Converts float samples to clamped signed 16-bit.</summary>
    /// <param name="source">Float samples in <c>-1..1</c>.</param>
    /// <param name="destination">Destination (at least as long as <paramref name="source"/>).</param>
    internal static void Convert(ReadOnlySpan<float> source, Span<short> destination)
    {
        for (int i = 0; i < source.Length; i++)
        {
            float v = Math.Clamp(source[i], -1f, 1f);
            destination[i] = (short)(v * short.MaxValue);
        }
    }

    private sealed class OggPcmSource : IPcmSource
    {
        private readonly VorbisReader _reader;
        private float[] _floats = new float[8192];

        public OggPcmSource(VorbisReader reader) => _reader = reader;

        public int Channels => _reader.Channels;

        public int SampleRate => _reader.SampleRate;

        public int Read(Span<short> destination)
        {
            if (_floats.Length < destination.Length)
            {
                _floats = new float[destination.Length];
            }

            int written = 0;
            bool rewound = false;
            while (written < destination.Length)
            {
                int n = _reader.ReadSamples(_floats, 0, destination.Length - written);
                if (n <= 0)
                {
                    if (rewound)
                    {
                        break;
                    }

                    _reader.SamplePosition = 0;
                    rewound = true;
                    continue;
                }

                rewound = false;
                Convert(_floats.AsSpan(0, n), destination.Slice(written, n));
                written += n;
            }

            return written;
        }

        public void Dispose() => _reader.Dispose();
    }
}
