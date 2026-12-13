# Shared Pathfinder discs

In the game without Nitrox, the discs of the **Pathfinder Tool** are objects of the tool that only the player who threw them sees, and they are gone after a reload. In this build **every player sees every disc**, and the server keeps them, so they are still there after a server restart.

## What players see

- A disc that a teammate throws appears on your screen at once, with the same push, and drifts to the place it comes to rest (the thrower's client reports that place 4 seconds after the throw).
- The discs look and behave like your own: the start marker on the first disc, the arrows that point back along the trail, and the green blink every 5 seconds.
- When the player who holds the tool takes the discs back (holds the **alt tool** key, the right mouse button by default), they shrink away on every screen.
- A player who joins later sees all the discs that are out.

## Whose discs they are

The discs belong to the **tool**, not to the player. A tool has at most 20 discs out, as in the game.

- They stay out when the thrower leaves the game.
- If the tool changes hands (dropped and picked up, or put in a locker and taken), the new holder can throw more discs with it, up to 20 in all, and can take all of them back.
- When you hold a tool whose discs you only saw as a teammate's (after a join, or after the tool changed hands), the tool takes them over the first moment you hold it: it counts them, blinks them and takes them back like its own.
- If the tool is destroyed (in a trash can, for example), its discs are gone for everybody.

## Rules the server keeps

- A disc is only kept for a Pathfinder Tool the server knows, at a place in the world, and up to 20 per tool. A throw that is refused stays on the thrower's screen only (as without Nitrox) and the server log says why.
- The server stamps the thrower's name from the connection, never from the packet.
- The discs are saved in the world file (`WorldData`, `PathfinderDiscs`). A world saved before MRE 1.9.0.10 simply has none. On load, the discs of a tool that is not in the world any more are dropped.

## Logs

Client and server lines start with `[Pathfinder]`: a throw, a reset, a tool taking over its discs, and on the server, how many discs were loaded with the world. A disc coming to rest is not logged.
