// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.Permissions;
using Carbon.Hosting.Identity;
using Carbon.Hosting.Security;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A listed owner has an account before anybody can register the name (ADR-137).</summary>
public sealed class OwnerAccountProvisionerTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-owner-").FullName;
    private readonly CarbonDatabase _database = CarbonDatabase.CreateInMemory();
    private readonly AccountStore _accounts;
    private readonly Pbkdf2PasswordHasher _hasher = new();
    private readonly LineLogger _log = new();

    public OwnerAccountProvisionerTests() => _accounts = _database.Accounts;

    public void Dispose()
    {
        _database.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    private Task ProvisionAsync(string csv) =>
        new OwnerAccountProvisioner(_accounts, _hasher, new OwnerPasswordFile(_directory), new ManualClock(), _log)
            .ProvisionAsync(OwnerAccountList.Parse(csv));

    [Fact]
    public async Task MissingOwner_GetsAnAccountWhosePasswordOnlyTheFileHolds()
    {
        await this.ProvisionAsync("Boss; boss ,Second").ConfigureAwait(true);

        foreach (string name in new[] { "Boss", "Second" })
        {
            string path = Path.Combine(_directory, $"owner-{name}.txt");
            string password = (await File.ReadAllTextAsync(path).ConfigureAwait(true)).Trim();
            password.Length.Should().BeGreaterThanOrEqualTo(24);
            AccountRecord account = (await _database.Accounts.FindByUsernameAsync(name.ToUpperInvariant()).ConfigureAwait(true))!;
            account.Username.Should().Be(name);
            _hasher.Verify(password, account.PasswordVerifier).Should().Be(PasswordCheck.Right);
            _log.Lines.Should().NotContain(line => line.Contains(password, StringComparison.Ordinal));
            _log.Lines.Should().Contain(line => line.Contains(path, StringComparison.Ordinal));
            if (!OperatingSystem.IsWindows())
            {
                File.GetUnixFileMode(path).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        Directory.GetFiles(_directory).Should().HaveCount(2, "a name listed twice is one account");
        _log.Lines.Should().Contain("Owner accounts: Boss, Second.");
    }

    [Fact]
    public async Task OwnerWithAnAccount_StaysAsItIsAndIsStillListed()
    {
        AccountRecord existing = new(Guid.NewGuid(), "Boss", "BOSS", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false);
        _ = await _accounts.TryCreateAsync(existing).ConfigureAwait(true);

        // The file of the first start: the next start must not take it away.
        string path = Path.Combine(_directory, "owner-boss.txt");
        await File.WriteAllTextAsync(path, "the first password").ConfigureAwait(true);

        await this.ProvisionAsync("boss").ConfigureAwait(true);

        (await _accounts.FindByUsernameAsync("BOSS").ConfigureAwait(true)).Should().Be(existing);
        (await File.ReadAllTextAsync(path).ConfigureAwait(true)).Should().Be("the first password");
        Directory.GetFiles(_directory).Should().ContainSingle();
        _log.Lines.Should().Contain("Owner accounts: boss.");
    }

    [Fact]
    public async Task NameNobodyCouldRegister_IsSkippedAndWritesNoFile()
    {
        await this.ProvisionAsync("../boss").ConfigureAwait(true);

        Directory.GetFiles(_directory).Should().BeEmpty();
        (await _accounts.FindByUsernameAsync("../BOSS").ConfigureAwait(true)).Should().BeNull();
    }

    [Theory]
    [InlineData("Boss", false)]
    [InlineData("abcdefghij0123456789", false)]
    [InlineData("abcdefghij0123456789x", true)]
    [InlineData("the_boss", true)]
    public async Task NameTheDesktopClientCannotHold_GetsItsAccountAndAWarning(string name, bool warned)
    {
        ArgumentNullException.ThrowIfNull(name);
        await this.ProvisionAsync(name).ConfigureAwait(true);

        (await _accounts.FindByUsernameAsync(name.ToUpperInvariant()).ConfigureAwait(true)).Should().NotBeNull();
        _log.Lines.Any(line => line.Contains("the desktop client cannot sign in", StringComparison.Ordinal)).Should().Be(warned);
    }

    private sealed class LineLogger : ILogger
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            this.Lines.Add(formatter(state, exception));
    }
}
