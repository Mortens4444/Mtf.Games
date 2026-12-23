# Driving.Maui.Game

The town games, driving (`DrivingGameEngine`) and rescue (`RescueGameEngine`), in a .NET MAUI app, with their town in
three dimensions. The app opens with the choice of the two; a game runs exactly as in the WinForms and the terminal
hosts, on a thread of its own, and its Exit leads back to the choice. The town is shown by a web page in a
`HybridWebView` with three.js; the player's car in the driving game is a glTF model.

It is a probe: it shows that the engine needs no change for such a host, how the town looks with real 3D, and what it
costs. It is not in `Mtf.Games.slnx`, because it needs the MAUI workloads.

## Build and run

```
dotnet build Driving.Maui.Game -f net11.0-windows10.0.19041.0
Driving.Maui.Game\bin\Debug\net11.0-windows10.0.19041.0\win-x64\Driving.Maui.Game.exe

dotnet build Driving.Maui.Game -f net11.0-android -p:EmbedAssembliesIntoApk=true
adb install -r Driving.Maui.Game\bin\Debug\net11.0-android\com.mortens.mtf.driving-Signed.apk
```

A Debug build for Android keeps its assemblies out of the package (fast deployment): installed by hand without
`EmbedAssembliesIntoApk=true`, it stops at once ("Failed to load System.Private.CoreLib.dll"). `dotnet build -t:Run`
deploys them itself.

## How it works

```
 game thread                                    UI thread                     web page (wwwroot)
 MenuGameEngine / DrivingGameEngine
   ShowScenery(TownScenery) -> TownSceneJson ---------------------------> town.js: ground, houses, trees, signs
   ShowMoment(TownMoment)   -> TownSceneJson --+                          town.js: vehicles, lamps, people, camera
   Draw(...) status lines, map, menu ----------+-> frame -> SendRawMessage -> hud.js: shapes over the town
                                                                          host.js: size, keys, touch buttons
   GetButtonStates() <- pressed keys <---------- RawMessageReceived <----- "size:w,h", "down:Up", "up:Up"
```

* `MauiGameContext` is the game context: `IGameContext`, `ISceneContext` (the town), `IPolygonCanvas`,
  `ITextMeasureContext` (the page paints the texts in a monospaced font, so their size is known in C#), `IGameSettings`
  (`settings.json` in the app's data folder) and, on Windows, the sound of the other hosts (`IVehicleSoundContext`,
  `ISoundVolumeContext`; `Platforms/Windows/MauiGameContext.Windows.cs`). On Android the game is silent.
* The game thread fills a frame and hands it over at `Update`; the UI thread sends only the newest one, so a slow page
  drops frames instead of falling behind. The scenery goes once, and again when the page is loaded again ("ready").
* `wwwroot/town.js` builds the town from the scenery once: one mesh for every kind of ground, all the houses (walls,
  windows, hipped or flat roofs) in one mesh, the trees as two instanced meshes, the signs from a canvas drawn once.
  Every vehicle is a few meshes (a body by its kind and model, the same profiles as the driver's seat view of the
  games), with its lamps apart so they can light: brake lamps, indicators, flashed headlamps, blue lights. The player's
  car is `models/car.glb`, scaled to its length.
* What stands still is cut into tiles of 120 m. A tile is three meshes: its ground (every kind of it, cut exactly at the
  tile's edges and painted kind over kind without the depth test, as it lies under everything), its solid things
  (houses, trees, poles, signal boxes, shelters, rails, barrier posts) and its signs; nothing is drawn beyond 420 m,
  where the haze ends. So a frame draws only the tiles in sight.
* The camera follows the view the player chooses with V: the driver's seat, behind the car (heading up), from above
  with the north up, and higher for the overview. From the driver's seat the vehicle's body gives way to its cabin: the
  bonnet in its paint (a van, a fire engine, an ambulance have none), the dashboard, the steering wheel turned as the
  wheels are, the speedometer with its needle, the tell-tales of the indicators and of the blue lights, the pillars and
  the top of the windscreen. When the driver looks aside (A, D) the camera turns, the cabin stays.
* The rails of the driving game: the tram's bed, the ballast and the rails on the ground, the trams (three cars, a
  pantograph on the middle one) and the trains, the level crossings with their lamps (the red ones blinking in turns,
  the white one) and their half barriers, the signs of the motorway and of the rails.
* The rescue game: its units with their blue lights, the names of the stations over their roofs, the fires, the
  ladder, the water, the people.
* `wwwroot/hud.js` paints what the game draws on its canvas (the status lines, the banners, the small map, the menu)
  over the town; a frame without a town (the menu, the end of a game) is painted on white, as in the WinForms host.
* Keys: the arrows, Space, Enter, Escape, the letters and the digits, as in the other hosts. On a touch screen the
  page shows buttons for them, those of the game that runs (the driving game: Q, E and pause; the rescue game: 1, 2,
  3, T and WORK), tells the app so, and the game puts its small map at the top right (`MapAtTop`), where no button
  is. A key pressed and let go between two moments of the game still counts once. F2 shows the frames a second, the
  draws and the triangles of a frame.

## Trying the page without the app

The snapshot tool records a run as the page gets it, and the page plays it back from any web server:

```
Mtf.Games.Snapshot driving --host scene --seed 2 --moments 240 --hold up --out drive.png --record drive.json
copy drive.json Driving.Maui.Game\Resources\Raw\wwwroot\
python -m http.server 8765 --directory Driving.Maui.Game\Resources\Raw\wwwroot
http://127.0.0.1:8765/index.html?replay=drive.json                       (plays it at 30 moments a second)
http://127.0.0.1:8765/index.html?replay=drive.json&frame=239&view=Inside (one moment, another view)
```

(Module scripts are not loaded from `file://`: it needs a server.) In this mode the page writes the draws and the
triangles of the frame into its title, so a headless browser can read them (`--dump-dom`).

## What it costs (measured)

The draws and the triangles of a frame as three.js counts its main pass, in the varied town with traffic:

| View | Before the tiles | With the tiles |
| --- | --- | --- |
| driver's seat | 84 draws, 222 000 triangles | 16 draws, 7 000 triangles |
| behind the car | 85 draws, 223 000 + the car's model | 16 draws, 6 500 + the car's model |
| from above, north up | 16 draws, 217 000 + the model | 14 draws, 6 000 + the model |
| overview | 23 draws, 218 000 + the model | 19 draws, 14 000 + the model |
| rescue, from above (Android emulator) | | 22 to 26 draws, 20 000 |

* The car's model is 150 000 triangles. On a desktop the sun's shadows draw the solid things once more, and the
  counts leave that pass out; the page turns the shadows off on phones.
* Counted in headless Chrome and in the Android emulator. The frames a second were not measured on a real graphics
  card or a phone: the emulator renders in software, at about 1 frame a second with the town alone, and more slowly
  with the car's model (its touches then time out: the buttons of the driving game did not answer there, those of the
  rescue game did). F2 shows them in the app.

## Known limits

* The player's car model has 150 000 triangles, now the most of a frame by far: decimate it for phones
  (`decimate_glb.py` of Mtf.ImageTo3D, to some 30 000).
* Every vehicle is 5 to 7 draws; with heavy traffic on a phone they should be instanced by kind.
* From the driver's seat there are no mirrors (the 2D driver's seat view has them).
* No sound on Android.
* On Windows the app could not be played by a test: WebView2 has no window of its own to send keys to. The choice of
  the games and the menus were checked there, the games themselves in the Android emulator and in Chrome.

## Files

| File | What it is |
| --- | --- |
| `App.cs`, `MauiProgram.cs` | The app and its window: the choice of the games, then the page of the one chosen. |
| `StartPage.cs` | The choice of the two games. |
| `GamePage.cs` | The page of a game with the web view: its menu, its settings, the game loop started when the page is ready. |
| `MauiGameContext.cs` | The game context: the frames to the page, the keys from it, texts, settings. |
| `MauiButtonStates.cs` | The buttons of a moment by the key names of the page. |
| `Platforms/Windows/MauiGameContext.Windows.cs` | The sound on Windows. |
| `Resources/Raw/wwwroot/index.html`, `host.js` | The page: its canvases, the bridge to the app, the keys and the touch buttons, the replay. |
| `Resources/Raw/wwwroot/town.js` | The town in three dimensions. |
| `Resources/Raw/wwwroot/hud.js` | The shapes the game draws over it. |
| `Resources/Raw/wwwroot/three/` | three.js 0.160.0 (MIT), see `three/SOURCE.md`. |
| `Resources/Raw/wwwroot/models/car.glb` | The player's car, made by Mtf.ImageTo3D. |
