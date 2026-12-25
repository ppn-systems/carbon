// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// One of the player's own INI files (accounts, settings, servers). It reads what can be read and reports the rest by
/// file and line number, never by content. A file that holds such lines is copied to <c>.bak</c> before it is written
/// over, and a file that cannot be opened is not written over at all.
/// </summary>
public sealed class PlayerIniFile
{
    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _path;
    private readonly UnixFileMode? _mode;
    private readonly Action<string> _report;
    private readonly Func<IniDocument, IEnumerable<int>>? _unusableLines;

    /// <summary>Initializes a new instance of the <see cref="PlayerIniFile"/> class.</summary>
    /// <param name="path">The file.</param>
    /// <param name="report">Told about every skipped line; the error console when <see langword="null"/>.</param>
    /// <param name="mode">Permissions of the file and its copy on Linux and macOS; the default ones when <see langword="null"/>.</param>
    /// <param name="unusableLines">The lines of entries that were read but that the owner of the file cannot use.</param>
    public PlayerIniFile(
        string path,
        Action<string>? report = null,
        UnixFileMode? mode = null,
        Func<IniDocument, IEnumerable<int>>? unusableLines = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _report = report ?? (static message => Console.Error.WriteLine($"[Files] {message}"));
        _mode = mode;
        _unusableLines = unusableLines;
    }

    private string CopyPath => _path + ".bak";

    /// <summary>Reads the file; a file that does not exist reads as empty.</summary>
    /// <returns>The lines that could be read.</returns>
    /// <exception cref="IOException">The file is there and cannot be opened.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is there and may not be opened.</exception>
    public IniDocument Read() => this.Read(out _);

    /// <summary>Reads the file and says whether every line of it was used.</summary>
    /// <param name="complete">Whether no line was skipped.</param>
    /// <returns>The lines that could be read.</returns>
    public IniDocument Read(out bool complete)
    {
        List<int> skipped = [];
        IniDocument document = IniDocument.ParseReadable(this.ReadBytes() ?? [], skipped);
        complete = skipped.Count == 0;
        string name = Path.GetFileName(_path);
        foreach (int line in skipped)
        {
            _report($"{name}:{line}: line skipped");
        }

        foreach (int line in _unusableLines?.Invoke(document) ?? [])
        {
            complete = false;
            _report($"{name}:{line}: entry skipped");
        }

        return document;
    }

    /// <summary>Replaces the file, keeping a copy of what it held when that could not all be read.</summary>
    /// <param name="lines">The new content.</param>
    /// <param name="keepCopy">Keeps the copy anyway: the writer never saw what the file holds.</param>
    /// <exception cref="IOException">The file cannot be opened or written; nothing changed.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be opened or written; nothing changed.</exception>
    public void Write(IEnumerable<string> lines, bool keepCopy = false)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (this.ReadBytes() is { } old && (keepCopy || this.HoldsSkippedLines(old)))
        {
            this.Replace(this.CopyPath, old);
        }

        this.Replace(_path, Encode(lines));
    }

    /// <summary>Replaces the file and keeps nothing of what it held, for content that must be gone from the disk.</summary>
    /// <param name="lines">The new content.</param>
    public void Overwrite(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        this.DeleteCopy();
        this.Replace(_path, Encode(lines));
    }

    /// <summary>Deletes the file and everything written beside it.</summary>
    public void Delete()
    {
        Remove(_path);
        Remove(_path + ".tmp");
        this.DeleteCopy();
    }

    /// <summary>Deletes the copy of an earlier content.</summary>
    public void DeleteCopy()
    {
        Remove(this.CopyPath);
        Remove(this.CopyPath + ".tmp");
    }

    private static void Remove(string path)
    {
        // Deleting a file in a folder that was never made throws, and there is nothing to delete.
        if (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path))))
        {
            File.Delete(path);
        }
    }

    private static byte[] Encode(IEnumerable<string> lines)
    {
        StringBuilder builder = new();
        foreach (string line in lines)
        {
            _ = builder.AppendLine(line);
        }

        return s_utf8NoBom.GetBytes(builder.ToString());
    }

    private bool HoldsSkippedLines(byte[] content)
    {
        List<int> skipped = [];
        IniDocument document = IniDocument.ParseReadable(content, skipped);
        if (skipped.Count > 0)
        {
            return true;
        }

        using IEnumerator<int>? unusable = _unusableLines?.Invoke(document).GetEnumerator();
        return unusable?.MoveNext() == true;
    }

    private byte[]? ReadBytes()
    {
        try
        {
            return File.ReadAllBytes(_path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    // Written beside and moved into place, so a crash leaves the old file or the new one.
    private void Replace(string target, byte[] content)
    {
        string? directory = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(directory))
        {
            _ = Directory.CreateDirectory(directory);
        }

        string temp = target + ".tmp";
        FileStreamOptions create = new() { Mode = FileMode.Create, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows() && _mode is { } createMode)
        {
            create.UnixCreateMode = createMode;
        }

        bool moved = false;
        try
        {
            using (FileStream stream = new(temp, create))
            {
                stream.Write(content);
            }

            // A temporary file left by an earlier run keeps its old permissions.
            if (!OperatingSystem.IsWindows() && _mode is { } mode)
            {
                File.SetUnixFileMode(temp, mode);
            }

            File.Move(temp, target, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved && File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }
}
