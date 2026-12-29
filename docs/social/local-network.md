# Friends on the same network

A singleplayer world can be opened to friends from its Game Menu, "Open to LAN" ([ADR-203](../adr/ADR-203-friends-on-the-same-network.md)). Up to eight play, the owner among them. A guest signs in with an account of their own in that world.

## Finding the world

While it is open the world calls its name, port and number of players to the local network every two seconds. A friend sees it under Multiplayer, "On the local network", a few seconds after the page opens. It goes from the list some seconds after it closes. A world of another version of Carbon is listed and cannot be entered.

| Network | Listed by itself | Otherwise |
| :--- | :--- | :--- |
| Same home network | Yes | Type the address |
| Radmin VPN | Yes | Type the address |
| Hamachi | Usually | Type the address |
| Tailscale | No, it carries no broadcasts | Type the address |

To type an address: the owner copies one from the Local Network page of the Game Menu; the friend chooses Multiplayer, "Direct Connection", and enters it with its port.

## When it does not work

- **Windows' firewall asks about Carbon.** Allow it on your network, on both computers. The owner's needs it to be joined, the friend's to hear the call.
- **The world is not listed but the address works.** A firewall or the router drops broadcasts; keep using the address.
- **Ports.** A world takes TCP 57210 and UDP 57211 when they are free. The calls go to UDP 57212.
