# Running 1.2 and 3.5 side by side

- Audience: Operators
- Last verified against: December 26, 2026, by reading the code and with unit
  tests. Not tried on a running server yet
- Prerequisites: A working AAEmu 1.2 server, the databases and a client of
  ArcheAge 3.5

Both servers can run on one machine and share one MySQL instance. They have
their own ports, databases and accounts.

## What each server uses

| | 1.2 | 3.5 | Who connects |
| --- | --- | --- | --- |
| Login | 1237 | 1337 | Players |
| Game | 1239 | 1339 | Players |
| Stream | 1250 | 1350 | Players |
| Game server to login server | 1234 | 1334 | The game server |
| Web API | 1280 | 1380 | Your own tools |
| Login database | `aaemu_login` | `aaemu_login_35aac` | |
| Game database | `aaemu_game` | `aaemu_game_35aac` | |

An account of one server does not exist on the other. With `AutoAccount` on, it
is made at the first login.

## Set up the 3.5 server

1. Clone this repository into a folder of its own.
1. Place `compact.sqlite3` and `compact.server.table.sqlite3` for 3.5 in
   `AAEmu.Game/Data`. The `compact.sqlite3` of the 1.2 server does not work.
1. In `AAEmu.Login` and `AAEmu.Game`, copy `ExampleConfig.Local.json` to
   `Config.Local.json` and change:
   - `SecretKey` in both files, to the same random text of 16 characters or
     more. Do not use the key of the 1.2 server.
   - `Connections`, the address, port, user and password of your MySQL. Keep
     the two database names.
   - `GameServers` in the login file. `Host` is the address players use.
   - `ClientData` in the game file, the path to the 3.5 `game_pak`.
1. Build with `dotnet build`.
1. Start `AAEmu.Login`, then `AAEmu.Game`. At the first start they create their
   databases and all tables.
1. Log in with your own account and create a character before anyone else does,
   and before you add bots. The first account and the first character of a new
   server become game masters.
1. On a public server, remove the account `test` with the password `test`. Every
   new login database comes with it.

```sql
DELETE FROM aaemu_login_35aac.users WHERE username = 'test';
```

### When the MySQL user may not create databases

The start stops and names the missing rights. Create the databases as an
administrator and give your user all rights on them:

```sql
CREATE DATABASE aaemu_login_35aac;
CREATE DATABASE aaemu_game_35aac;
GRANT ALL PRIVILEGES ON aaemu_login_35aac.* TO 'your_user'@'localhost';
GRANT ALL PRIVILEGES ON aaemu_game_35aac.* TO 'your_user'@'localhost';
```

The game database has a trigger. With binary logging on, which is the default of
MySQL 8, creating one also takes the right `SUPER` or the server setting
`log_bin_trust_function_creators = 1` during the first start.

## If you already ran the original 3.5 server

The game database has the same name, `aaemu_game_35aac`, and is used as it is. The
accounts are the problem. The original server keeps them in `aaemu_login`, the
database of the 1.2 server, unless you changed that. In a new login database they
would get other numbers, and the characters would belong to the wrong players.

Start the new login server once so that it makes its database, stop it and copy
the accounts. This only reads from the 1.2 database:

```sql
DELETE FROM aaemu_login_35aac.users;
INSERT INTO aaemu_login_35aac.users
  (id, username, password, korea_challenge_hash, email, last_login, last_ip,
   created_at, updated_at, banned, ban_reason)
SELECT id, username, password, korea_challenge_hash, email, last_login, last_ip,
   created_at, updated_at, banned, ban_reason
FROM aaemu_login.users;
```

If the original server already had a login database of its own, enter its name in
`Config.Local.json` and mark it once as a 3.5 database, here `my_login_35`:

```sql
INSERT INTO my_login_35.updates (script_name, installed, install_date, last_error)
VALUES ('aaemu/client-3.5', 1, UTC_TIMESTAMP(), '');
```

## What protects the 1.2 server

- Before it writes anything, the 3.5 server looks at the configured databases. It
  stops when another server set them up, for example after a `Config.Local.json`
  of the 1.2 server was copied.
- With a key and an internal port of its own, a 3.5 game server cannot register
  at the 1.2 login server.

The 1.2 server has no such check. Never enter the 3.5 databases there.

## Firewall

Run `Scripts/Open-ServerPorts.ps1` as administrator on Windows. It opens TCP
1337, 1339 and 1350 and changes no other rule. Run it with `-Remove` to close
them again.

- If a script of yours sets the whole firewall, add the three ports there too.
- Open the same ports in the firewall of your hosting provider.
- Keep 1234, 1280, 1334, 1380 and MySQL closed. The 3.5 server answers on 1334
  and 1380 only to its own machine. The 1.2 server answers on 1234 and 1280 to
  everybody the firewall lets through.

## Launcher

Players need a 3.5 client. In the launcher, enter the address of the server with
port `1337`.

## Processor and memory

Both servers share them. A good start is the 3.5 server without bots, then a
few, while you watch the load of both.

Buildings are loaded zone by zone. With players or bots in every zone of the main
world they take about 1 GB. With several hundred bots, set
`World:NavCacheMegabytes` to 512, so that routes stay in memory.

## Common issues

- `was set up by another AAEmu server`: the config names a database of the 1.2
  server. Nothing was changed in it. Use the names from the table above.
- `Cannot initialize MySQL database`: see
  [the missing rights](#when-the-mysql-user-may-not-create-databases).
- `bad secret key` in the login log: `SecretKey` differs between the two 3.5
  config files.
- The server list is empty or entering the world fails: `Host` or `Port` in
  `GameServers` is wrong, or a port is still closed.

## Related

- [Installation & Setup](Installation-&-Setup)
- [Working with the Config.json files and server listings](Working-with-the-Config.json-files-and-server-listings)
- [Mini troubleshoot guide](Mini-troubleshoot-guide)
