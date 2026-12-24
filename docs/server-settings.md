# Server settings

The server writes `config/server.ini` when it first starts and reads it on every start. A `CARBON_*` variable, where
one exists, wins over the file.

## Limits per client address

Every player behind one router or one local proxy has the same address, and shares these.

| Setting | Variable | Default | Meaning |
| :--- | :--- | ---: | :--- |
| `[HostRuntime] MaxRegistrationsPerAddress` | `CARBON_MAX_REGISTRATIONS_PER_ADDRESS` | 5 | Accounts one address may register in 10 minutes. 0 sets no limit; a negative number stops the start. |
| `[TokenBucket] CapacityTokens`, `RefillTokensPerSecond` | none | 64, 32 | Requests one address may send at once, and how fast that budget comes back. |

Raise the registration limit for a server behind a local proxy, or where many players join from one network. The limit
on failed sign-ins (20 per address in 5 minutes) cannot be changed.
