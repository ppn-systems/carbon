// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using NVorbis;

namespace Carbon.Graphics.Audio.Decoding;

/// <summary>Ogg Vorbis files under a single audio root directory, decoded with NVorbis (MIT, fully managed, ADR-057).</summary>
public sealed class OggAssetSource : IAudioAssetSource
{
    private readonly string _root;

    /// <summary>Initializes a new instance of the <see cref="OggAssetSource"/> class.</summary>
    /// <param name="root">The <c>resources/audio</c> or mod audio overlay directory.</param>
    public OggAssetSource(string root) =>
        _root = root ?? throw new ArgumentNullException(nameof(root));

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
            float clamped = Math.Clamp(source[i], -1f, 1f);
            int sample = (int)MathF.Round(clamped * short.MaxValue);
            destination[i] = (short)Math.Clamp(sample, short.MinValue, short.MaxValue);
        }
    }

    private sealed class OggPcmSource : IPcmSource
    {
        private readonly VorbisReader _reader;
        private readonly float[] _scratch = new float[4096];

        public OggPcmSource(VorbisReader reader) => _reader = reader;

        public int Channels => _reader.Channels;

        public int SampleRate => _reader.SampleRate;

        public int Read(Span<short> destination)
        {
            // NVorbis decodes whole frames only, and the scratch is smaller than a stereo chunk: fill it in parts.
            int channels = _reader.Channels;
            int total = destination.Length - (destination.Length % channels);
            int written = 0;
            bool rewound = false;
            while (written < total)
            {
                int got = _reader.ReadSamples(_scratch, 0, Math.Min(total - written, _scratch.Length));
                if (got > 0)
                {
                    Convert(_scratch.AsSpan(0, got), destination[written..]);
                    written += got;
                    rewound = false;
                }
                else if (rewound || !this.TryRewind())
                {
                    // Nothing even from the start: an empty or broken file must not loop for ever.
                    break;
                }
                else
                {
                    rewound = true;
                }
            }

            return written;
        }

        public void Dispose() => _reader.Dispose();

        private bool TryRewind()
        {
            try
            {
                _reader.SeekTo(0);
                return true;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
            {
                // NVorbis throws, for one, on a file that has headers and no audio.
                return false;
            }
        }
    }
}
