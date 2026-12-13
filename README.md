# Multinaughtica Red Edition (MRE)

A multiplayer (co-op) mod for **Subnautica**, for a few friends playing together. It is a fork of [MultiNaughtica](https://github.com/Alexander1170/MultiNaughtica), which is itself a **fork of [Nitrox](https://github.com/SubnauticaNitrox/Nitrox)**, with extra features and changes on top.

The current version is **1.9.0.3 MRE**. Everybody who plays together must use **the same release zip**: the game refuses a server of another build and tells you so.

> **This is not an official Nitrox release.** It is not made, endorsed or supported by the Nitrox team or the MultiNaughtica author, and it has nothing to do with Unknown Worlds Entertainment, the makers of Subnautica. If you want stock Nitrox, get it from the [Nitrox project](https://github.com/SubnauticaNitrox/Nitrox).

**Shared as it is. There is no support, no promise of fixes and no promise to answer issues.** Please read "Things to know" below before you use it.

## What is new in Red Edition

**Bigger storage (inventory mod).** The player inventory, the Small Locker, the Locker, the escape pod locker, the Cyclops lockers, the Waterproof Locker, the Carry-All, the Seamoth storage and the Prawn Suit storage are all **7 by 30**. The PDA shows 8 rows at a time; a taller grid scrolls with the **mouse wheel** or a **scrollbar** next to it. Other containers (reactors, fridges, planters and so on) keep the game's size.

**On a server, the server decides the size.** The server owner sets it in the world's `server.cfg`:

```
StorageWidth=7
StorageHeight=30
```

Every player who joins gets that size automatically, so all lockers match. Width can be 1 to 8 and Height 1 to 100; players get a new size the next time they join.

**In single player** the size comes from `%APPDATA%\Nitrox\storage.cfg` (the game writes it the first time it starts, with `Width=7` and `Height=30`). That file is ignored while you are on a server and is never overwritten by one. The details are in `docs/coop/LARGE_STORAGE.md`.

**Steam launch fix (1.9.0.1).** Removed walking the plank for compatibility with portable installations. The launcher now always starts `Subnautica.exe` directly instead of asking Steam to start it, so the game opens with the multiplayer patch loaded. Because the game is not started through Steam, Steam extras such as the overlay and Steam Input may not work while you play multiplayer.

**Version name.** The release zip, the launcher, the server log and the loading screen all show the same version, **1.9.0.3 MRE**. The first three numbers are the Nitrox version the fork is based on (1.9.0), the last one counts Red Edition releases.

## What MultiNaughtica adds to Nitrox

On top of Nitrox's multiplayer, this fork also has (see `docs/coop` for the details of each):

**Vehicles and the Cyclops** (`docs/coop/VEHICLE_UPGRADES.md`)
- New vehicle modules: deeper depth modules for the Seamoth, the Prawn Suit and the Cyclops, a Seamoth afterburner, solar chargers, tow hooks, a Seamoth rider bar, and a Cyclops power share that charges nearby vehicles and draws emergency power from a docked one.
- Two extra module slots on every vehicle, and eight quick slots for the player instead of five (the keys 6, 7 and 8 can be rebound in the options).
- Cyclops crew stations, each for a second player: a navigator (terrain hologram, map console, marks and a sonar ping), a gunner (fires stasis spheres from the hull), an engineer (routes power, manages overheating and damage on a PDA page) and a drone bay that launches short-lived scout drones (they cost Cyclops energy, fly for a set time and self-destruct). The author has tested these stations by hand in the game, but they are new: expect rough edges.
- A server setting for the numbers of all of these, in `server.cfg`.

**Teamwork**
- Quick ping: look at something and press the middle mouse button, and everybody sees a marker (`docs/coop/QUICK_PING.md`).
- Buddy oxygen: hold a key next to a teammate who is low on air to share yours (`docs/coop/BUDDY_OXYGEN.md`).
- Crafting from the lockers of a base or a Cyclops (`docs/coop/CRAFTING.md`).
- Shared Pathfinder discs: every player sees the discs of the Pathfinder Tool, and the server keeps them over a restart (`docs/coop/PATHFINDER.md`).
- A line under every other player's name in the PDA's player list (health, food and water, distance, depth, vehicle), a "Saving..." indicator when the server saves, and a "Clear all" button for the PDA's databank badges.

**Player models and emotes** (`docs/coop/PLAYER_MODELS.md`)
- You can wear a custom 3D character that the other players see, and use an emote wheel (hold G). **No model is included**: you bring your own `.glb` file. See "Player models" below.

**Fixes to the synchronisation** of bases, vehicles, creatures, the story and other players' movement, found while playing in small groups. They are not complete, and some things are still wrong.

## What you need before you start

- **Windows 10 or 11, 64 bit.**
- **Your own copy of Subnautica** (the first game, not Below Zero), installed and functioning. This mod is built for 83031. Nothing from the game is included in this mod.
- **Microsoft .NET Runtime 10 and ASP.NET Core Runtime 10** (x64). Many PCs already have them. If the launcher does not open, install both from [Microsoft's .NET 10 download page](https://dotnet.microsoft.com/download/dotnet/10.0) (under "Run apps - Runtime", pick the x64 Windows installers).

You do **not** need to install Nitrox: the release is a complete, modified Nitrox with its own launcher, server and game client. You do not need BepInEx or QModManager either. Other mods are not supported in multiplayer, and the launcher warns you if it finds them in the game folder. Do not run the launcher of stock Nitrox at the same time: both patch the same game folder.

## Install

1. Download the `MultiNaughtica_1.9.0.3_MRE_win_x64.zip` file from the [Releases page](https://github.com/jaymaverick/Multinaughtica_Red_Edition/releases/latest), under **Assets**. Do not use **Source code (zip)** or the green **Code** button: they only hold the source code.
2. Unzip it and **copy all of its files into your Subnautica game folder** (the folder that has `Subnautica.exe` in it). On Steam you can find it by right-clicking Subnautica in your library, then **Manage**, then **Browse local files**.
3. Double-click **`Nitrox.Launcher.exe`** in the game folder. If Windows says "Windows protected your PC", click **More info**, then **Run anyway**.
4. Press **PLAY MULTIPLAYER**. In the game choose **Multiplayer**, add or pick your host's server and join.

To update, copy the files of the new release over the old ones. Make sure your friends update too.

**What the launcher changes in the game.** When you press **PLAY MULTIPLAYER**, the launcher copies `NitroxPatcher.dll` into `Subnautica_Data\Managed` and adds a small patch to the game's `Assembly-CSharp.dll`. **SINGLEPLAYER** takes the patch out again. To remove the mod, press **SINGLEPLAYER** once, delete the files you copied in, or use Steam's "Verify integrity of game files".

**Your worlds and settings** are in `%APPDATA%\Nitrox`, which stock Nitrox uses too. Removing the mod keeps them.

## Hosting a game

1. In the launcher, open **Servers** and create a new server (world). Use a world made with this version.
2. The server listens on **UDP port 11000**. If your friends are not on your own network, either use a VPN such as Tailscale, or **forward UDP 11000** on your router to the PC that runs the server.
3. **Set a world password** (letters, digits and the underscore only) on the world's **Manage** page whenever the server can be reached from the internet.
4. Start the server, and give your friends your address.

## Player models

This version ships **no player models**. To use one, put your own `.glb` file (a humanoid with a Mixamo-style skeleton) into `%APPDATA%\Nitrox\models`, then choose it in the game under Options, Nitrox, **Model the others see**. The other players only see it if they have the same file. With no model installed, the list only shows **Default** and there is no emote wheel. `docs/coop/PLAYER_MODELS.md` (`PLAYER_MODELS.md` in the zip) explains where to get a model, what the file has to be, the profile file, tuning and emotes. Only use models you have the right to use.

## Things to know

- **No support.** This is shared as it is. Nobody is obliged to fix bugs or answer questions. You are welcome to fork it and change it.
- I will try to help fix issues that are reported but again there is no promise on the timeline. I am excited to share this with other but I am just one person with a Claude Sub haha but I am happy to try to fix what you report.
- **Play only with people you trust.** The server relays what a client sends to the other clients and does not authenticate it, so a modified client can send things that harm other players or alter the world. Set a password and do not share it with strangers. See `SECURITY.md`.
- **Back up your worlds.** Saves are in `%APPDATA%\Nitrox\saves`. The server keeps its last backups, but a copy of your own is cheap.
- **Written mostly with AI tools.** Most of the code, tests and documentation of this fork were written with AI tools (Claude, from Anthropic), directed and checked by a person and play-tested in small groups. It has had far less play-testing than a mature mod.

## Building from source

You need the .NET 10 SDK and Windows. `dotnet build Nitrox.slnx -c Release` builds everything, `dotnet test Nitrox.Test/Nitrox.Test.csproj` runs the tests, and `docs/coop/tools/package_release.ps1` builds the release zip. This version is **Multinaughtica Red Edition 1.9.0.3 MRE** (`MreVersion` in `Directory.Build.props`, the only number to change for a release). The first three numbers are the Nitrox version the fork is based on, the last one counts MRE releases: raise the last number by one for every zip you hand out (1.9.0.3, 1.9.0.4, ...). When the fork moves to a new Nitrox base, change `<Version>` and start again at 1 (for example 1.10.0.1). The version is part of the connection key, so two different releases cannot join each other; the build refuses an `MreVersion` that is not four numbers or does not start with the Nitrox base.

## Credits and licence

Multinaughtica Red Edition is a fork of **[MultiNaughtica](https://github.com/Alexander1170/MultiNaughtica)**, which is built on **[Nitrox](https://github.com/SubnauticaNitrox/Nitrox)**, the open source Subnautica multiplayer mod. It owes everything underneath to the Nitrox team and all of its contributors, and to the MultiNaughtica author. Please support them. The changes in this fork are described in `NOTICE.md`.

It uses the same licence as Nitrox: the **GNU General Public License v3** (`LICENSE.txt`). The copyright notices of the original authors are kept as they are. Subnautica is a trademark of Unknown Worlds Entertainment; this project is not affiliated with them.
