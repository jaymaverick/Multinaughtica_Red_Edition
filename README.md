# Multinaughtica Red Edition (MRE)

## What this is

Multinaughtica Red Edition is a multiplayer (co-op) mod for **Subnautica**. It is a fork of [MultiNaughtica](https://github.com/Alexander1170/MultiNaughtica), which is itself a fork of [Nitrox](https://github.com/SubnauticaNitrox/Nitrox), with more fixes and features on top.

> **This is not Nitrox, and it is not MultiNaughtica.** It is not made, endorsed or supported by the Nitrox team or by the MultiNaughtica author, and it has nothing to do with Unknown Worlds Entertainment, the makers of Subnautica. Please do not report problems with this mod to them. If you want stock Nitrox, get it from the [Nitrox project](https://github.com/SubnauticaNitrox/Nitrox).

**Shared as it is, and updated from time to time.** There is no promise of support or fixes, but you are welcome to [open an issue](https://github.com/jaymaverick/Multinaughtica_Red_Edition/issues): issues are read, and some of them may get fixed in a later release.

- **Current version:** 1.9.0.17 MRE
- **Made for:** Subnautica, game version **83031**

Everybody who plays together must use **the same release zip**: the game refuses a server of another build and tells you so.

## What is new in Red Edition

**Fixes**
- Fixed the synchronisation of Bleeders, the Seamoth rider bar and vehicle damage between players.
- Fixed duplicate ids in Cyclops spawns.
- Fixed a bug where world objects (such as Lifepod 4) could stay invisible to one player when the game stopped loading their area while the server's data was on its way
- Fixed the chair sitting bug.
- Client clocks now sync with the server once per minute, so vehicles do not drift out of sync.
- Improved syncing and many smaller bug fixes, including world packets held back while a player is still joining, and base water and cracks cleaned up when pieces are removed.

**Sitting, sleeping and gear**
- Diving gear is hidden while a player sits down and shows again when they stand up.
- Beds are usable: a sleeping player lies in their bed (one per side of a double bed) with their gear hidden, and the gear shows again when they get up.
- Gear is reset to visible when a player leaves a base.
- A remote Cyclops pilot stands at the helm with their hands on the wheel.

**Scanner rooms and cameras**
- Scanner rooms are stable and now fully work in multiplayer.
- Camera drones are shared between players: a player flying a scanner room camera is seen live by everybody, one pilot per camera.
- Camera lights are synced between players.
- The Cyclops camera drone was rebuilt (see "What MultiNaughtica adds to Nitrox" below).

**Teamwork**
- Pathfinder Tool discs show up on every player's screen, and the server keeps them over a restart. Guide your partner through tricky caverns (`docs/coop/PATHFINDER.md`).
- The Cyclops threat indicator shows where the other players are.

**Storage**
- Server-side expanded inventory: every player and every storage container (the player inventory, lockers, the escape pod locker, the Cyclops lockers, the Waterproof Locker, the Carry-All, and the Seamoth and Prawn Suit storage) is **7 by 30** by default. The PDA shows 8 rows at a time; a taller grid scrolls with the **mouse wheel** or a **scrollbar**. Other containers (reactors, fridges, planters and so on) keep the game's size.
- On a server, the server decides the size. The server owner sets it in the world's `server.cfg` (`StorageWidth=7`, `StorageHeight=30`; width 1 to 8, height 1 to 100), and every player who joins gets that size. In single player the size comes from `%APPDATA%\Nitrox\storage.cfg`. The details are in `docs/coop/LARGE_STORAGE.md`.

**Everything else**
- All the mods of the original MultiNaughtica are included.
- Works with portable Subnautica installations, with no walking the plank: the launcher starts `Subnautica.exe` directly instead of asking Steam to start it. Because of that, Steam extras such as the overlay and Steam Input may not work while you play multiplayer.
- An admin `/cracks` command lists and removes saved base cracks.
- One version name everywhere: the release zip, the launcher, the server log and the loading screen all show the same version. The first three numbers are the Nitrox version the fork is based on (1.9.0), the last one counts Red Edition releases.

## What MultiNaughtica adds to Nitrox

Everything from the original MultiNaughtica is kept as it was, **except the Cyclops camera drone** (see below). See `docs/coop` for the details of each feature.

**Vehicles and the Cyclops** (`docs/coop/VEHICLE_UPGRADES.md`)
- New vehicle modules: deeper depth modules for the Seamoth, the Prawn Suit and the Cyclops, a Seamoth afterburner, solar chargers, tow hooks, a Seamoth rider bar, and a Cyclops power share that charges nearby vehicles and draws emergency power from a docked one.
- Two extra module slots on every vehicle, and eight quick slots for the player instead of five (the keys 6, 7 and 8 can be rebound in the options).
- Cyclops crew stations, each for a second player: a navigator (terrain hologram, map console, marks and a sonar ping), a gunner (fires stasis spheres from the hull), an engineer (routes power, manages overheating and damage on a PDA page) and a drone bay (see below).
- A server setting for the numbers of all of these, in `server.cfg`.

**Teamwork**
- Quick ping: look at something and press the middle mouse button, and everybody sees a marker (`docs/coop/QUICK_PING.md`).
- Buddy oxygen: hold a key next to a teammate who is low on air to share yours (`docs/coop/BUDDY_OXYGEN.md`).
- Crafting from the lockers of a base or a Cyclops (`docs/coop/CRAFTING.md`).
- A line under every other player's name in the PDA's player list (health, food and water, distance, depth, vehicle), a "Saving..." indicator when the server saves, and a "Clear all" button for the PDA's databank badges.

**Player models and emotes** (`docs/coop/PLAYER_MODELS.md`)
- You can wear a custom 3D character that the other players see, and use an emote wheel (hold G). **No model is included**: you bring your own `.glb` file. See "Player models" below.

### What changed in the Cyclops camera drone, and why

In the original MultiNaughtica, the Drone Bay held a craftable Scout Drone item that lived in a dock on the Cyclops hull, with its own battery, health and a zapper. In co-op this did not hold up: the docked drone overlapped the hull, and the physics pushed the Cyclops sideways with nobody at the helm, and the drone's battery, health and dock state kept falling out of sync between players.

Red Edition rebuilds it as a **launched, short-lived scout drone**:
- With the Drone Bay module installed, the left screen of the vehicle bay terminal launches a drone. A launch costs Cyclops energy (50 by default, free in creative), and the terminal shows the cost as a share of the Cyclops' power.
- The drone flies for 90 seconds with a countdown on the camera screen and a warning in the last 10 seconds, then self-destructs with a harmless flash. Leaving the console ends it at once. The next launch waits 60 seconds. While the Cyclops lacks the power of a launch, the wait is frozen.
- The drone is not an item: it cannot be crafted, docked or picked up. Its battery stays full and it takes no damage. The zapper is gone.
- The server owns the drone's clock, and every player sees the drone and its lights where the pilot flies it.
- Marks and the range limit work as before.

All the numbers can be changed in `server.cfg`. The details are in `docs/coop/VEHICLE_UPGRADES.md`.

## What you need to run this

- **Any operating system** that runs Subnautica.
- **Your own copy of Subnautica, game version 83031**, installed and working. This mod is for the first game only: **it will not work with Below Zero**. Nothing from the game is included in this mod.
- **Microsoft .NET Runtime 10 and ASP.NET Core Runtime 10.** Many PCs already have them. If the launcher does not open, install both from [Microsoft's .NET 10 download page](https://dotnet.microsoft.com/download/dotnet/10.0): under "Run apps - Runtime", pick the installers for your system (x64 on most PCs).

**Do NOT install** the original Nitrox, BepInEx, QModManager or any other mod loader. The release is a complete, modified Nitrox with its own launcher, server and game client, and it needs nothing else. Other mods are not supported in multiplayer, and the launcher warns you if it finds them in the game folder. Do not run the launcher of stock Nitrox at the same time: both patch the same game folder.

## Install

1. Download the `MultiNaughtica_1.9.0.17_MRE_win_x64.zip` file from the [Releases page](https://github.com/jaymaverick/Multinaughtica_Red_Edition/releases/latest), under **Assets**. Do not use **Source code (zip)** or the green **Code** button: they only hold the source code.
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

You need the .NET 10 SDK and Windows. `dotnet build Nitrox.slnx -c Release` builds everything, `dotnet test Nitrox.Test/Nitrox.Test.csproj` runs the tests, and `docs/coop/tools/package_release.ps1` builds the release zip. This version is **Multinaughtica Red Edition 1.9.0.17 MRE** (`MreVersion` in `Directory.Build.props`, the only number to change for a release). The first three numbers are the Nitrox version the fork is based on, the last one counts MRE releases: raise the last number by one for every zip you hand out (1.9.0.3, 1.9.0.4, ...). When the fork moves to a new Nitrox base, change `<Version>` and start again at 1 (for example 1.10.0.1). The version is part of the connection key, so two different releases cannot join each other; the build refuses an `MreVersion` that is not four numbers or does not start with the Nitrox base.

## Credits and licence

Multinaughtica Red Edition is a fork of **[MultiNaughtica](https://github.com/Alexander1170/MultiNaughtica)**, which is built on **[Nitrox](https://github.com/SubnauticaNitrox/Nitrox)**, the open source Subnautica multiplayer mod. It owes everything underneath to the Nitrox team and all of its contributors, and to the MultiNaughtica author. Please support them. The changes in this fork are described in `NOTICE.md`.

It uses the same licence as Nitrox: the **GNU General Public License v3** (`LICENSE.txt`). The copyright notices of the original authors are kept as they are. Subnautica is a trademark of Unknown Worlds Entertainment; this project is not affiliated with them.
