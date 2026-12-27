# Mail

How players send each other letters, items and gold without being online at the same time
([ADR-110](../adr/ADR-110-mail.md)). For face-to-face trading see [trade.md](trade.md).

## Where

A mailbox (`StructureKind.Mailbox`) stands in Skyhaven; players cannot build one. Press `GameAction.Interact` next to it. Reading,
sending, claiming and deleting need the character to stand within the mailbox's reach (`InteractionReach.Of`); walking
away closes the window. The envelope beside the clock shows unread letters anywhere. The client asks for the count from
time to time (`MailWindow.PollSeconds`), and a new letter is pushed to a recipient who is online.

## Rules

- **A letter** carries a recipient's character name, text (at most `MailLimits.MaxTextLength` characters), bag stacks (at
  most `MailLimits.MaxItems`) and gold (at most `economy.json:mail.maxGold`). It arrives at once. Text goes through the
  chat filter.
- **Postage** is a base price, plus a price for each attached stack, plus a share of the attached gold
  (`economy.json:mail.postage`, `postagePerItem`, `goldPercent`). It is destroyed and never refunded.
- **Limits.** A character can send only so many letters per UTC day (`economy.json:mail.sendsPerDay`), and the
  recipient's mailbox holds only so many (`economy.json:mail.inboxSize`).
- **Refused:** your own name, an unknown name, and a muted sender's letter *with text* (a mute stops words, not parcels).
  A recipient who blocked you answers exactly as one whose mailbox is full, so a block is never revealed; `Blocked` is
  never sent. Food that can spoil cannot be mailed, as at the auction house. Equipped items
  cannot be sent.
- **Gold room.** While a send or claim waits for its commit, the wallet keeps room for the gold it may give back or
  bring in; other income that would fill that room is refused as at the cap.
- **Claim.** All attachments or none: a full bag or wallet leaves the letter as it was. Items keep their forge level,
  durability, enchantments and gems.
- **Expiry.** A letter with attachments that is not claimed in time (`economy.json:mail.keepDays`) goes back to the
  sender, who has the same time again; after that it is lost. A returned letter ignores the mailbox limit. A letter
  without attachments is deleted after that time.
- **Delete** only after everything has been claimed.
- Letters are addressed by character id, so a rename or an offline recipient loses nothing.

## Letters from the game

A rift reward that could not go into the bag ([ADR-120](../adr/ADR-120-lasting-rift-rewards.md)) arrives as a letter from the **Rift Keeper**. It costs no postage, and neither the daily send limit nor the mailbox size refuses it. Unclaimed, it "returns" to its owner once, like any letter with attachments, and is lost after that.

## Window

- **Inbox:** pages of `MailLimits.PageSize` letters, newest first, each an envelope (sealed or open, with a parcel when something is attached),
  sender and time left. Opening the window chooses none. Choosing a letter marks it read; **Claim** takes everything,
  then **Delete** removes it. **Reply** starts a letter to its sender, and a letter from the game has none. The pager
  shows when there is more than one page.
- **Write:** recipient, message as it will read, gold, and a click on bag items to attach them. The window shows the
  postage and the total before the second click sends; a double click only asks. **Send** is off, with the reason, until
  there is a recipient. An unsent letter is kept until it is sent or the character changes. An attached place lets go
  when its bag slot no longer holds that item.

![Inbox](../screenshots/social/mail-inbox.png)
![Writing a letter](../screenshots/social/mail-write.png)
![After claiming](../screenshots/social/mail-claim.png)

## Server

Opcodes `0x5120`, `0x5122`, `0x5126`, `0x5128`, `0x512A` (client) and `0x5121`, `0x5920` (server). Send and claim hold the character, wait for older saves,
and commit the letter, bag and wallet in one database transaction on the same path as the guild
vault. A claim is one conditional update, so two claims cannot both succeed. When the answer to a commit is lost, the
operation id is looked up before anything is given back. Database work runs outside the world lock. Each completed send
or claim writes one log line with ids and amounts, never text or names. Expiry is settled from the stored time when mail
is next used, so a letter that runs out while the server is off returns all the same. The operation id of a send or claim
is deleted some time after it was made (`FinishedBusinessSweep.KeptFor`), by the sweep that also clears the auction
([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md) D6); a letter itself lives as described above.

Money is ledgered as `CurrencyReason.MailPostage` and `CurrencyReason.Mail`.

The store tests also run on PostgreSQL when `CARBON_TEST_POSTGRES` holds the connection string of a server whose user
may create databases.
