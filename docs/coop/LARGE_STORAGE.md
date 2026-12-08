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

The size is in `%APPDATA%\Nitrox\storage.cfg`. The game writes the file with the defaults the first time it starts with this build:

```
Width=7
Height=30
```

Width can be 1 to 8 (two grids sit side by side in the PDA, wider than 8 they touch), Height 1 to 100. A value outside that range is clamped, an unreadable one is ignored; the game's log says which. Changes take effect the next time the game starts.

**Every player of a server must use the same numbers.** The grid is made by each player's own game: when one player puts an item into a locker that is full in another player's smaller grid, that player's copy has no room for it.

## Multiplayer

The server needs no setting for this. When a player moves an item into a container, the client tells the server the size of the item and of the container, and the server only refuses the move when the container is already full by that count (`ContainerCapacityArbiter`). With the bigger grids the clients report the bigger size, so the server accepts as much as the grid holds. The other players' copies of a player's inventory are made with the same size.

## How it is made

* `StorageContainer.Awake` (prefix, `StorageContainer_Awake_LargeStorage_Patch`) resizes the containers listed above before they are made; `LargeStorage.IsLarge` decides which ones by the tech type that owns the container (Locker, SmallLocker, SmallStorage, LuggageBag), by the Cyclops and a `locker` in the name, by the escape pod, or by being the Prawn Suit's own storage.
* `Exosuit.UpdateStorageSize` (postfix) sets the Prawn Suit's storage back to the large size after the game sized it for its storage modules.
* `SeamothStorageContainer.Awake` (prefix) sets the size of a Seamoth storage module.
* `Inventory.Awake` (postfix) resizes the player's own inventory; `RemotePlayer` makes the copies of the other players' inventories with the same size.
* `uGUI_ItemsContainer.OnResize` (postfix) puts a grid higher than eight rows into a scrolling window (`LargeStorageScroll`): a mask eight rows high with the grid inside it, moved a whole row at a time, and a scrollbar next to it.
* The numbers, the file and the scroll arithmetic are in `StorageSizeRules`, tested by `StorageSizeRulesTest`.

## Known limits

* A gamepad can select an item in a row that is scrolled out of sight; the grid does not follow the selection.
* Large items (2 or 3 rows high) that are cut by the top or the bottom edge of the window are shown in part.
