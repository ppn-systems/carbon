// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Primitives.Validation;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>Reads and checks <c>outposts.json</c> (ADR-205 D3).</summary>
public static class OutpostRules
{
    /// <summary>Config document name.</summary>
    public const string DocumentName = "outposts";

    private const string FileName = DocumentName + ".json";

    /// <summary>Parses and validates an <c>outposts.json</c> document.</summary>
    /// <exception cref="InvalidDataException">The document is malformed or out of range.</exception>
    public static OutpostDocument Load(string json)
    {
        OutpostDocument document = RuleDocumentReader.Read(json, OutpostJsonContext.Default.OutpostDocument, FileName);
        bool inRange =
            document.ViewTiles > 0 && document.RaiseTiles > document.ViewTiles && document.LeaveTiles > document.RaiseTiles &&
            document.LeashTiles > 0 && document.PatrolTiles >= 0 && document.RefillSeconds > 0 && document.NoticeTiles > 0 &&
            document.MinGuards > 0 && document.MaxGuards >= document.MinGuards && document.MaxGuards <= 16;
        if (!inRange)
        {
            throw new InvalidDataException($"{FileName} is out of range: view < raise < leave, and 1 <= minGuards <= maxGuards <= 16.");
        }

        foreach (OutpostKind kind in Enum.GetValues<OutpostKind>())
        {
            OutpostKindDocument holders = document.Of(kind);
            if (holders.Guards.Count == 0 || holders.Leader.Length == 0)
            {
                throw new InvalidDataException($"{FileName}: {kind} needs guards and a leader.");
            }
        }

        return document;
    }
}
