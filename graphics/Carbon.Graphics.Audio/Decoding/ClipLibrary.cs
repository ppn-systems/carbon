// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Mixing;

namespace Carbon.Graphics.Audio.Decoding;

/// <summary>
/// The decoded clips of the catalog: decodes their files on worker threads in a planned order, hands them to the backend
/// a few per frame (and all of them again to a new backend), and answers which clips of a cue can play. The workers never
/// touch the backend.
/// </summary>
internal sealed class ClipLibrary : IDisposable
{
    /// <summary>Most decoded clips one <see cref="Upload"/> hands to the backend while loading.</summary>
    public const int UploadsPerUpdate = 8;

    private const int MaxDecodeWorkers = 4;

    // Stands in for a file that could not be decoded, so the upload cursor moves past it.
    private static readonly PcmClip s_failed = new([], 1, 1);

    private readonly AudioCatalog _catalog;
    private readonly IAudioAssetSource _assets;
    private readonly int[][] _playable;
    private readonly int[][] _planned;
    private readonly CancellationTokenSource _decodeCancel = new();
    private readonly List<int> _pendingCues = [];
    private IAudioBackend _backend;
    private PcmClip?[] _decoded = [];
    private string[] _files = [];
    private int[] _backendClip = [];
    private Task? _decoding;
    private int _nextDecode;
    private int _uploaded;
    private bool _disposed;

    public ClipLibrary(AudioCatalog catalog, IAudioAssetSource assets, IAudioBackend backend)
    {
        _catalog = catalog;
        _assets = assets;
        _backend = backend;
        _playable = new int[catalog.Count][];
        _planned = new int[catalog.Count][];
    }

    /// <summary>Gets a value indicating whether clips are still being decoded or waiting for upload.</summary>
    public bool IsLoading => _decoding is not null && (_uploaded < _decoded.Length || _pendingCues.Count > 0);

    /// <summary>Gets the number of clips decoded and handed to the backend so far.</summary>
    public int LoadedCount { get; private set; }

    /// <summary>
    /// Starts decoding every non-streamed cue file on worker threads, UI cues first, and returns at once. Calls after the
    /// first do nothing.
    /// </summary>
    public void BeginLoad()
    {
        if (_decoding is not null)
        {
            return;
        }

        Dictionary<string, int> clipByFile = new(StringComparer.Ordinal);
        List<string> files = [];
        this.Plan(ui: true, clipByFile, files);
        this.Plan(ui: false, clipByFile, files);
        _files = [.. files];
        _decoded = new PcmClip?[_files.Length];
        _backendClip = new int[_files.Length];
        Array.Fill(_backendClip, -1);

        Task[] workers = new Task[Math.Clamp(Environment.ProcessorCount - 1, 1, MaxDecodeWorkers)];
        CancellationToken cancel = _decodeCancel.Token;
        for (int i = 0; i < workers.Length; i++)
        {
            workers[i] = Task.Run(() => this.Decode(cancel), CancellationToken.None);
        }

        _decoding = Task.WhenAll(workers);
    }

    /// <summary>Decodes every non-streamed cue file and hands it to the backend before returning.</summary>
    public void LoadAll()
    {
        this.BeginLoad();
        _decoding!.GetAwaiter().GetResult();
        this.UploadDecoded(int.MaxValue);
    }

    /// <summary>Hands the backend at most <see cref="UploadsPerUpdate"/> clips that are decoded by now.</summary>
    public void Upload()
    {
        if (this.IsLoading)
        {
            this.UploadDecoded(UploadsPerUpdate);
        }
    }

    /// <summary>Gets how many clips of a cue can play: none until all of its files are in.</summary>
    public int VariantCount(int cueIndex) => _playable[cueIndex]?.Length ?? 0;

    /// <summary>Gets the backend's id of one of the clips that <see cref="VariantCount"/> counts.</summary>
    public int BackendClip(int cueIndex, int variant) => _backendClip[_playable[cueIndex][variant]];

    /// <summary>Moves to a new backend, which holds nothing: hands it every clip uploaded so far.</summary>
    public void Rebind(IAudioBackend backend)
    {
        _backend = backend;
        for (int i = 0; i < _uploaded; i++)
        {
            if (!ReferenceEquals(_decoded[i], s_failed))
            {
                this.UploadClip(i, _decoded[i]!);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Workers only read files and fill managed arrays: tell them to stop, do not wait for them.
        _decodeCancel.Cancel();
        _decodeCancel.Dispose();
    }

    // Cues on (or off) the UI bus, in catalog order: their files are decoded and uploaded in the order planned here.
    private void Plan(bool ui, Dictionary<string, int> clipByFile, List<string> files)
    {
        foreach (AudioCue cue in _catalog.Cues)
        {
            if (cue.Bus == AudioBus.Ui != ui || cue.Stream)
            {
                continue;
            }

            int[] clips = new int[cue.Files.Count];
            for (int i = 0; i < clips.Length; i++)
            {
                string file = cue.Files[i];
                if (!clipByFile.TryGetValue(file, out clips[i]))
                {
                    clips[i] = files.Count;
                    clipByFile[file] = files.Count;
                    files.Add(file);
                }
            }

            _planned[cue.Index] = clips;
            _pendingCues.Add(cue.Index);
        }
    }

    // Worker thread: files are claimed one at a time, so each is decoded once.
    private void Decode(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            int clip = Interlocked.Increment(ref _nextDecode) - 1;
            if (clip >= _files.Length)
            {
                return;
            }

            PcmClip result = s_failed;
            try
            {
                if (_assets.TryLoadClip(_files[clip], out PcmClip pcm))
                {
                    result = pcm;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A damaged file can throw anything from the decoder; its cue stays without this variation.
            }

            Volatile.Write(ref _decoded[clip], result);
        }
    }

    // Main thread: uploads in planned order, then opens every cue whose files are all in.
    private void UploadDecoded(int budget)
    {
        while (budget > 0 && _uploaded < _decoded.Length && Volatile.Read(ref _decoded[_uploaded]) is { } clip)
        {
            if (!ReferenceEquals(clip, s_failed))
            {
                this.UploadClip(_uploaded, clip);
                this.LoadedCount++;
                budget--;
            }

            _uploaded++;
        }

        for (int i = _pendingCues.Count - 1; i >= 0; i--)
        {
            int cue = _pendingCues[i];
            if (Array.TrueForAll(_planned[cue], clip => clip < _uploaded))
            {
                _playable[cue] = Array.FindAll(_planned[cue], clip => !ReferenceEquals(_decoded[clip], s_failed));
                _pendingCues.RemoveAt(i);
            }
        }
    }

    private void UploadClip(int index, PcmClip clip) =>
        _backendClip[index] = _backend.LoadClip(clip.Samples, clip.Channels, clip.SampleRate);
}
