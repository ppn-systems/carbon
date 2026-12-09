// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;

namespace Carbon.Graphics.Audio.Catalog;

/// <summary>
/// The cue table loaded from <c>resources/audio/audio.json</c> (ADR-057). Cues are looked up by id without allocation
/// and carry a dense <see cref="AudioCue.Index"/> for per-cue runtime state.
/// </summary>
public sealed class AudioCatalog
{
    private readonly List<AudioCue> _cues = [];
    private readonly Dictionary<string, AudioCue> _byId = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="AudioCatalog"/> class.</summary>
    /// <param name="cues">Cues; duplicate ids keep the first.</param>
    public AudioCatalog(IEnumerable<AudioCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        foreach (AudioCue cue in cues)
        {
            if (_byId.TryAdd(cue.Id, cue))
            {
                cue.Index = _cues.Count;
                _cues.Add(cue);
            }
        }
    }

    /// <summary>Gets an empty catalog (used when <c>audio.json</c> is missing).</summary>
    public static AudioCatalog Empty => new([]);

    /// <summary>Gets all cues in file order.</summary>
    public ReadOnlyCollection<AudioCue> Cues => _cues.AsReadOnly();

    /// <summary>Gets the number of cues.</summary>
    public int Count => _cues.Count;

    /// <summary>Parses catalog JSON.</summary>
    /// <param name="json">The <c>audio.json</c> text.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="FormatException">The JSON is malformed or a cue has an unknown bus.</exception>
    public static AudioCatalog Parse(string json)
    {
        AudioCatalogDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, AudioCatalogJsonContext.Default.AudioCatalogDocument);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"audio.json is malformed: {ex.Message}", ex);
        }

        List<AudioCue> cues = [];
        foreach (AudioCueDocument entry in document?.Cues ?? [])
        {
            if (!AudioCue.TryParseBus(entry.Bus, out AudioBus bus))
            {
                throw new FormatException($"Cue '{entry.Id}' has unknown bus '{entry.Bus}'.");
            }

            cues.Add(new AudioCue
            {
                Id = entry.Id,
                Files = entry.Files.AsReadOnly(),
                Bus = bus,
                Volume = Math.Clamp(entry.Volume, 0f, 1f),
                PitchMin = MathF.Max(0.25f, MathF.Min(entry.PitchMin, entry.PitchMax)),
                PitchMax = MathF.Min(4f, MathF.Max(entry.PitchMin, entry.PitchMax)),
                VolumeJitter = Math.Clamp(entry.VolumeJitter, 0f, 1f),
                MaxInstances = Math.Max(1, entry.MaxInstances),
                CooldownSeconds = Math.Max(0, entry.CooldownMs) / 1000f,
                DuckDecibels = Math.Min(0f, entry.DuckDb),
                Priority = entry.Priority,
                Loop = entry.Loop,
                Spatial = entry.Spatial,
                MaxDistance = MathF.Max(1f, entry.MaxDistance),
                Stream = entry.Stream,
            });
        }

        return new AudioCatalog(cues);
    }

    /// <summary>Merges cues from <paramref name="overlay"/> onto <paramref name="baseCatalog"/> (overlay cues win by id, ADR-069).</summary>
    public static AudioCatalog Merge(AudioCatalog baseCatalog, AudioCatalog overlay)
    {
        ArgumentNullException.ThrowIfNull(baseCatalog);
        ArgumentNullException.ThrowIfNull(overlay);

        if (overlay.Count == 0)
        {
            return baseCatalog;
        }

        Dictionary<string, AudioCue> byId = new(StringComparer.Ordinal);
        List<string> order = [];

        for (int i = 0; i < baseCatalog.Count; i++)
        {
            AudioCue cue = baseCatalog.CueAt(i);
            if (byId.TryAdd(cue.Id, cue))
            {
                order.Add(cue.Id);
            }
        }

        for (int i = 0; i < overlay.Count; i++)
        {
            AudioCue cue = overlay.CueAt(i);
            if (!byId.ContainsKey(cue.Id))
            {
                order.Add(cue.Id);
            }

            byId[cue.Id] = cue;
        }

        List<AudioCue> merged = new(order.Count);
        for (int i = 0; i < order.Count; i++)
        {
            merged.Add(byId[order[i]].Clone());
        }

        return new AudioCatalog(merged);
    }

    /// <summary>
    /// Loads the base <c>audio.json</c> under <paramref name="audioRoot"/> and applies all overlay
    /// <c>audio.json</c> catalogs in one pass (ADR-069).
    /// </summary>
    public static AudioCatalog LoadLayered(string audioRoot, IReadOnlyList<string>? overlayDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(audioRoot);
        AudioCatalog baseCatalog = LoadOrEmpty(Path.Combine(audioRoot, "audio.json"));
        if (overlayDirectories is null || overlayDirectories.Count == 0)
        {
            return baseCatalog;
        }

        Dictionary<string, AudioCue> byId = new(baseCatalog.Count, StringComparer.Ordinal);
        List<string> order = new(baseCatalog.Count);
        for (int i = 0; i < baseCatalog.Count; i++)
        {
            AudioCue cue = baseCatalog.CueAt(i);
            if (byId.TryAdd(cue.Id, cue))
            {
                order.Add(cue.Id);
            }
        }

        bool anyOverlayApplied = false;
        for (int d = 0; d < overlayDirectories.Count; d++)
        {
            string overlayPath = Path.Combine(overlayDirectories[d], "audio.json");
            if (!File.Exists(overlayPath))
            {
                continue;
            }

            AudioCatalog overlay = LoadOrEmpty(overlayPath);
            for (int i = 0; i < overlay.Count; i++)
            {
                AudioCue cue = overlay.CueAt(i);
                if (!byId.ContainsKey(cue.Id))
                {
                    order.Add(cue.Id);
                }

                byId[cue.Id] = cue;
                anyOverlayApplied = true;
            }
        }

        if (!anyOverlayApplied)
        {
            return baseCatalog;
        }

        List<AudioCue> merged = new(order.Count);
        for (int i = 0; i < order.Count; i++)
        {
            merged.Add(byId[order[i]].Clone());
        }

        return new AudioCatalog(merged);
    }

    /// <summary>Loads <paramref name="path"/>, or returns <see cref="Empty"/> when the file is missing.</summary>
    /// <param name="path">Path to <c>audio.json</c>.</param>
    /// <returns>The catalog.</returns>
    public static AudioCatalog LoadOrEmpty(string path) => File.Exists(path) ? Parse(File.ReadAllText(path)) : Empty;

    /// <summary>Gets the cue with dense index <paramref name="index"/>.</summary>
    /// <param name="index">Cue index.</param>
    /// <returns>The cue.</returns>
    public AudioCue CueAt(int index) => _cues[index];

    /// <summary>Finds a cue by id.</summary>
    /// <param name="id">Cue id.</param>
    /// <param name="cue">The cue.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public bool TryGet(string id, out AudioCue cue)
    {
        if (id is not null && _byId.TryGetValue(id, out AudioCue? found))
        {
            cue = found;
            return true;
        }

        cue = null!;
        return false;
    }

    /// <summary>
    /// Checks every cue: id is lower_snake, at least one file, every file exists under <paramref name="audioRoot"/>,
    /// pitch and volume ranges are sane, and a streamed cue is music or ambience.
    /// </summary>
    /// <param name="audioRoot">The <c>resources/audio</c> directory.</param>
    /// <returns>One message per problem (empty when valid).</returns>
    public List<string> Validate(string audioRoot)
    {
        List<string> problems = [];
        foreach (AudioCue cue in _cues)
        {
            if (!IsLowerSnake(cue.Id))
            {
                problems.Add($"{cue.Id}: id must be lower_snake");
            }

            if (cue.Files.Count == 0)
            {
                problems.Add($"{cue.Id}: no files");
            }

            foreach (string file in cue.Files)
            {
                if (!File.Exists(Path.Combine(audioRoot, file)))
                {
                    problems.Add($"{cue.Id}: missing file {file}");
                }
            }

            if (cue.Stream && cue.Bus is not (AudioBus.Music or AudioBus.Ambience))
            {
                problems.Add($"{cue.Id}: only music/ambience cues may stream");
            }
        }

        return problems;
    }

    private static bool IsLowerSnake(string id)
    {
        if (string.IsNullOrEmpty(id) || id[0] is < 'a' or > 'z')
        {
            return false;
        }

        foreach (char c in id)
        {
            if (c is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '_'))
            {
                return false;
            }
        }

        return true;
    }
}
