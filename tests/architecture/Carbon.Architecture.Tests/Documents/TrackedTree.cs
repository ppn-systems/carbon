// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>The files of the repository, their folders and their text, each read once.</summary>
internal sealed class TrackedTree
{
    private readonly Func<string, string> _read;
    private readonly ConcurrentDictionary<string, string> _texts = new(StringComparer.Ordinal);
    private readonly HashSet<string> _files;
    private readonly HashSet<string> _folders = new(StringComparer.Ordinal);

    public TrackedTree(IEnumerable<string> files, Func<string, string> read)
    {
        _read = read;
        _files = new HashSet<string>(files, StringComparer.Ordinal);
        foreach (string file in _files)
        {
            for (int slash = file.LastIndexOf('/'); slash > 0; slash = file.LastIndexOf('/', slash - 1))
            {
                _folders.Add(file[..slash]);
            }
        }

        this.Files = [.. _files.Order(StringComparer.Ordinal)];
        this.FileNames = new HashSet<string>(_files.Select(Path.GetFileName)!, StringComparer.Ordinal);
    }

    /// <summary>The tree of this repository.</summary>
    public static TrackedTree OfRepository() => new(
        RepositoryLayout.TrackedFiles(".").Where(static f => File.Exists(Path.Combine(RepositoryLayout.Root, f))),
        static f => File.ReadAllText(Path.Combine(RepositoryLayout.Root, f)));

    /// <summary>A tree of texts held in memory.</summary>
    public static TrackedTree Of(params (string Path, string Text)[] files)
    {
        Dictionary<string, string> texts = files.ToDictionary(f => f.Path, f => f.Text, StringComparer.Ordinal);
        return new TrackedTree(texts.Keys, f => texts[f]);
    }

    public IReadOnlyList<string> Files { get; }

    /// <summary>The name of every file, without its folder.</summary>
    public IReadOnlySet<string> FileNames { get; }

    public bool HasFile(string path) => _files.Contains(path);

    public bool Exists(string path) => path.Length == 0 || _files.Contains(path) || _folders.Contains(path);

    public bool IsTopFolder(string name) => _folders.Contains(name);

    public string Text(string path) => _texts.GetOrAdd(path, _read);

    /// <summary>Joins a relative target to a folder; <see langword="null"/> when it leaves the repository.</summary>
    public static string? Resolve(string folder, string target)
    {
        List<string> parts = target.StartsWith('/') || folder.Length == 0 ? [] : [.. folder.Split('/')];
        foreach (string part in target.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "..")
            {
                if (parts.Count == 0)
                {
                    return null;
                }

                parts.RemoveAt(parts.Count - 1);
            }
            else if (part != ".")
            {
                parts.Add(part);
            }
        }

        return string.Join('/', parts);
    }
}
