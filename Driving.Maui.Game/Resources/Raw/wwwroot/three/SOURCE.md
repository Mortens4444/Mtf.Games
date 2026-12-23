# three.js 0.160.0 and the car model: where they come from

## three.js

- **Source:** the npm package `three@0.160.0` (https://github.com/mrdoob/three.js), copied from Mtf.ImageTo3D's
  `third_party/three` (which took it from the jsDelivr mirror of the same package). The hashes below are the same as
  there.
- **Licence:** MIT. The `LICENSE` file of the package lies beside the files, as the licence asks.
- **Why it is here:** the page of the MAUI host loads nothing from the internet; the web view serves these files from
  the app.

| File | sha256 |
| --- | --- |
| `build/three.module.js` | `76dea8151bc9352aef3528b4262e249b2604f62543828328db978d060d61a495` |
| `jsm/loaders/GLTFLoader.js` | `d073b438e6a07e1359741dd5d6c76c953420cc0d4fd84eb1bdde94315540e6a3` |
| `jsm/utils/BufferGeometryUtils.js` | `9be041e96308775d00e2695cc607645b9a9b64fd7c0e759dd8f7c00a8d92becb` |

## The car (`../models/car.glb`)

Made by Mtf.ImageTo3D from a picture (`Drafts/car/GeneratedOutput/car/car_textured.glb`): 150 007 triangles, one
JPEG texture, about 5 MB. It is the player's car of the probe; the other vehicles are built by `town.js`.
