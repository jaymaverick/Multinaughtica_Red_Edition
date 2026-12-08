# Large storage

Every storage that a player fills by hand gets one big grid, **7 columns wide and 30 rows high**:

- the player's inventory
- the Locker and the Small Locker
- the escape pod's locker
- the lockers built into the Cyclops
- the Waterproof Locker and the Carry-All
- every Seamoth storage module (the torpedo modules keep their size)
- the Prawn Suit's storage (always the full size; storage modules no longer change it)

Everything else keeps the game's size: bioreactor, nuclear reactor, filtration machine, aquariums, planters, trash cans, fridges and so on.

## Scrolling

The PDA shows eight rows of a grid at a time. A grid that is higher scrolls:

- turn the **mouse wheel** over the grid, one row per notch, or
- drag the **scrollbar** to the right of the grid (a copy of the PDA's own scrollbar), or click above or below its handle.

A grid starts at its top row every time the PDA opens. Rows that are scrolled out of sight cannot be clicked.

## Changing the size

### On a server

The server decides. Its `server.cfg` (in the world's folder, next to `CraftFromLockers`) has:

```
StorageWidth=7
StorageHeight=30
```

When a player joins, the server sends these two numbers with its answer to the join request (`MultiplayerSessionReservation`), which arrives in the main menu before the game loads the world. The player's game uses them for the whole visit, instead of its own `storage.cfg`, so every player of a server has the same grids. The player's `storage.cfg` is not read for this and is never written. When the player leaves the server, the game goes back to `storage.cfg`.

Width can be 1 to 8, Height 1 to 100. A number outside is clamped to the nearest limit; the server log says so once, and always says `Players get large storage of WxH` the first time a player joins. A changed size counts for players who join after the change (restart the server after editing `server.cfg`). Making the grid smaller does not delete items, but items that no longer fit are hard to get at, so empty the far rows first.

### In single player

The size is in `%APPDATA%\Nitrox\storage.cfg` (under Proton: `.config/Nitrox` inside the game's prefix). The game writes the file with the defaults the first time it starts with this build:

```
Width=7
Height=30
```

Same limits as above. A value outside the range is clamped, an unreadable one is ignored; the game's log says which. Changes take effect the next time the game starts.

## Multiplayer

The server checks room in a container by the sizes the clients report: when a player moves an item into a container, the client tells the server the size of the item and of the container, and the server only refuses the move when the container is already full by that count (`ContainerCapacityArbiter`). Because every client now gets its size from the server, they all report the same size. The other players' copies of a player's inventory are made with the same size.

Server and client must be the same build: the join answer has two more numbers than before, so the connection key (`CoopProtocol`) differs from older builds, and an older game is refused with a message that names the server's build.

## How it is made

* `StorageContainer.Awake` (prefix, `StorageContainer_Awake_LargeStorage_Patch`) resizes the containers listed above before they are made; `LargeStorage.IsLarge` decides which ones by the tech type that owns the container (Locker, SmallLocker, SmallStorage, LuggageBag), by the Cyclops and a `locker` in the name, by the escape pod, or by being the Prawn Suit's own storage.
* `Exosuit.UpdateStorageSize` (postfix) sets the Prawn Suit's storage back to the large size after the game sized it for its storage modules.
* `SeamothStorageContainer.Awake` (prefix) sets the size of a Seamoth storage module.
* `Inventory.Awake` (postfix) resizes the player's own inventory; `RemotePlayer` makes the copies of the other players' inventories with the same size.
* `uGUI_ItemsContainer.OnResize` (postfix) puts a grid higher than eight rows into a scrolling window (`LargeStorageScroll`): a mask eight rows high with the grid inside it, moved a whole row at a time, and a scrollbar next to it.
* The server's size: the options `StorageWidth` / `StorageHeight` (`SubnauticaServerOptions`), clamped and put into `MultiplayerSessionReservation` by `PlayerManager.ReservePlayerContext`. The client calls `LargeStorage.UseServerSize` in `JoinServerBackend` right before it starts loading the game, and `LargeStorage.UseLocalSize` when the session is cleared (`MultiplayerSessionManager.ClearSessionState`).
* The numbers, the file, the clamp and the scroll arithmetic are in `StorageSizeRules`, tested by `StorageSizeRulesTest`.

## Known limits

* A gamepad can select an item in a row that is scrolled out of sight; the grid does not follow the selection.
* Large items (2 or 3 rows high) that are cut by the top or the bottom edge of the window are shown in part.
