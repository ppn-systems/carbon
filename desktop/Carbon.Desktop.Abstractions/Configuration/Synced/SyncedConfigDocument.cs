// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Carbon.Configuration.Catalog;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>
/// Thread-safe holder parsing and caching one server-synced config catalog document with fallback to its embedded
/// baseline (ADR-014, ADR-069).
/// </summary>
internal sealed class SyncedConfigDocument<T>
    where T : class
{
    private readonly string _documentName;
    private readonly Func<string, T> _parse;
    private T _current;

    public SyncedConfigDocument(string documentName, T initial, Func<string, T> parse)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        _documentName = documentName;
        _current = initial ?? throw new ArgumentNullException(nameof(initial));
        _parse = parse ?? throw new ArgumentNullException(nameof(parse));
    }

    public T Current => Volatile.Read(ref _current);

    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet(_documentName, out ConfigCatalogEntry? entry))
        {
            return false;
        }

        try
        {
            Volatile.Write(ref _current, _parse(Encoding.UTF8.GetString(entry.Utf8.Span)));
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            return false;
        }
    }
}
