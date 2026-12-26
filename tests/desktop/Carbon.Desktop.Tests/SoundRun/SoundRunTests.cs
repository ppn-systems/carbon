// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Threading.Tasks;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.SoundRun;

/// <summary>
/// A scripted journey handed to director and engine frame by frame, held against a recording (prompt 314). Written down
/// are each cue with its volume and pan, each stop and each change of music and ambience: a change of the recording is a
/// change of what the player hears.
/// </summary>
public sealed class SoundRunTests
{
    [Fact]
    public async Task TheScriptedJourney_SoundsAsRecorded()
    {
        SoundRunStage stage = new();
        new SoundRunScript(stage).Play();

        string recording = Path.Combine(RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "SoundRun", "Recording.txt");
        string heard = stage.ToString();
        string recorded = File.Exists(recording) ? (await File.ReadAllTextAsync(recording).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (heard != recorded)
        {
            string actual = Path.Combine(Path.GetTempPath(), "carbon-sound-run.actual.txt");
            await File.WriteAllTextAsync(actual, heard).ConfigureAwait(true);
            string[] then = recorded.Split('\n');
            string[] now = heard.Split('\n');
            int line = 0;
            while (line < then.Length && line < now.Length && then[line] == now[line])
            {
                line++;
            }

            heard.Should().Be(recorded, $"line {line + 1} is the first that differs; what was heard is in {actual}");
        }
    }
}
