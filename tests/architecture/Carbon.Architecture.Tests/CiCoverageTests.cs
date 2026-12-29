// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// A test that CI never runs cannot catch anything. These rules keep <c>.github/workflows/ci.yml</c> and the
/// solution files in step with the repository, so a new layer solution or test project is never silently skipped.
/// </summary>
public sealed partial class CiCoverageTests
{
    private static string WorkflowPath => Path.Combine(RepositoryLayout.Root, ".github", "workflows", "ci.yml");

    [Fact]
    public void CiWorkflow_BuildsEveryLayerSolution()
    {
        HashSet<string> built = CiSolutions("build");

        string[] layerSolutions = [.. RepositoryLayout.Layers
            .Select(layer => Path.Combine(RepositoryLayout.Root, layer))
            .Where(Directory.Exists)
            .SelectMany(dir => Directory.GetFiles(dir, "*.slnx", SearchOption.TopDirectoryOnly))
            .Select(Relative)];

        layerSolutions.Should().NotBeEmpty();
        layerSolutions.Should().OnlyContain(s => built.Contains(s), "every layer solution must be built by ci.yml (dotnet build <slnx>)");
    }

    [Fact]
    public void CiWorkflow_TestsEveryTestSolution()
    {
        HashSet<string> tested = CiSolutions("test");

        string[] testSolutions = [.. Directory.GetFiles(Path.Combine(RepositoryLayout.Root, "tests"), "*.slnx", SearchOption.TopDirectoryOnly).Select(Relative)];

        testSolutions.Should().NotBeEmpty();
        testSolutions.Should().OnlyContain(s => tested.Contains(s), "every tests/*.slnx must be run by ci.yml (dotnet test <slnx>)");
    }

    [Fact]
    public void TestSolutions_IncludeEveryTestProject()
    {
        string testsRoot = Path.Combine(RepositoryLayout.Root, "tests");
        HashSet<string> listed = new(StringComparer.Ordinal);
        foreach (string slnx in Directory.GetFiles(testsRoot, "*.slnx", SearchOption.TopDirectoryOnly))
        {
            string slnxDir = Path.GetDirectoryName(slnx)!;
            foreach (XAttribute path in XDocument.Load(slnx).Descendants("Project").Attributes("Path"))
            {
                listed.Add(Relative(Path.GetFullPath(Path.Combine(slnxDir, path.Value.Replace('\\', '/')))));
            }
        }

        string[] projects = [.. Directory.GetFiles(testsRoot, "*.csproj", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                        !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(Relative)];

        projects.Should().NotBeEmpty();
        projects.Should().OnlyContain(p => listed.Contains(p), "a test project outside every tests/*.slnx is never run by CI");
    }

    [Fact]
    public void VerifyScript_ReadsItsStepsFromTheCiWorkflow()
    {
        string script = File.ReadAllText(Path.Combine(RepositoryLayout.Root, "tools", "ci", "verify.sh"));

        script.Should().Contain(".github/workflows/ci.yml", "tools/ci/verify.sh must run exactly the CI steps, not a hand-kept copy");
        CiSolutions("build").Should().NotBeEmpty("verify.sh extracts 'run: dotnet ...' lines, so ci.yml must keep that shape");
    }

    [Fact]
    public void CiWorkflow_AnalyzesEveryProjectThatItBuildsWithoutAnalyzers()
    {
        Dictionary<string, string> jobs = CiJobs();
        string analyze = jobs["analyze"];

        analyze.Should().Contain("\n    needs: [changes]\n    if: needs.changes.outputs.dedup_hit != 'true' && needs.changes.outputs.any_code == 'true'\n",
            "it runs whenever a test job can run, and waits for none");
        analyze.Should().NotContain("RunAnalyzers").And.NotContain("continue-on-error").And.NotContain("TreatWarningsAsErrors");

        HashSet<string> analyzed = [.. DotnetBuild().Matches(analyze).SelectMany(match => Projects(match.Groups["slnx"].Value))];
        string[] unanalyzed = [.. jobs.Where(job => job.Value.Contains("RunAnalyzers", StringComparison.Ordinal))
            .SelectMany(job => DotnetBuild().Matches(job.Value))
            .SelectMany(match => Projects(match.Groups["slnx"].Value))
            .Distinct()
            .Where(project => !analyzed.Contains(project))];

        analyzed.Should().NotBeEmpty();
        unanalyzed.Should().BeEmpty("a project built without analyzers has no other check than the job that has them");
    }

    [Fact]
    public void CiOk_WaitsForEveryJobAndChecksItsResult()
    {
        Dictionary<string, string> jobs = CiJobs();
        string gate = jobs["ci-ok"];

        jobs.Keys.Where(job => job != "ci-ok").Should().OnlyContain(
            job => gate.Contains($"needs.{job}.result", StringComparison.Ordinal) && Regex.IsMatch(gate, $@"needs: \[[^\]]*(?<![\w-]){job}(?![\w-])"),
            "a job that ci-ok does not need and check cannot block a merge");
    }

    [Fact]
    public void CiWorkflow_PostgresServiceUsesTheDeployedImage()
    {
        string deployed = PostgresImage().Match(File.ReadAllText(Path.Combine(RepositoryLayout.Root, "deploy", "docker-compose.yml"))).Value;

        deployed.Should().NotBeEmpty();
        PostgresImage().Match(CiJobs()["test-postgres"]).Value.Should().Be(deployed, "the stores are tested on the server that is deployed");
    }

    [Fact]
    public void CiWorkflow_RunsTheSelfTestOfEveryCiScript()
    {
        string workflow = File.ReadAllText(WorkflowPath);

        string[] scripts = [.. Directory.GetFiles(Path.Combine(RepositoryLayout.Root, "tools", "ci"), "*.py").Select(Relative)];

        scripts.Should().NotBeEmpty();
        scripts.Should().OnlyContain(script => workflow.Contains($"python3 -I {script} self-test", StringComparison.Ordinal),
            "a CI script that decides what runs is only trusted when its self-test runs");
    }

    [Fact]
    public void CiWorkflow_PushesToMasterShareOneGroupAndCancelNoStartedRun()
    {
        string workflow = File.ReadAllText(WorkflowPath).ReplaceLineEndings("\n");

        workflow.Should().Contain("\n  group: ci-${{ github.ref }}-${{ github.event_name == 'push' && 'push' || ",
            "a group of its own for every push lets master fill the queue");
        workflow.Should().Contain("\n  cancel-in-progress: ${{ github.event_name == 'pull_request' }}\n",
            "a started run of master ends, or no commit is ever proven while pushes keep coming");
    }

    [Fact]
    public void CiWorkflow_ComparesAPushWithWhatMasterProved()
    {
        string plan = CiJobs()["changes"];

        plan.Should().NotContain("github.event.before", "a waiting run is dropped, so its changes must stay in the next scope");
        plan.Should().Contain("actions/workflows/ci.yml/runs?branch=master&event=push&status=success");
        plan.Should().Contain("scope.py nothing-untested", "a verified tree must not skip what nothing has tested");
    }

    [Fact]
    public void PlannedSuites_StartEveryJobAndRunWhatTheyLeaveOut()
    {
        Dictionary<string, string> allJobs = CiJobs();
        KeyValuePair<string, string>[] planned = [.. allJobs.Where(job => job.Value.Contains("shards.py run ", StringComparison.Ordinal))];

        planned.Select(job => job.Key).Should().Contain(["test-engine-maps", "test-desktop", "test-host"]);
        foreach ((string id, string job) in planned)
        {
            Match shared = PlannedJob().Match(job);
            if (shared.Success)
            {
                int jobs = int.Parse(shared.Groups["jobs"].Value, CultureInfo.InvariantCulture);
                job.Should().Contain($"\n        job: [{string.Join(", ", Enumerable.Range(1, jobs))}]\n", "{0} must start every job of its plan", id);
            }

            PlannedJob().Replace(job, string.Empty).Should().NotContain("--job",
                "{0} must take its job from the matrix, or a part of the plan never runs", id);

            foreach (string prefix in Excluded().Matches(job).Select(match => match.Groups["prefix"].Value))
            {
                string filter = $"--filter \"FullyQualifiedName~{prefix}\"";
                string[] runners = [.. allJobs.Where(pair => pair.Value.Contains(filter, StringComparison.Ordinal)).Select(pair => pair.Key)];
                runners.Should().ContainSingle("exactly one CI job must run what {0} excluded ({1})", id, prefix);
                allJobs[runners[0]].Should().NotContain("matrix:", "what {0} excluded ({1}) must run once, not once per matrix shard", id, prefix);
            }
        }
    }

    [Fact]
    public void EngineSuites_CoverMapsAndCoreWithoutOverlap()
    {
        Dictionary<string, string> jobs = CiJobs();

        jobs["test-fast-suites"].Should().Contain(
            "run: dotnet test tests/Carbon.Engine.Tests.slnx -c Release --no-build --filter \"FullyQualifiedName!~Carbon.Maps.Tests.\"");
        jobs["test-engine-maps"].Should().Contain(
            "run: python3 -I tools/ci/shards.py run tests/engine/Carbon.Maps.Tests/Carbon.Maps.Tests.csproj --job ${{ matrix.job }}/2");
    }

    [Fact]
    public void SmokeJob_StaysWithinItsTimeAndStorageLimits()
    {
        string smoke = CiJobs()["smoke"];

        int.Parse(TimeoutMinutes().Match(smoke).Groups[1].Value, CultureInfo.InvariantCulture).Should().BeLessThanOrEqualTo(12);
        int[] kept = [.. RetentionDays().Matches(smoke).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))];
        kept.Should().NotBeEmpty().And.OnlyContain(days => days <= 7, "a week is enough to read why a scene failed");

        Match sharded = SmokeShard().Match(smoke);
        if (sharded.Success)
        {
            int shards = int.Parse(sharded.Groups["shards"].Value, CultureInfo.InvariantCulture);
            smoke.Should().Contain($"\n        shard: [{string.Join(", ", Enumerable.Range(1, shards))}]\n", "smoke must run every shard");
        }
    }

    /// <summary>The text of each job of the workflow, by its id.</summary>
    private static Dictionary<string, string> CiJobs()
    {
        string workflow = File.ReadAllText(WorkflowPath).ReplaceLineEndings("\n");
        string[] parts = JobHeader().Split(workflow[workflow.IndexOf("\njobs:\n", StringComparison.Ordinal)..]);
        Dictionary<string, string> jobs = new(StringComparer.Ordinal);
        for (int i = 1; i + 1 < parts.Length; i += 2)
        {
            jobs.Add(parts[i], parts[i + 1]);
        }

        return jobs;
    }

    [GeneratedRegex(@"--job \$\{\{ matrix\.job \}\}/(?<jobs>\d+)(?=\s)")]
    private static partial Regex PlannedJob();

    [GeneratedRegex(@"--exclude (?<prefix>\S+)")]
    private static partial Regex Excluded();

    [GeneratedRegex(@"--shard ""\$\{\{ matrix\.shard \}\}/(?<shards>\d+)""")]
    private static partial Regex SmokeShard();

    [GeneratedRegex(@"timeout-minutes: (\d+)")]
    private static partial Regex TimeoutMinutes();

    [GeneratedRegex(@"retention-days: (\d+)")]
    private static partial Regex RetentionDays();

    [GeneratedRegex(@"^  ([\w-]+):\n", RegexOptions.Multiline)]
    private static partial Regex JobHeader();

    [GeneratedRegex(@"postgres:[\w.-]+")]
    private static partial Regex PostgresImage();

    private static HashSet<string> CiSolutions(string verb)
    {
        HashSet<string> solutions = new(StringComparer.Ordinal);
        foreach (string line in File.ReadAllLines(WorkflowPath))
        {
            Match match = CiDotnetStep().Match(line);
            string found = match.Groups["verb"].Value is "run" ? "test" : match.Groups["verb"].Value;
            if (match.Success && string.Equals(found, verb, StringComparison.Ordinal))
            {
                solutions.Add(match.Groups["slnx"].Value);
            }
        }

        return solutions;
    }

    private static IEnumerable<string> Projects(string solution)
    {
        string path = Path.Combine(RepositoryLayout.Root, solution);
        string folder = Path.GetDirectoryName(path)!;
        return XDocument.Load(path).Descendants("Project").Attributes("Path")
            .Select(project => Relative(Path.GetFullPath(Path.Combine(folder, project.Value.Replace('\\', '/')))));
    }

    // A line that is not a comment.
    [GeneratedRegex(@"^(?!\s*#).*dotnet build (?<slnx>\S+\.slnx)\b", RegexOptions.Multiline)]
    private static partial Regex DotnetBuild();

    private static string Relative(string path) =>
        Path.GetRelativePath(RepositoryLayout.Root, path).Replace('\\', '/');

    // The planner's "run" runs the tests of its solution.
    [GeneratedRegex(@"^\s*run:\s*(?:dotnet\s+(?<verb>build|test)|python3 -I tools/ci/shards\.py (?<verb>run))\s+(?<slnx>\S+\.slnx)\b")]
    private static partial Regex CiDotnetStep();
}
