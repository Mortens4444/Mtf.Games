# Mtf.Games.Snapshot

A command line tool that runs a game of the library without a window and saves its last frame as a PNG image. It paints the frame as the WinForms window does, exactly as a terminal of true colors shows it, or (the town games) from what the game tells a host that shows the town itself. Use it to look at a change without playing up to it, to compare screen sizes, or to attach a picture to a bug report.

```
Mtf.Games.Snapshot driving --host console --size 120x30 --seed 3 --moments 90 --hold up --view inside --out driving-inside.png
```

The tool starts the game directly, without the main menu. It plays the given number of game moments with the keys given, then writes the picture of the last moment and prints the full path of the file.

## Build and run

The project is part of `Mtf.Games.slnx`. It targets `net10.0-windows`, because the WinForms host paints with GDI+.

```
dotnet build Mtf.Games.slnx
Mtf.Games.Snapshot\bin\Debug\net10.0-windows\Mtf.Games.Snapshot.exe driving
```

or without building it first:

```
dotnet run --project Mtf.Games.Snapshot -- driving --view overview --out overview.png
```

`Mtf.Games.Snapshot --help` (or no argument at all) prints the usage.

## Usage

```
Mtf.Games.Snapshot <game> [options]
```

The game comes first. Every option after it is a name and a value; an option without a value or an unknown option is an error.

| Game | Engine |
| --- | --- |
| `driving` | `DrivingGameEngine` |
| `rescue` | `RescueGameEngine` |
| `buildingsite` | `BuildingSiteGameEngine` |
| `f1` | `F1GameEngine` with the chase camera |
| `airwolf` | `AirwolfGameEngine` |
| `arkanoid` | `ArkanoidGameEngine` |
| `alienattack` | `AlienAttackGameEngine` |
| `pong` | `PongGameEngine` |
| `snake` | `SnakeGameEngine` |
| `tetromino` | `TetromonoGameEngine` |
| `circles` | `CirclesGameEngine` |

| Option | Value | Default |
| --- | --- | --- |
| `--host` | `winforms`, `console` or `scene`: how the frame is painted, see [Hosts](#hosts). | `winforms` |
| `--size` | `WxH`. For `winforms` and `scene` the pixels of the window's client area; for `console` the character cells of the terminal. | `1200x900`, or `120x30` for `console` |
| `--seed` | The number of the town (`driving`, `rescue`) or of the plot (`buildingsite`). The same number gives the same town or plot. | a random one |
| `--view` | `northup`, `headingup`, `overview` or `inside`: the view of `driving` and `rescue` (the views of the V key). | `northup` |
| `--town` | `varied` (winding streets, dead ends, crossroads of five and six arms) or `grid` (the browser version's): the layout of the town of `driving` and `rescue`. | `varied` |
| `--focus` | `ring`, `star` (the crossroads of six equal roads), `deadend`, `lights` or `zebra`: the `driving` game's car starts standing on a lane 25 m before it; `hill`: on the hill road, a little before its first hairpin bend; `link`: on the link road 60 m before the motorway's ramps; `motorway`: standing at the start of the acceleration lane; `tram` and `railway`: on the street before the first crossing of the tram line or the railway. | the start by the market |
| `--moments` | The number of game moments to run. The picture is the last one. | `60` |
| `--hold` | Keys held down in every moment, separated by commas. | none |
| `--press` | Keys held down in the first moment only, separated by commas. | none |
| `--background` | The color of the empty terminal (`console` only): `black`, `white`, another .NET color name, or `#rrggbb`. | `black` |
| `--out` | The PNG file. A relative path is relative to the current folder. | `<game>-<host>.png` |
| `--record` | With `--host scene`: a JSON file of the scenery and of every moment of the run, `{"scenery":{...},"moments":[...]}` as `TownSceneJson` writes them. The page of `Driving.Maui.Game` plays it back (`index.html?replay=<file>`). | none |

### Keys

The keys of `--hold` and `--press` are the buttons the games read. Case does not matter.

| Key | Game button | Used by |
| --- | --- | --- |
| `up`, `down`, `left`, `right` | the direction buttons | every game |
| `space` | the center button | action, fire, work (in the hosts it pauses the games that have no action for it; the tool runs no game loop, so nothing pauses) |
| `enter` | the secondary button (`ISecondaryButtonStates`) | Airwolf bombs, F1 camera, the next unit or machine, back onto the road in Driving |
| `escape` | the back button | in the hosts it ends the game or opens the menu; the tool runs no game loop, so only a game that reads it itself reacts |
| a letter or a digit | a key of `IKeyButtonStates` | `q`/`e` indicators and `v` view in Driving; `1`–`3`, `t` and `v` in Rescue; `1`–`4`, `p` and `r` on the building site |

A key in `--press` is down in the first moment and up in the second. A game sees a press in the moment the key goes down, so `--press v` steps the view once and `--press 2` picks the police car.

## Time

A game moment is one call of `GameMoment`, the same as one frame of the hosts.

* Driving and Rescue run two simulation steps of 1/60 s in a moment, so a moment is 1/30 s of game time and `--moments 900` is half a minute. In the hosts these two games add steps when the computer is slow, to keep the real time; the tool turns that off (`RealTime = false`), so a run with a seed always gives the same picture.
* The other games count in moments as they do in the hosts: the start lights of F1, a level of Airwolf and the moves of Tetromino are so many moments long.

When the game ends before the last moment (lost or won), the run stops there and the picture is that moment. The "Game over!" or "You won!" text of the game loop is not drawn, because the tool does not run the loop.

## Hosts

### `winforms`

The frame is painted by `WinFormsGameContext`, as the window of the WinForms samples paints it: the same fonts (the text grows with the height of the window), the same filled polygons, the same vehicle sprite sheets of F1 and Airwolf when they are installed (in a `sprites` folder next to the tool, or in `%LOCALAPPDATA%\Mtf.Games\sprites`). The form is created but never shown.

The context of the tool (`QuietWinFormsContext`) plays no sound and keeps no settings: a run neither beeps nor reads or changes the view the player saved in `%LOCALAPPDATA%\Mtf.Games\settings.json`. The view of a picture comes from `--view`.

### `console`

The frame is drawn into `ConsolePixels`, the same class that `ConsoleGameContext` writes to the terminal. A `--size` of `120x30` cells is a screen of 120 x 60 pixels: every cell shows two square pixels with the upper half block character, and a text takes one cell for every character. The image paints a cell 8 x 16 pixels, the two pixels of a block as two squares, and the characters of a text in Consolas 12 px in their color.

So the picture is the terminal's, cell for cell. Only the font rendering differs: a real terminal may leave thin seams between the blocks, and it draws the texts in its own font. The tool is the quickest way to see how a game looks on a small terminal, and why: try the same run with `--size 120x30` and with `--size 300x90`.

`ConsoleGameContext` follows the window up to 400 x 120 cells; the tool takes any size.

### `scene`

For `driving` and `rescue` only. The context (`SceneSnapshotContext`) is the WinForms one with `ISceneContext`: a host that shows the town itself. The game then draws no town; it hands over the scenery (`TownScenery`) and in every moment what moves (`TownMoment`), and the context paints just these, as plainly as it can: from above, the ground by its triangles, the buildings as their roofs with the line of their ridge, the trees as discs, the vehicles as boxes with their windscreen and the lamps the moment tells (brake, indicators, flashed headlamps, blue lights), a white edge round the one the player drives, the signs and the traffic lights as dots with a stroke the way they face, a white dot on a building with a name. The status lines and the small map over it are the game's own, as in any host.

The picture is what a host of three dimensions has to work with: a thing missing from it is missing from the scenery or the moment. Compare it with the `winforms` picture of the same run. The camera is over the vehicle the player drives, the north up; with `--view headingup` and `--view inside` the heading is up, with `--view overview` it is higher.

## Examples

The picture of a driving game after three seconds of gas, from above and from the driver's seat:

```
Mtf.Games.Snapshot driving --seed 3 --moments 90 --hold up --out driving-above.png
Mtf.Games.Snapshot driving --seed 3 --moments 90 --hold up --view inside --out driving-inside.png
```

The crossroads of six equal roads and the roundabout of the varied town, from above, a dead end from the driver's seat, the hairpin bends of the hill road; the classic grid town:

```
Mtf.Games.Snapshot driving --seed 2 --focus star --view overview --out star.png
Mtf.Games.Snapshot driving --seed 2 --focus ring --view overview --out ring.png
Mtf.Games.Snapshot driving --seed 2 --focus deadend --view inside --out dead-end.png
Mtf.Games.Snapshot driving --seed 2 --focus hill --view overview --out hill.png
Mtf.Games.Snapshot driving --seed 3 --town grid --out grid.png
```

The same on the default terminal and on a large one with a small font:

```
Mtf.Games.Snapshot driving --host console --size 120x30 --seed 3 --moments 90 --hold up --out small.png
Mtf.Games.Snapshot driving --host console --size 300x90 --seed 3 --moments 90 --hold up --out large.png
```

The crossroads of six roads as the game draws it, and as a host that shows the town itself is told it:

```
Mtf.Games.Snapshot driving --seed 2 --focus star --view overview --moments 30 --out star-drawn.png
Mtf.Games.Snapshot driving --host scene --seed 2 --focus star --view overview --moments 30 --out star-told.png
```

Eight seconds of driving recorded for the 3D page of the MAUI host:

```
Mtf.Games.Snapshot driving --host scene --seed 2 --moments 240 --hold up --out drive.png --record drive.json
```

The police car of the rescue game after twenty seconds on the road (`--press 2` takes it), in the varied town and on the classic grid:

```
Mtf.Games.Snapshot rescue --seed 3 --moments 600 --hold up --press 2
Mtf.Games.Snapshot rescue --seed 3 --town grid --moments 600 --hold up --press 2 --out rescue-grid.png
```

A game that draws on white in its terminal program (Alien Attack, Arkanoid, Tetromino), with the ball launched:

```
Mtf.Games.Snapshot arkanoid --host console --size 100x40 --background white --press space
```

F1 after the start lights, at full throttle:

```
Mtf.Games.Snapshot f1 --moments 150 --hold up
```

Several window sizes in PowerShell:

```powershell
foreach ($size in '800x600', '1200x900', '1920x1080') {
    .\Mtf.Games.Snapshot.exe rescue --seed 1 --size $size --moments 300 --hold up --out "rescue-$size.png"
}
```

## Exit codes

| Code | Meaning |
| --- | --- |
| `0` | The picture is written; its full path is on the standard output. |
| `2` | A wrong argument: an unknown game, option, host, key, view or color, a size or number that cannot be read, the `scene` host for a game without a town, or `--record` without it. The reason and the usage are on the standard error. |

## What it does not do

* It runs the plain engines. The terminal programs of some older games have small changes of their own (`ConsoleF1GameEngine` draws the road on every pixel row, `ConsoleAirwolfGameEngine` has a four pixel status line, the Tetromino program fits its grid to the terminal, and Alien Attack, Arkanoid and Tetromino draw on white): a console picture of these games is close to their terminal programs, not the same.
* It shows no menu: `MenuGameEngine` is not used.
* It makes no sound and keeps no settings (see [Hosts](#hosts)).
* It writes one picture of the last moment; for a series, run it again with more moments.

## Adding a game

Add a case to `Create` in `Program.cs` with the name of the game and its engine, and the name to the `Usage` text and to the tables above. A game that has a seed or views takes them in the same `switch`.

## Files

| File | What it is |
| --- | --- |
| `Program.cs` | The arguments, the games, the run of the moments and the saving of the image. |
| `ScriptedButtons.cs` | The buttons of a moment from the key names (`IButtonStates`, `ISecondaryButtonStates`, `IKeyButtonStates`). |
| `ConsoleSnapshotContext.cs` | A terminal that is not there: `ConsolePixels` and the painting of its cells into an image. |
| `QuietWinFormsContext.cs` | `WinFormsGameContext` without sound and settings. |
| `SceneSnapshotContext.cs` | The same with `ISceneContext`: the town painted from above from its scenery and its moment. |
| `..\Mtf.Games.Console\ConsolePixels.cs` | The half block picture of the terminal, shared with `ConsoleGameContext`. |
