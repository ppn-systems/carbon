// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items.Mail;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Every request of the mail with each of its answers, and the letters, wallets and bags after it, written down and
/// compared with <c>Recordings/mail.txt</c>. How the mail is built may change; this text stays.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class MailRecordedRunTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cat = 3UL;

    [Fact]
    public async Task EveryRequestOfTheMail_StaysAsItWasRecorded()
    {
        string now = await RecordAsync().ConfigureAwait(true);

        string path = Path.Combine(AppContext.BaseDirectory, "Recordings", "mail.txt");
        string expected = File.Exists(path) ? (await File.ReadAllTextAsync(path).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (now != expected)
        {
            string written = Path.Combine(Path.GetTempPath(), "carbon-recording-mail.txt");
            await File.WriteAllTextAsync(written, now).ConfigureAwait(true);
            Assert.Fail($"the behaviour recorded in Recordings/mail.txt stays; what happens now is in {written}");
        }
    }

    private static async Task<string> RecordAsync()
    {
        Script s = await Script.StartAsync().ConfigureAwait(true);
        using MailFixture f = s.Fixture;
        await RefusalsAsync(s).ConfigureAwait(true);
        await LettersAsync(s).ConfigureAwait(true);
        await ClaimsAsync(s).ConfigureAwait(true);
        await FailuresAsync(s).ConfigureAwait(true);
        await LimitsAsync(s).ConfigureAwait(true);
        await TimeAsync(s).ConfigureAwait(true);
        return s.Text;
    }

    private static async Task RefusalsAsync(Script s)
    {
        MailFixture f = s.Fixture;
        s.Scene("refusals");
        await s.QueryAsync(Ann, open: false).ConfigureAwait(true);
        await s.QueryAsync(Ann, open: true).ConfigureAwait(true);
        await s.QueryAsync(Ann, open: true, page: -1).ConfigureAwait(true);
        await s.SendAsync(Ann, "", 1L).ConfigureAwait(true);
        await s.SendAsync(Ann, new string('x', 99), 1L).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", -1L).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", f.Economy.Config.Mail.MaxGold + 1L).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 1L, new string('y', 2000)).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 1L, string.Empty, 0, 1, 2, 3, 4, 5, 6, 7, 8).ConfigureAwait(true);
        await s.SendLinesAsync(Ann, "Bob", new MailLine(99, (ushort)f.Wood, 1)).ConfigureAwait(true);
        await s.SendLinesAsync(Ann, "Bob", new MailLine(1, (ushort)f.Wood, 5), new MailLine(1, (ushort)f.Wood, 5)).ConfigureAwait(true);
        await s.SendLinesAsync(Ann, "Bob", new MailLine(1, (ushort)f.Wood, 7)).ConfigureAwait(true);
        await s.SendLinesAsync(Ann, "Bob", new MailLine(3, (ushort)f.Economy.Items.ResolveId("raw_meat"), 2)).ConfigureAwait(true);
        await s.SendAsync(Ann, "Nobody", 1L).ConfigureAwait(true);
        await s.SendAsync(Ann, "ann", 1L).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 1_000_000L).ConfigureAwait(true);
        await s.ModerateAsync("Ann", muted: true).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 1L, "hello").ConfigureAwait(true);
        await s.ModerateAsync("Ann", muted: false).ConfigureAwait(true);
        await s.ModerateAsync("Bob", muted: false, "ann").ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 1L).ConfigureAwait(true);
        await s.ModerateAsync("Bob", muted: false).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Send, 0L).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Read, 5L).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Delete, 5L).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Claim, 5L).ConfigureAwait(true);
        await s.QueryAsync(Cat, open: true).ConfigureAwait(true);
        await s.SendAsync(Cat, "Bob", 1L).ConfigureAwait(true);
        await s.QueryAsync(Cat, open: false).ConfigureAwait(true);
        await s.CommandAsync(Cat, MailRequestKind.Read, 5L).ConfigureAwait(true);
        await s.CommandAsync(Cat, MailRequestKind.Delete, 5L).ConfigureAwait(true);
        await s.QueryAsync(99UL, open: false).ConfigureAwait(true);
    }

    private static async Task LettersAsync(Script s)
    {
        s.Scene("letters");
        await s.SendAsync(Ann, "bob", 100L, "  keep these, darn it  ", 0, 1).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 0L, "only words").ConfigureAwait(true);
        await s.QueryAsync(Bob, open: false).ConfigureAwait(true);
        await s.QueryAsync(Bob, open: true).ConfigureAwait(true);
        await s.QueryAsync(Bob, open: true, page: 1).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Read, s.Letter(2)).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Claim, s.Letter(2)).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Delete, s.Letter(1)).ConfigureAwait(true);
        await s.CommandAsync(Ann, MailRequestKind.Claim, s.Letter(1)).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Delete, s.Letter(2)).ConfigureAwait(true);
        await s.QueryAsync(Bob, open: true).ConfigureAwait(true);
    }

    private static async Task ClaimsAsync(Script s)
    {
        MailFixture f = s.Fixture;
        s.Scene("claims");
        await f.DeliverAsync(s.Id("Cat"), "Cat", new ItemSlot(f.Sword, 1)).ConfigureAwait(true);
        s.State("a letter of the game to Cat, away from a mailbox");
        await s.CommandAsync(Cat, MailRequestKind.Claim, s.Letter(3)).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Claim, s.Letter(1)).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Claim, s.Letter(1)).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Delete, s.Letter(1)).ConfigureAwait(true);
    }

    private static async Task FailuresAsync(Script s)
    {
        MailFixture f = s.Fixture;
        s.Scene("a database that fails, and an answer that is lost");
        await f.BreakAsync("mails", "INSERT").ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 10L).ConfigureAwait(true);
        await f.RepairAsync("mails").ConfigureAwait(true);
        f.Store.LoseTheAnswer = true;
        await s.SendAsync(Ann, "Bob", 10L).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Claim, s.Letter(4)).ConfigureAwait(true);
        f.Store.LoseTheAnswer = false;
        await f.SqlAsync("ALTER TABLE mails RENAME TO mails_away").ConfigureAwait(true);
        await s.QueryAsync(Bob, open: true).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Read, s.Letter(4)).ConfigureAwait(true);
        await s.CommandAsync(Bob, MailRequestKind.Delete, s.Letter(4)).ConfigureAwait(true);
        await s.SendAsync(Ann, "Bob", 1L).ConfigureAwait(true);
        await f.SqlAsync("ALTER TABLE mails_away RENAME TO mails").ConfigureAwait(true);
    }

    private static async Task LimitsAsync(Script s)
    {
        MailFixture f = s.Fixture;
        s.Scene("the sends of a day, a full bag and a full wallet");
        for (int i = 0; i < f.Economy.Config.Mail.SendsPerDay; i++)
        {
            await s.SendAsync(Ann, "Cat", 1L).ConfigureAwait(true);
        }

        await s.SendAsync(Bob, "Full", 1L, string.Empty, 0).ConfigureAwait(true);
        await s.CommandAsync(4UL, MailRequestKind.Claim, s.Last).ConfigureAwait(true);
        await s.QueryAsync(4UL, open: true).ConfigureAwait(true);
        await s.SendAsync(Bob, "Rich", 1L).ConfigureAwait(true);
        await s.CommandAsync(5UL, MailRequestKind.Claim, s.Last).ConfigureAwait(true);
    }

    private static async Task TimeAsync(Script s)
    {
        MailFixture f = s.Fixture;
        s.Scene("a month later, and the month after");
        f.Time.Advance(TimeSpan.FromDays(f.Economy.Config.Mail.KeepDays + 1));
        await s.QueryAsync(Ann, open: true).ConfigureAwait(true);
        await s.SendAsync(Ann, "Cat", 1L).ConfigureAwait(true);
        await s.QueryAsync(Bob, open: true).ConfigureAwait(true);
        f.Time.Advance(TimeSpan.FromDays(f.Economy.Config.Mail.KeepDays + 1));
        await s.QueryAsync(Ann, open: true).ConfigureAwait(true);
    }

    // The players, and the text of what happens to them; a letter is named by the order it was first seen in.
    private sealed class Script : MailFixture.ISent
    {
        private readonly StringBuilder _text = new();
        private readonly List<long> _letters = [];
        private readonly Dictionary<ulong, string> _names = new();
        private readonly Dictionary<string, Guid> _ids = new(StringComparer.Ordinal);

        public MailFixture Fixture { get; private set; } = null!;

        public string Text => _text.ToString();

        public long Last => _letters[^1];

        public long Letter(int number) => _letters[number - 1];

        public Guid Id(string name) => _ids[name];

        public static async Task<Script> StartAsync()
        {
            Script s = new() { Fixture = await MailFixture.CreateAsync().ConfigureAwait(true) };
            MailFixture f = s.Fixture;
            f.Sink.Hears = s;
            ItemSlot fancy = new(f.Sword, 1, 4242UL, 7.5f, 3, 0f, new ItemEnchantments(0x0102030405UL, 2), new ItemSockets(0x0401));
            await s.JoinAsync(Ann, "Ann", 5_000L, (0, fancy), (1, new ItemSlot(f.Wood, 5)), (3, new ItemSlot(f.Economy.Items.ResolveId("raw_meat"), 2))).ConfigureAwait(true);
            await s.JoinAsync(Bob, "Bob", 100L).ConfigureAwait(true);
            CharacterRecord cat = await f.CreateCharacterAsync("Cat", 100L, tilesAway: 30).ConfigureAwait(true);
            f.Enter(Cat, cat);
            s._names[Cat] = "Cat";
            s._ids["Cat"] = cat.Id;
            (int, ItemSlot)[] full = [.. Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Select(i => (i, new ItemSlot(f.Sword, 1)))];
            await s.JoinAsync(4UL, "Full", 0L, full).ConfigureAwait(true);
            await s.JoinAsync(5UL, "Rich", f.Economy.Config.Currencies.GoldCap).ConfigureAwait(true);
            return s;
        }

        public void Scene(string name) => _ = _text.Append("== ").Append(name).Append('\n');

        public async Task ModerateAsync(string name, bool muted, params string[] blocked)
        {
            MailFixture f = this.Fixture;
            await f.Stores.ChatModeration.SaveAsync(
                new ChatModerationRecord(this.Id(name), blocked, muted ? f.Time.Now.AddHours(1) : default, muted ? (byte)1 : (byte)0)).ConfigureAwait(true);
            _ = _text.Append("-- ").Append(name).Append(muted ? " is muted" : " is not muted").Append(", blocks ").Append(string.Join(',', blocked)).Append('\n');
        }

        public async Task QueryAsync(ulong who, bool open, int page = 0)
        {
            this.Step($"query {(open ? "open" : "closed")} page {page}", who);
            await this.Fixture.PumpAsync(this.Fixture.Mail.QueryAsync(who, open, page).AsTask()).ConfigureAwait(true);
            this.State(null);
        }

        public async Task SendAsync(ulong who, string to, long gold, string text = "", params int[] slots)
        {
            MailLine[] lines = [];
            if (slots.Length > 0)
            {
                Dictionary<int, ItemSlot> bag = this.Fixture.Bag(who);
                lines = [.. slots.Select(i => bag.TryGetValue(i, out ItemSlot item) ? new MailLine(i, (ushort)item.ItemId, item.Quantity) : new MailLine(i, 1, 1))];
            }

            await this.SendCoreAsync(who, to, gold, text, lines).ConfigureAwait(true);
        }

        public Task SendLinesAsync(ulong who, string to, params MailLine[] lines) => this.SendCoreAsync(who, to, 1L, string.Empty, lines);

        public async Task CommandAsync(ulong who, MailRequestKind action, long mailId)
        {
            this.Step($"{action} {this.Name(mailId)}", who);
            await this.Fixture.PumpAsync(this.Fixture.Mail.CommandAsync(who, action, mailId).AsTask()).ConfigureAwait(true);
            this.State(null);
        }

        public void State(string? note)
        {
            if (note is not null)
            {
                _ = _text.Append("-- ").Append(note).Append('\n');
            }

            MailFixture f = this.Fixture;
            foreach ((ulong connection, string name) in _names.OrderBy(n => n.Key))
            {
                string bag = string.Join(' ', f.Bag(connection).OrderBy(s => s.Key).Take(8).Select(s => $"{s.Key}:{Item(s.Value)}"));
                _ = _text.Append("   ").Append(name).Append(' ').Append(f.Gold(connection)).Append("g [").Append(bag).Append("] ")
                    .Append(f.Bag(connection).Count).Append('\n');
            }
        }

        public void Page(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs)
        {
            _ = _text.Append(CultureInfo.InvariantCulture, $" > page {page} to {this.Who(connectionId)}: {inbox.Total} letters, {inbox.Unread} unread, ")
                .Append(CultureInfo.InvariantCulture, $"postage {terms.Postage}+{terms.PostagePerItem}, {terms.GoldPercent}% up to {terms.MaxGold}, now {nowUnixMs}\n");
            // Letters that came back in one sweep share their time and are ordered by their random ids: unnamed, by what they say.
            bool returnedTogether = inbox.Mails.Count > 1 && inbox.Mails.All(m => m.IsReturned);
            IEnumerable<string> rows = inbox.Mails.Select(m => Row(returnedTogether ? "a letter" : this.Name(m.MailId), m));
            foreach (string row in returnedTogether ? rows.Order(StringComparer.Ordinal) : rows)
            {
                _ = _text.Append(row).Append('\n');
            }
        }

        private static string Row(string name, MailRecord m) => string.Create(
            CultureInfo.InvariantCulture,
            $"   {name} from '{m.SenderName}' to '{m.RecipientName}' '{m.Text}' {m.Gold}g [{string.Join(' ', m.Items.Select(Item))}] until {m.ExpiresAtUnixMs}{(m.IsRead ? " read" : string.Empty)}{(m.IsReturned ? " returned" : string.Empty)}");

        public void Notice(ulong connectionId, MailRequestKind request, MailResultCode result, int unread)
        {
            // A notice carries no id, so a new letter is named from what the store wrote.
            foreach (long mailId in this.Fixture.Store.Written)
            {
                _ = this.Name(mailId);
            }

            _ = _text.Append(CultureInfo.InvariantCulture, $" > {this.Who(connectionId)}: {request} {result} unread {unread}\n");
        }

        private static string Item(ItemSlot s) =>
            FormattableString.Invariant($"{s.ItemId}x{s.Quantity}/{s.InstanceId}/{s.Durability}/{s.UpgradeLevel}");

        private string Who(ulong connection) => _names.TryGetValue(connection, out string? name) ? name : "#" + connection;

        private string Name(long mailId)
        {
            if (mailId is >= 0L and < 100L)
            {
                return mailId.ToString(CultureInfo.InvariantCulture);
            }

            if (!_letters.Contains(mailId))
            {
                _letters.Add(mailId);
            }

            return "L" + (_letters.IndexOf(mailId) + 1);
        }

        private void Step(string what, ulong who) => _ = _text.Append(what).Append(" by ").Append(this.Who(who)).Append('\n');

        private async Task SendCoreAsync(ulong who, string to, long gold, string text, MailLine[] lines)
        {
            this.Step($"send {gold}g, {lines.Length} stacks, {text.Length} letters of text to '{(to.Length > 20 ? to[..20] : to)}'", who);
            // A second apart, so the newest letter is known.
            this.Fixture.Time.Advance(TimeSpan.FromSeconds(1));
            await this.Fixture.PumpAsync(this.Fixture.Mail.SendAsync(who, to, text, gold, lines).AsTask()).ConfigureAwait(true);
            this.State(null);
        }

        private async Task JoinAsync(ulong connection, string name, long gold, params (int Slot, ItemSlot Item)[] bag)
        {
            CharacterRecord record = await this.Fixture.JoinAsync(connection, name, gold, bag).ConfigureAwait(true);
            _names[connection] = name;
            _ids[name] = record.Id;
        }
    }
}
