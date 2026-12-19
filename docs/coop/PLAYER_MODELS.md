# Adding your own player model

Multinaughtica Red Edition can show the other players as a custom 3D character instead of the normal diver. **No model is included**: you bring your own `.glb` file, put it in a folder, and pick it in the Options menu. This page tells you where to get a model, what the file has to be, where it goes, how to describe it in a small profile file, and how to check that it looks right in the game.

A model is optional in every way. With no model installed, the Options list shows only **Default** (the normal diver), there is no emote wheel, and nothing else changes.

Only use models you have the right to use. Many characters are somebody else's property.

## In short

1. Get a humanoid model as one **`.glb`** file, with a **Mixamo-style skeleton** (bones named `mixamorig:Hips`, `mixamorig:Spine`, and so on). See "Getting a model".
2. Name it `player-<something>.glb` and put it in `%APPDATA%\Nitrox\models`. To get there, paste `%APPDATA%\Nitrox` into the address bar of a File Explorer window, and make the `models` folder if it is not there.
3. Start the game, press **Escape**, **Options**, the **Nitrox** tab. Under **Player model**, set **Model the others see** to your model.
4. Everybody who should see you in it needs **the same file under the same name**. Otherwise they see the normal diver.
5. **Look down** in the game: you see the model's legs and feet. If you still see the normal diver, see "If it does not work".

## Getting a model

The game needs a humanoid that is already rigged with Mixamo's skeleton and saved as one `.glb` file ("What the file has to be" has the details). Two ways to get one:

- **A tool that rigs a humanoid and exports a `.glb` with Mixamo's bone names.** This is the way that was tested: the models used while making this fork came from [Meshy](https://www.meshy.ai), rigged there and downloaded as `.glb`. One of them needed the fix for "A finger chain that hangs off the forearm" under Pitfalls.
- **[Mixamo](https://www.mixamo.com).** Upload a character or pick one of theirs, let Mixamo rig it, and download it as FBX. Mixamo has no `.glb` download, so open the FBX in Blender, apply the scale of the armature (see "Scaled nodes" under Pitfalls) and export it as **glTF Binary (.glb)** with the textures inside the file. This way has not been tried.

## Where the files go

| Folder | What it is for |
|---|---|
| `%APPDATA%\Nitrox\models` | Your own models. This is the one to use. |
| `<the folder with the launcher>\Resources\PlayerModels` | Models that come with an install. This build ships none. |

If a file with the same name is in both folders, the one in `%APPDATA%\Nitrox\models` wins, together with the profile beside it.

Uninstalling or updating the mod does not remove your models: they live in `%APPDATA%\Nitrox\models`, not in the game folder.

The **id** of a model is its file name without `.glb`: 1 to 40 letters, digits, dots, dashes and underscores (`player-sample.glb` has the id `player-sample`). A file with any other name (blanks, other letters, too long) is skipped, and the game log says why.

The model file is never sent over the network. When you pick a model, the game tells the others its id and the **length of the file**. Other players see you in it only if they have a file of that id and of that length. Otherwise they see the normal diver and the log says so once.

## Choosing a model

**Options, Nitrox, Player model, Model the others see**: a list with **Default** and one entry per model that was found. The choice is saved with the game's settings and takes effect at once, in the middle of a game. Picking **Default** gives you the normal diver back. The folders are read once, the first time the game needs the list; if you add a file while the game runs, restart the game.

**Show my model in first person** (same place, on by default): your own first-person view uses your model. Looking down, you see its legs and feet, and its arms and hands hold your tools, the PDA and the Cyclops wheel. Switch it off to see the normal diver's body again. The others always see your model, whatever this setting says.

## If it does not work

The game writes what it did into its log: `%APPDATA%\Nitrox\logs\game[<your name>]-<date>.log` (`game-<date>.log` if you have not joined a server yet). Search it for `[PlayerModels]`:

| Line in the log | What it means |
|---|---|
| `0 models found:` | No file was found. Check the folder, and that the name really ends in `.glb` (Windows may hide the ending). |
| `1 models found: player-sample` | The file was found, and this is its id. |
| `the file ... cannot be a model` | The file name breaks the rules for an id. |
| `the model 'player-sample' (...) could not be loaded: ...` | The file was refused, and the line says why. |
| `loaded 'player-sample' ...` | The file was read. |
| `told the server that this player wears 'player-sample' (... bytes)` | You are wearing it. |
| `'player-sample' is worn by <name>: ...` | You see that player in it. |
| `<name> wears the model 'player-sample' and this game has no file of that name` | That player wears a model that you do not have. |
| `<name> wears the model 'player-sample' with a file of ... bytes and this game's file of ...` | You both have the file, but not the same one. |

The folders are read once, the first time the game needs the list, so these lines appear after you join a server or open the list in the Options menu.

## What the file has to be

- **glTF 2.0 binary** (`.glb`), with the textures inside the file.
- **One skinned mesh**, made of triangles. The mesh needs `POSITION`, `NORMAL`, `TEXCOORD_0`, `JOINTS_0` and `WEIGHTS_0`.
- **One or several materials.** A mesh with several materials (in Blender: one object with several material slots, which the exporter writes as one primitive per material) keeps each one: every part is drawn with its own textures, as the game draws its own diver. So a model made from game parts can keep each part's own textures and UV layout instead of having everything baked into one texture, which leaves each part only a corner of the image. Two materials that use the same image share one texture in memory.
- **Textures**: the base colour is enough. Each image counts once, so ten 2048 pixel textures load in ten steps of about a tenth of a second and take about ten times the memory of one. A normal map and a metallic-roughness map are used when they are there; without a normal map the model gets a flat one. Large textures cost loading time: a 2048 pixel texture takes about a tenth of a second to decode, a 4096 pixel one about four times that. Once loaded, the textures are compressed the way the game's own are (DXT), so a 4096 pixel texture takes about 22 MB of video memory as a PNG (11 MB as a JPEG) instead of about 90 MB; the sides of a texture must be multiples of 4 for that, which every power of two is.
- **The skeleton is Mixamo's.** The nodes are named `mixamorig:` followed by the Mixamo bone name: `Hips`, `Spine`, `Spine1`, `Spine2`, `Neck`, `Head`, `HeadTop_End`; for each side `LeftShoulder`, `LeftArm`, `LeftForeArm`, `LeftHand`, `LeftHandThumb1` to `4`, `LeftHandIndex1` to `4`, and the same for `Middle`, `Ring` and `Pinky`; and `LeftUpLeg`, `LeftLeg`, `LeftFoot`, `LeftToeBase`, `LeftToe_End`. That is 65 bones. A bone that is missing is named in the log and its limb stays at the rest pose. A model from Mixamo, or from a tool that exports Mixamo's skeleton, has all of them.
- **Fingers need four bones each** (three that move the mesh and the tip). A finger that is missing stays at its rest pose and the log names it; a hand without its four knuckle bones is left at the pose copy of the body, and the log says why.
- **Extra bones** (hair, a skirt) are fine. They stay at their rest pose in the frame of their parent; there is no physics.
- **Units and orientation**: metres, Y up, the character faces +Z with its left side at +X (what Blender's glTF exporter makes). The model stands with its feet at y = 0, about 1.7 m tall.
- **Every node has scale 1.** Apply the scale of the armature before exporting (in Blender: apply all transforms). A scale on a bone is not handled.
- **The rest pose** can be an A pose or a T pose. The game lines every bone up with the diver's by the direction it points to, and the hands by the way the palm lies. Hands of different sizes are fine.
- **What the reader refuses** (the game log says which): another glTF version, required extensions such as Draco or meshopt, an external buffer, a sparse accessor, a node given as a matrix instead of translation and rotation, cubic-spline animation, a mesh that is not triangles, a file with no skinned mesh.
- **Size**: the game sizes the model by its hips, so that its feet stand on the floor. A model with short legs comes out taller than 1.7 m, one with long legs smaller. A profile can change this (below).

A skeleton whose bones are spelled differently (`mixamorig_Hips`, `R_Hand`) is possible: the profile's `bones.prefix` and `bones.map` say how the rig names its bones.

## The profile: `<id>.profile.json`

A model works without a profile. The profile is a small JSON file next to the model, with the same name and `.profile.json` instead of `.glb` (`player-sample.profile.json`). It only overrides what the game measures wrongly, or says what no measurement can, such as the name in the Options list. Every field is optional. A field the game cannot read is a line in the log (`profile of '<id>': ...`) and keeps its default; a profile never stops the game.

```json
{
  "schema": 1,
  "displayName": "Sample Diver",
  "notes": "Exported from Mixamo, nothing changed.",
  "scale": { "source": "hips" },
  "firstPerson": { "hiddenBones": ["Head"] },
  "emotes": { "shared": false }
}
```

| Field | Meaning | Default |
|---|---|---|
| `displayName` | The name in the Options list. Plain keyboard characters, at most 40 (the game's font lacks other letters). | The file name made presentable: `player-sample_diver` shows as "Sample Diver". |
| `notes` | Free text for whoever works on the model next. | none |
| `scale.source` | How the model is sized against the diver: `hips` (the feet stand on the floor) or `head`. | `hips` |
| `scale.factor` | An explicit size factor (0.2 to 5), instead of working it out. | none |
| `eyeHeight` | The height of the model's eyes above its feet, in the model's own units (0.3 to 3). With `scale.source` set to `head`, the eyes then land at the diver's camera. | the head bone |
| `items.offset`, `items.turn` | Held items are turned exactly as the diver holds them and sit as far from the model's hand as from his; these move and turn them all from there, for a hand that is not shaped like the diver's: metres right, up and forward of the attach point, and degrees about its axes (x, then y, then z). Seen on the other players' screens (your own held items stay at the diver's hand). Can be tuned while the game runs. | 0, 0, 0 |
| `legs.inward` | Degrees each thigh is turned toward the other, with the shins kept straight so the feet come in with the knees. The model gets the diver's leg angles, which open a gap between wider thighs; 3 to 8 closes it. Negative turns them apart. From -20 to 20, tuned while the game runs. | 0 |
| `legs.feet`, `legs.toes` | Degrees the feet are tipped toes-up (the toes go with them), and the toes alone bent up; negative turns them down. For a model that stands on its toes where the diver's feet are flat. From -45 to 45, tuned while the game runs. | 0 |
| `offset` | Moves the whole model, in metres right, up and forward of the diver (e.g. `[0, 0, -0.08]`), so that the middle of its body is on the point the diver turns about, for a model that seems to turn around a point in front of or behind it. Not in your own first-person view, which has `firstPerson.offset`. From -0.3 to 0.3 on each axis, tuned while the game runs. | 0, 0, 0 |
| `gearLift` | How many metres the model is raised while its gear version shows, for fins that reach below the soles and sink into the floor (0.02 to 0.05 is usually enough). From -0.2 to 0.2. | 0 |
| `mask` | The diver's own mask, worn on the model's head while its gear version shows, drawn with the game's own see-through glass. `mask.from`: `diveSuit` (the mask of the dive suit), `rebreather`, or the path of a mesh under the diver's `player_view`. `mask.offset`: metres right, up and forward as the head faces; `mask.turn`: degrees about those axes; `mask.scale`: its size (0.5 to 2); `mask.hide`: materials of that mesh not to draw (the diver's face that comes with the rebreather), by number or by a piece of the name. `mask.also`: more meshes of the diver drawn with the mask and moved the same way, as paths under `player_view` (the rebreather's tubes: `male_geo/scubaSuit/scuba_vest/scuba_breatherTubes`). `mask.color`: a colour such as `"#4E2728"` that the mask is painted in instead of the player's colour from the colour picker. The game log lists the mask's materials, numbered, once it is on. | none |
| `withoutGear` | The id of a second model shown instead of this one while the player sits on a bench or chair, lies in a bed or has no diving gear on: the same character without its gear (see "Gear and no gear"). | none |
| `posture` | `diver`: the spine and the neck point where the diver's do. `model`: they keep the model's own posture and move as the diver's move. Use `model` when the model stands straighter than the diver and its head leans forward in the game. | `diver` |
| `bones.prefix`, `bones.map` | How the rig names its bones: the prefix in front of the Mixamo names (`mixamorig:`), and names it spells its own way, for example `{ "RightHandIndex1": "R_Pointer_01" }`. | `mixamorig:` |
| `emotes.shared`, `emotes.source` | Whether the model plays the emotes of another installed model, and which one (see Emotes). | `shared` true, but no source |
| `firstPerson.hiddenBones` | Bones that are not drawn when you look through the model's eyes. | `["Head"]` |
| `firstPerson.trims` | Bones made smaller in first person, for example `{ "LeftShoulder": 0.8 }` for a shoulder pad that comes into view. | none |
| `firstPerson.offset` | Where the whole model stands against the diver's body in first person, in metres: right, up, forward. | 0, 0, 0 |
| `hands.*` | `enabled`, `fingers`, `thumbs`, `toolTargets`, `maxStretch`, `pdaPullBack`, `anchor` (three numbers), `rollTrim`, `twistShare`: the starting values for the hand solve (see Tuning). | everything on, nothing moved |
| `measured` | What the Debug measuring command wrote, kept for the next person. The game does not read it. | none |

## Gear and no gear

A model can come in two versions: one with diving gear (a mask, a tank, fins, gloves) and one without. The version with gear is shown while the player stands and has any diving gear on (anything in the head, body, gloves, feet or tank slot; chips do not count). The version without is shown while he sits on a bench or chair, lies in a bed, or has no diving gear on. There are only these two looks: which pieces of gear he has on does not change the model.

1. Make both files from **the same rig**: both need the same skeleton (the same bone names). Two separate runs through Mixamo's auto-rigger place the joints a little differently, so rig one file that holds every part and split it into the two versions afterwards.
2. Put both in the models folder, for example `player-robin_gear.glb` and `player-robin.glb`.
3. In the profile of the gear version (`player-robin_gear.profile.json`) write `"withoutGear": "player-robin"`, and pick the gear version in the Options.

The version without gear is loaded in the background when the gear version is put on, and drawn on the same skeleton, so switching costs nothing. Everybody needs both files. If the second file is missing or its skeleton differs, the gear version is shown in every state and the log says why.

## Tuning

The game works out most things from the skeleton itself, so try the model with no profile first, and change one thing at a time.

- **Size.** If the model stands much taller or smaller than the other divers, set `scale.factor`, or `scale.source` to `head` (with `eyeHeight`).
- **Posture.** If the model's head and neck lean forward in the game although it stands straight in Blender, set `"posture": "model"`: the spine and the neck then keep the model's own shape instead of taking the diver's.
- **First person.** If a collar, a hat or a shoulder pad fills your view when you look down, add the bone to `firstPerson.hiddenBones`, shrink it with `firstPerson.trims`, or move the whole model back a little with `firstPerson.offset` (a negative third number).
- **Hands.** In first person the model's hands are placed on the grips of your tool, the PDA and the Cyclops wheel. A model with short arms is stretched at the elbow and wrist up to `hands.maxStretch` (1.2 by default) and then falls short of the farthest grips. `hands.pdaPullBack` pulls the left glove toward the camera if it comes through the PDA; `hands.anchor` moves the grip against the knuckles; `hands.rollTrim` turns the palm; `hands.thumbs` set to false switches the thumbs off if they look wrong.
- **Measuring.** A Debug build of this project (built from source) has console commands that print how a model was sized, how many bones were matched and how much the arms are stretched, and that write the `measured` block into the profile. The released zip is a Release build and has none of them: edit the profile by hand and restart the game to try a value.

## Check it in the game

Put the model on and look at these. Each line is a quick look, not a test.

1. **Look down** on a floor and inside the Cyclops: the legs and feet are the model's, the head is hidden, nothing fills the view.
2. **Tools**: knife, flare, scanner, repair tool. Each one sits in the fist, looking level, up and down, and the glove does not slide around it.
3. **The PDA**: open it. The left glove does not come through the frame or the screen.
4. **The Cyclops wheel**: both hands on the rim.
5. **The Seamoth and the Prawn Suit**: seated, hands on the grips; getting in and out looks right.
6. **Ladders, doors, swimming and walking.**
7. **Another player's view**: a second player sees the model, its name in the list, and the emotes.
8. **The setting** "Show my model in first person" off gives the normal body back at once.

## Emotes

Hold **G** (Options, Controls, **Emote wheel (hold)** moves the key), move the mouse toward an emote and let go to play it. Let go in the middle of the wheel to cancel. The other players see it. While it plays, your camera moves a few metres away to look at your character (the mouse circles it, the mouse wheel moves it closer or farther).

- **Only with a model.** With the normal diver, or with a model that has no emotes, there is no wheel; a line at the bottom of the screen says why for a moment.
- **Which clips are emotes.** Any animation in the `.glb` is an emote, unless its name contains `walk`, `run`, `crawl` or `idle`. The clip's name is its id, so use plain letters, digits, dots, dashes and underscores, no blanks (`Wave_Hello`). The wheel holds up to 12 entries. A clip shorter than 1.5 seconds repeats, for 6 seconds in all; no emote plays longer than 15 seconds. Clips must use translation and rotation channels with linear or step interpolation.
- **Cancelled by** moving, losing health, pressing the key again, or getting into a vehicle, a seat, the PDA or a menu. A new emote is **refused** in a vehicle, on a seat, when dead and in a menu.
- **Shared emotes.** A model with no emote clips of its own can play the clips of **another installed model** that has the same Mixamo skeleton and does have emote clips. Put `"emotes": { "source": "<id of that model>" }` in the profile of the model that has none. The source's clips are retargeted onto your model's bones by bone name, so a raised arm is raised by the same angle even if your model rests its arms lower. A model's own clips come first on the wheel, then the shared ones it does not have. At least 15 bones must be shared, or nothing is shared (the log says so). Without a named source, a model with no clips has no emotes. `"emotes": { "shared": false }` switches sharing off. The poses were made for the source's proportions: a model with much shorter arms may stop short of its head.

Only the id of the clip travels over the network, so everybody needs the same files.

## Pitfalls

- **Scaled nodes.** An armature exported with scale 0.01 and compensating bone scales puts everything off. Apply the transforms before exporting.
- **A character that faces -Z**, or has its left side at -X, is a mirror image: its left hand follows the diver's right one. Fix it in the file.
- **A rest pose with the arms over the head** or the hands turned upside down makes the palm direction ambiguous. Export from an A or a T pose.
- **Finger chains in an unusual order.** The hands need the four knuckle bones in the order of the palm (index finger on the thumb's side, then middle, ring, little finger) and four bones in every finger. If a rig names its fingers differently, say so in `bones.map`.
- **A finger chain that hangs off the forearm** instead of the hand stays behind when the wrist turns. `docs/coop/tools/reparent_glb_bones.py` moves the root of a chain under another bone without moving it in the world, for example `python reparent_glb_bones.py in.glb out.glb Bone_019=mixamorig:LeftHand`. The skin does not change, and the original file stays as it was.
- **Short arms and low shoulders** reach less than the diver's: the arm stretches, then falls short of the farthest grips.
- **A model without a normal map** looks flat in the light; that is how it is meant to be.
- **Names**: a profile `displayName` with letters the game's font lacks is refused with a line in the log; a model file with a bad name is skipped with a warning when the game scans the folders.

## For developers

The code lives in `Nitrox.Model.Subnautica/DataStructures/GameLogic/PlayerModels` (the reader for `.glb` files, the profile, the pose-copy arithmetic, the hand and arm solve, the emote retargeting; all free of game types and tested) and `NitroxClient/GameLogic/PlayerModels` (the library that finds the files, the builder that makes a copy in the world, the pose copy, the emote wheel). The tests build their skeletons from `Nitrox.Test/Model/Subnautica/PlayerModels/RigFixtureData.cs`, so they need no model file.
