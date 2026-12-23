// The town of the Mtf.Games town games in three dimensions: what stands still comes once (the scenery), what moves in
// every moment (see TownSceneJson in Mtf.Games). The map is in metres, x to the east and z to the south; here y is up.
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';

const GROUND = {
  Pavement: '#b9b5ab', Kerb: '#8f8b84', Road: '#4b4e53', Median: '#7d8a6a', Marking: '#f2f2ee', Island: '#5f8f3d',
  TramBed: '#7c776d', Ballast: '#8b8478', Rail: '#a7adb4'
};

// The order the kinds of ground are painted in, one over the other: the beds of the rails under the roads, the rails
// over them, the paint over everything but the island. A kind not named here comes after them in the scenery's order.
const GROUND_ORDER = ['TramBed', 'Ballast', 'Pavement', 'Kerb', 'Road', 'Median', 'Rail', 'Marking', 'Island'];
const GRASS = '#6d9a4a';
const HAZE = '#c9dbe6';
const STOREY = 3.2;
const ROOF_RISE = 3.6;
const GLASS = '#2f4252';
const UP = new THREE.Vector3(0, 1, 0);

// The flags of a vehicle and of a figure.
const BRAKING = 1, REVERSING = 2, HAZARD = 4, FLASH = 8, SIREN = 16, DRIVEN = 32;
const WAVING = 1, LYING = 2;

// The top line of a car's body from the nose to the tail (parts of its half length, heights), and how much narrower
// its cabin is: the same as the driver's seat view of the games draws.
const PROFILES = {
  Sedan: [[[1, 0.72], [0.4, 0.88], [0.08, 1.42], [-0.4, 1.44], [-0.62, 0.95], [-1, 0.9]], 0.22],
  Hatchback: [[[1, 0.72], [0.32, 0.88], [0.02, 1.45], [-0.62, 1.43], [-0.92, 1], [-1, 0.95]], 0.22],
  Estate: [[[1, 0.72], [0.38, 0.88], [0.08, 1.45], [-0.78, 1.45], [-0.94, 1.05], [-1, 1]], 0.2],
  Suv: [[[1, 0.9], [0.42, 1.05], [0.12, 1.7], [-0.8, 1.72], [-0.95, 1.25], [-1, 1.15]], 0.15],
  Pickup: [[[1, 0.95], [0.45, 1.1], [0.2, 1.75], [-0.2, 1.77], [-0.3, 1.15], [-1, 1.15]], 0.15],
  Coupe: [[[1, 0.62], [0.3, 0.8], [0, 1.25], [-0.35, 1.27], [-0.7, 0.88], [-1, 0.85]], 0.25],
  Van: [[[1, 0.95], [0.82, 1.1], [0.58, 1.95], [-0.97, 1.98], [-0.99, 1.9], [-1, 1.85]], 0.08]
};
PROFILES.Taxi = PROFILES.Sedan;

const V = (x, y, z) => new THREE.Vector3(x, y, z);

// '#rrggbb' or '#aarrggbb'.
function colourOf(hex) {
  return hex.length === 9
    ? { colour: new THREE.Color('#' + hex.slice(3)), alpha: parseInt(hex.slice(1, 3), 16) / 255 }
    : { colour: new THREE.Color(hex), alpha: 1 };
}

// The normal of a polygon by Newell's way.
function normalOf(points) {
  const n = V(0, 0, 0);
  for (let k = 0; k < points.length; k++) {
    const a = points[k], b = points[(k + 1) % points.length];
    n.x += (a.y - b.y) * (a.z + b.z);
    n.y += (a.z - b.z) * (a.x + b.x);
    n.z += (a.x - b.x) * (a.y + b.y);
  }
  return n;
}

// Many small pieces of one colour each, merged into one mesh: one draw for all of them.
class Pieces {
  constructor() { this.list = []; }

  add(geometry, colour, matrix) {
    let g = geometry.index ? geometry.toNonIndexed() : geometry;
    if (matrix) g.applyMatrix4(matrix);
    if (g.attributes.uv) g.deleteAttribute('uv');
    if (!g.attributes.normal) g.computeVertexNormals();
    const c = colour instanceof THREE.Color ? colour : new THREE.Color(colour);
    const n = g.attributes.position.count, data = new Float32Array(n * 3);
    for (let i = 0; i < n; i++) { data[3 * i] = c.r; data[3 * i + 1] = c.g; data[3 * i + 2] = c.b; }
    g.setAttribute('color', new THREE.BufferAttribute(data, 3));
    this.list.push(g);
  }

  // A flat polygon, a fan of triangles from its first corner, its face turned toward a way.
  polygon(points, colour, toward) {
    const flip = toward && normalOf(points).dot(toward) < 0;
    const data = [];
    for (let k = 1; k + 1 < points.length; k++) {
      for (const p of flip ? [points[0], points[k + 1], points[k]] : [points[0], points[k], points[k + 1]]) data.push(p.x, p.y, p.z);
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(data, 3));
    g.computeVertexNormals();
    this.add(g, colour);
  }

  // A box between two corners of a frame: x along, y up, z across.
  box(x0, x1, y0, y1, z0, z1, colour) {
    this.add(new THREE.BoxGeometry(x1 - x0, y1 - y0, z1 - z0).translate((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), colour);
  }

  geometry() {
    if (this.list.length === 0) return null;
    const merged = mergeGeometries(this.list);
    for (const g of this.list) g.dispose();
    this.list = [];
    return merged;
  }

  mesh(material) {
    const g = this.geometry();
    return g ? new THREE.Mesh(g, material) : null;
  }
}

// The turn about y that puts a thing made along +x the way of a heading on the map.
const turnOf = (hx, hz) => -Math.atan2(hz, hx);

// The side of a tile of the town, in metres.
const TILE = 120;

// A polygon of the map ([x, z] corners) cut to a box.
function clip(polygon, x0, z0, x1, z1) {
  let out = polygon;
  for (const [axis, limit, above] of [[0, x0, true], [0, x1, false], [1, z0, true], [1, z1, false]]) {
    const input = out;
    out = [];
    for (let k = 0; k < input.length; k++) {
      const a = input[k], b = input[(k + 1) % input.length];
      const inA = above ? a[axis] >= limit : a[axis] <= limit, inB = above ? b[axis] >= limit : b[axis] <= limit;
      if (inA) out.push(a);
      if (inA !== inB) {
        const t = (limit - a[axis]) / (b[axis] - a[axis]);
        out.push([a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]);
      }
    }
    if (out.length < 3) return out;
  }
  return out;
}

// ---- The signs: drawn once on a canvas, one cell for every kind (and every number of a limit).
const CELL = 128;
function signShape(ctx, kind, s) {
  const c = s / 2;
  ctx.beginPath();
  switch (kind) {
    case 'Stop':
      for (let k = 0; k < 8; k++) {
        const a = Math.PI / 8 + k * Math.PI / 4;
        ctx.lineTo(c + Math.cos(a) * c * 0.95, c + Math.sin(a) * c * 0.95);
      }
      break;
    case 'GiveWay':
      ctx.moveTo(c * 0.08, c * 0.3); ctx.lineTo(s - c * 0.08, c * 0.3); ctx.lineTo(c, s - c * 0.12);
      break;
    case 'EqualCrossroads': case 'Bends': case 'RailwayWarning': case 'TramWarning':
      ctx.moveTo(c, c * 0.12); ctx.lineTo(s - c * 0.08, s - c * 0.3); ctx.lineTo(c * 0.08, s - c * 0.3);
      break;
    case 'LevelCrossing':
      // The St Andrew's cross: two crossed bars.
      for (const turn of [Math.PI / 4, -Math.PI / 4]) {
        const ux = Math.cos(turn) * c * 0.95, uy = Math.sin(turn) * c * 0.95, vx = -Math.sin(turn) * s * 0.09, vy = Math.cos(turn) * s * 0.09;
        ctx.moveTo(c - ux - vx, c - uy - vy); ctx.lineTo(c + ux - vx, c + uy - vy); ctx.lineTo(c + ux + vx, c + uy + vy); ctx.lineTo(c - ux + vx, c - uy + vy); ctx.closePath();
      }
      break;
    case 'PriorityRoad':
      ctx.moveTo(c, c * 0.05); ctx.lineTo(s - c * 0.05, c); ctx.lineTo(c, s - c * 0.05); ctx.lineTo(c * 0.05, c);
      break;
    case 'NoLeftTurn': case 'SpeedLimit': case 'NoEntry':
      ctx.arc(c, c, c * 0.94, 0, Math.PI * 2);
      break;
    case 'TownBegins': case 'TownEnds':
      ctx.rect(s * 0.04, s * 0.22, s * 0.92, s * 0.56);
      break;
    default:
      ctx.rect(s * 0.1, s * 0.1, s * 0.8, s * 0.8);
  }
  ctx.closePath();
}

function drawSign(ctx, kind, s, text) {
  const c = s / 2, red = '#c62828', blue = '#1f5fb0';
  const fill = (colour) => { ctx.fillStyle = colour; ctx.fill(); };
  const word = (t, size, colour, y = c) => {
    ctx.fillStyle = colour; ctx.font = `bold ${size}px Arial, sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ctx.fillText(t, c, y);
  };
  signShape(ctx, kind, s);
  switch (kind) {
    case 'Stop': fill(red); ctx.lineWidth = 5; ctx.strokeStyle = '#fff'; ctx.stroke(); word('STOP', s * 0.26, '#fff'); break;
    case 'GiveWay': fill(red); ctx.save(); ctx.translate(c, c * 1.05); ctx.scale(0.62, 0.62); ctx.translate(-c, -c * 1.05); signShape(ctx, kind, s); fill('#fff'); ctx.restore(); break;
    case 'EqualCrossroads': case 'Bends': case 'RailwayWarning': case 'TramWarning':
      fill(red); ctx.save(); ctx.translate(c, c * 1.15); ctx.scale(0.62, 0.62); ctx.translate(-c, -c * 1.15); signShape(ctx, kind, s); fill('#fff'); ctx.restore();
      ctx.strokeStyle = '#111'; ctx.fillStyle = '#111'; ctx.lineWidth = 6; ctx.beginPath();
      if (kind === 'Bends') { ctx.moveTo(c - 8, s * 0.78); ctx.lineTo(c + 9, s * 0.64); ctx.lineTo(c - 9, s * 0.52); ctx.lineTo(c + 6, s * 0.4); }
      else if (kind === 'RailwayWarning') {
        // A fence: three posts and two rails.
        for (const x of [c - 16, c, c + 16]) { ctx.moveTo(x, s * 0.46); ctx.lineTo(x, s * 0.76); }
        ctx.moveTo(c - 20, s * 0.54); ctx.lineTo(c + 20, s * 0.54); ctx.moveTo(c - 20, s * 0.66); ctx.lineTo(c + 20, s * 0.66);
      } else if (kind === 'TramWarning') {
        // A tram: its body, its windows, its pantograph.
        ctx.fillRect(c - 20, s * 0.5, 40, 22); ctx.fillStyle = '#fff'; ctx.fillRect(c - 15, s * 0.53, 9, 7); ctx.fillRect(c - 3, s * 0.53, 9, 7); ctx.fillRect(c + 9, s * 0.53, 6, 7);
        ctx.moveTo(c - 6, s * 0.5); ctx.lineTo(c + 4, s * 0.4); ctx.lineTo(c - 2, s * 0.36);
      }
      else { ctx.moveTo(c - 14, s * 0.48); ctx.lineTo(c + 14, s * 0.74); ctx.moveTo(c + 14, s * 0.48); ctx.lineTo(c - 14, s * 0.74); }
      ctx.stroke();
      break;
    case 'LevelCrossing': fill('#ffffff'); ctx.lineWidth = 4; ctx.strokeStyle = red; ctx.stroke(); break;
    case 'Motorway': case 'MotorwayEnds':
      fill(blue);
      // The motorway's sign: a bridge over two carriageways.
      ctx.fillStyle = '#fff'; ctx.fillRect(s * 0.24, s * 0.32, s * 0.52, 9); ctx.fillRect(s * 0.3, s * 0.32, 9, s * 0.42); ctx.fillRect(s * 0.7 - 9, s * 0.32, 9, s * 0.42);
      ctx.fillRect(c - 4, s * 0.48, 8, s * 0.26);
      if (kind === 'MotorwayEnds') { ctx.strokeStyle = red; ctx.lineWidth = 9; ctx.beginPath(); ctx.moveTo(s * 0.12, s * 0.86); ctx.lineTo(s * 0.88, s * 0.14); ctx.stroke(); }
      break;
    case 'PriorityRoad': fill('#fff'); ctx.save(); ctx.translate(c, c); ctx.scale(0.66, 0.66); ctx.translate(-c, -c); signShape(ctx, kind, s); fill('#f2c230'); ctx.restore(); break;
    case 'NoLeftTurn':
      fill(red); ctx.beginPath(); ctx.arc(c, c, c * 0.72, 0, Math.PI * 2); fill('#fff');
      ctx.strokeStyle = '#111'; ctx.lineWidth = 8; ctx.beginPath(); ctx.moveTo(c + 6, s * 0.8); ctx.lineTo(c + 6, c); ctx.lineTo(c - 18, c); ctx.stroke();
      ctx.beginPath(); ctx.moveTo(c - 30, c); ctx.lineTo(c - 16, c - 12); ctx.lineTo(c - 16, c + 12); ctx.closePath(); ctx.fillStyle = '#111'; ctx.fill();
      ctx.strokeStyle = red; ctx.lineWidth = 9; ctx.beginPath(); ctx.moveTo(c - c * 0.5, c - c * 0.5); ctx.lineTo(c + c * 0.5, c + c * 0.5); ctx.stroke();
      break;
    case 'SpeedLimit':
      fill(red); ctx.beginPath(); ctx.arc(c, c, c * 0.74, 0, Math.PI * 2); fill('#fff'); word(text || '', s * (text.length > 2 ? 0.34 : 0.42), '#111', c + 3);
      break;
    case 'NoEntry': fill(red); ctx.fillStyle = '#fff'; ctx.fillRect(s * 0.2, c - s * 0.09, s * 0.6, s * 0.18); break;
    case 'DeadEnd':
      fill(blue); ctx.fillStyle = '#fff'; ctx.fillRect(c - 9, s * 0.38, 18, s * 0.42); ctx.fillStyle = red; ctx.fillRect(s * 0.25, s * 0.22, s * 0.5, 18);
      break;
    case 'OneWay':
      fill(blue); ctx.fillStyle = '#fff'; ctx.fillRect(c - 9, s * 0.38, 18, s * 0.42);
      ctx.beginPath(); ctx.moveTo(c, s * 0.16); ctx.lineTo(c + 26, s * 0.42); ctx.lineTo(c - 26, s * 0.42); ctx.closePath(); ctx.fill();
      break;
    case 'BusStop': fill(blue); word('BUS', s * 0.3, '#fff'); break;
    case 'TownBegins': case 'TownEnds':
      fill('#fff'); ctx.lineWidth = 6; ctx.strokeStyle = '#111'; ctx.stroke(); word('TOWN', s * 0.24, '#111');
      if (kind === 'TownEnds') { ctx.strokeStyle = red; ctx.lineWidth = 9; ctx.beginPath(); ctx.moveTo(s * 0.1, s * 0.74); ctx.lineTo(s * 0.9, s * 0.26); ctx.stroke(); }
      break;
    default: fill('#888');
  }
}

export class TownRenderer {
  constructor(canvas, { shadows = true } = {}) {
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    this.renderer.shadowMap.enabled = shadows;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color('#9fc4e0');
    this.scene.fog = new THREE.Fog(HAZE, 110, 380);
    // (nothing beyond the haze is drawn: the tiles there are left out)
    this.camera = new THREE.PerspectiveCamera(60, 1, 0.25, 420);
    this.scene.add(new THREE.HemisphereLight('#dcebf5', '#55663a', 1.25));
    this.sun = new THREE.DirectionalLight('#fff6e6', 2.1);
    this.sun.castShadow = shadows;
    this.sun.shadow.mapSize.set(2048, 2048);
    Object.assign(this.sun.shadow.camera, { left: -90, right: 90, top: 90, bottom: -90, near: 10, far: 400 });
    this.sun.shadow.bias = -0.0006;
    this.scene.add(this.sun, this.sun.target);
    this.static = new THREE.Group();
    this.scene.add(this.static);
    this.moving = new THREE.Group();
    this.scene.add(this.moving);
    this.vehicles = new Map();
    this.templates = new Map();
    this.paints = new Map();
    this.materials = {
      fixed: new THREE.MeshLambertMaterial({ vertexColors: true }),
      rearOff: new THREE.MeshBasicMaterial({ color: '#6e1411' }),
      rearOn: new THREE.MeshBasicMaterial({ color: '#ff3a2a' }),
      reversing: new THREE.MeshBasicMaterial({ color: '#ffffff' }),
      front: new THREE.MeshBasicMaterial({ color: '#fff3c8' }),
      flash: new THREE.MeshBasicMaterial({ color: '#ffffff' }),
      amber: new THREE.MeshBasicMaterial({ color: '#ffa020' }),
      blueOn: new THREE.MeshBasicMaterial({ color: '#4aa3ff' }),
      blueOff: new THREE.MeshBasicMaterial({ color: '#1b3f73' })
    };
    this.car = null;
    this.carTurn = 0;
    this.carVersion = 0;
    this.chase = null;
    this.time = 0;
    this.moment = null;
    this.buildings = [];
  }

  /** A model of the car the player drives (glTF), and how many quarter turns put its nose along its length to the front. */
  async loadCar(url, quarterTurns = 0) {
    const gltf = await new GLTFLoader().loadAsync(url);
    const model = gltf.scene;
    model.traverse(node => {
      if (node.isMesh) {
        node.castShadow = true;
        for (const material of [node.material].flat()) {
          if ('metalness' in material) { material.metalness = Math.min(material.metalness, 0.2); material.roughness = Math.max(material.roughness, 0.55); }
        }
      }
    });
    // Its longest side along x, its middle over the origin, its wheels on the ground, one metre long.
    const box = new THREE.Box3().setFromObject(model), size = box.getSize(V(0, 0, 0)), middle = box.getCenter(V(0, 0, 0));
    const holder = new THREE.Group();
    model.position.set(-middle.x, -box.min.y, -middle.z);
    holder.add(model);
    const inner = new THREE.Group();
    inner.add(holder);
    holder.rotation.y = (size.z > size.x ? Math.PI / 2 : 0) + quarterTurns * Math.PI / 2;
    const length = Math.max(size.x, size.z);
    inner.scale.setScalar(1 / length);
    this.car = inner;
    this.carTriangles = 0;
    model.traverse(node => { if (node.isMesh) this.carTriangles += (node.geometry.index ? node.geometry.index.count : node.geometry.attributes.position.count) / 3; });
    this.carVersion++;
  }

  resize(width, height) {
    this.renderer.setSize(width, height, false);
    this.camera.aspect = width / Math.max(1, height);
    this.camera.updateProjectionMatrix();
  }

  // ---- What stands still, cut into square tiles of TILE metres. A tile is three meshes: its ground, its solid things
  // (houses, trees, poles, shelters, rails) and its signs; a frame draws only the tiles in sight and nearer than the
  // haze. The ground is cut exactly at the edges of the tiles and painted kind over kind without the depth test (it
  // lies under everything), so a tile's ground is one draw.
  setScenery(s) {
    for (const child of [...this.static.children]) {
      this.static.remove(child);
      child.traverse(node => { node.geometry?.dispose(); });
    }
    const [left, top, width, height] = s.extent;
    const grass = new THREE.Mesh(new THREE.PlaneGeometry(width + 3000, height + 3000).rotateX(-Math.PI / 2),
      new THREE.MeshLambertMaterial({ color: GRASS, depthTest: false, depthWrite: false }));
    grass.position.set(left + width / 2, 0, top + height / 2);
    grass.receiveShadow = true;
    grass.renderOrder = -20;
    this.static.add(grass);

    const tiles = new Map();
    const tileOf = (x, z) => {
      const i = Math.floor(x / TILE), j = Math.floor(z / TILE), key = i + ',' + j;
      let tile = tiles.get(key);
      if (!tile) {
        tile = { ground: [], colours: [], solid: new Pieces(), signs: [] };
        tiles.set(key, tile);
      }
      return tile;
    };
    const rank = surface => { const k = GROUND_ORDER.indexOf(surface.kind); return k < 0 ? GROUND_ORDER.length : k; };
    for (const surface of [...s.ground].sort((a, b) => rank(a) - rank(b))) this.lay(surface, tileOf);
    this.buildings = s.buildings;
    for (const building of s.buildings) this.building(tileOf(building[0], building[1]).solid, building);
    this.trees(s.trees, tileOf);
    const signs = this.signs(s.signs, tileOf);
    this.signals = s.signals;
    this.static.add(this.signalLamps(s.signals, tileOf));
    for (const shelter of s.shelters) this.shelter(tileOf(shelter[0], shelter[1]).solid, shelter);
    for (const rail of s.rails) this.rail(rail, tileOf);
    this.crossings = this.crossingParts(s.crossings ?? [], tileOf);

    const ground = new THREE.MeshLambertMaterial({ vertexColors: true, depthTest: false, depthWrite: false });
    this.tiles = 0;
    for (const tile of tiles.values()) {
      if (tile.ground.length) {
        const g = new THREE.BufferGeometry(), count = tile.ground.length / 3, normals = new Float32Array(count * 3);
        for (let k = 0; k < count; k++) normals[3 * k + 1] = 1;
        g.setAttribute('position', new THREE.Float32BufferAttribute(tile.ground, 3));
        g.setAttribute('normal', new THREE.BufferAttribute(normals, 3));
        g.setAttribute('color', new THREE.Float32BufferAttribute(tile.colours, 3));
        const mesh = new THREE.Mesh(g, ground);
        mesh.receiveShadow = true;
        mesh.renderOrder = -10;
        this.static.add(mesh);
      }
      const solid = tile.solid.mesh(this.materials.fixed);
      if (solid) {
        solid.castShadow = solid.receiveShadow = true;
        this.static.add(solid);
      }
      if (tile.signs.length) this.static.add(new THREE.Mesh(mergeGeometries(tile.signs), signs));
      this.tiles++;
    }
    this.labels(s.places);
  }

  // The triangles of a kind of ground into the tiles they lie on, cut at the tiles' edges, in the kind's colour (a kind
  // this page does not know is grey).
  lay(surface, tileOf) {
    const colour = new THREE.Color(GROUND[surface.kind] ?? '#8a8a8a'), points = surface.points, triangles = surface.triangles;
    const push = (tile, polygon) => {
      for (let k = 1; k + 1 < polygon.length; k++) {
        for (const p of [polygon[0], polygon[k], polygon[k + 1]]) {
          tile.ground.push(p[0], 0, p[1]);
          tile.colours.push(colour.r, colour.g, colour.b);
        }
      }
    };
    for (let k = 0; k + 2 < triangles.length; k += 3) {
      const triangle = [0, 1, 2].map(n => [points[2 * triangles[k + n]], points[2 * triangles[k + n] + 1]]);
      const xs = triangle.map(p => p[0]), zs = triangle.map(p => p[1]);
      const i0 = Math.floor(Math.min(...xs) / TILE), i1 = Math.floor(Math.max(...xs) / TILE);
      const j0 = Math.floor(Math.min(...zs) / TILE), j1 = Math.floor(Math.max(...zs) / TILE);
      if (i0 === i1 && j0 === j1) {
        push(tileOf(xs[0], zs[0]), triangle);
        continue;
      }
      for (let i = i0; i <= i1; i++) {
        for (let j = j0; j <= j1; j++) {
          const piece = clip(triangle, i * TILE, j * TILE, (i + 1) * TILE, (j + 1) * TILE);
          if (piece.length >= 3) push(tileOf((i + 0.5) * TILE, (j + 0.5) * TILE), piece);
        }
      }
    }
  }

  // A house: walls with their windows and door, a hipped roof over them, or a flat one.
  building(p, [x, z, fx, fz, width, depth, height, wall, roof, flat]) {
    const glass = this.glass ??= new THREE.Color(GLASS), door = this.door ??= new THREE.Color('#5a3a22');
    const f = V(fx, 0, fz), r = V(-fz, 0, fx), middle = V(x, 0, z);
    const at = (along, across, y) => middle.clone().addScaledVector(f, along).addScaledVector(r, across).setY(y);
    const w = width / 2, d = depth / 2;
    const corners = [[-w, -d], [w, -d], [w, d], [-w, d]];
    const wallColour = new THREE.Color(wall), roofColour = new THREE.Color(roof);
    for (let k = 0; k < 4; k++) {
      const [a, b] = [corners[k], corners[(k + 1) % 4]];
      const a0 = at(a[0], a[1], 0), b0 = at(b[0], b[1], 0);
      const outward = a0.clone().add(b0).multiplyScalar(0.5).sub(middle).setY(0).normalize();
      p.polygon([a0, b0, at(b[0], b[1], height), at(a[0], a[1], height)], wallColour, outward);
      const along = b0.clone().sub(a0);
      if (along.length() < 4) continue;
      const floors = Math.max(1, Math.round(height / STOREY)), lift = outward.clone().multiplyScalar(0.06);
      for (let floor = 0; floor < floors; floor++) {
        for (let n = 0; n < 5; n++) {
          const u = (n + 0.5) / 5, isDoor = floor === 0 && n === 2 && k === 0;
          const low = floor * STOREY + (isDoor ? 0 : 1), high = floor * STOREY + (isDoor ? 2.2 : 2.3);
          const pa = a0.clone().addScaledVector(along, u - 0.05).add(lift), pb = a0.clone().addScaledVector(along, u + 0.05).add(lift);
          p.polygon([pa.clone().setY(low), pb.clone().setY(low), pb.clone().setY(high), pa.clone().setY(high)], isDoor ? door : glass, outward);
        }
      }
    }
    const up = (way) => way.clone().add(UP);
    if (flat) {
      p.polygon(corners.map(([a, b]) => at(a, b, height + 0.3)), roofColour, UP);
      for (let k = 0; k < 4; k++) {
        const [a, b] = [corners[k], corners[(k + 1) % 4]];
        const out = at((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 0).sub(middle).setY(0).normalize();
        p.polygon([at(a[0], a[1], height), at(b[0], b[1], height), at(b[0], b[1], height + 0.3), at(a[0], a[1], height + 0.3)], wallColour.clone().multiplyScalar(0.85), out);
      }
      return;
    }
    const ow = w + 0.4, od = d + 0.4, rise = Math.min(ROOF_RISE, Math.min(ow, od) * 1.1), ridge = height + rise;
    const e0 = at(-ow, -od, height), e1 = at(ow, -od, height), e2 = at(ow, od, height), e3 = at(-ow, od, height);
    const front = up(r.clone().negate()), back = up(r), leftWay = up(f.clone().negate()), rightWay = up(f);
    if (ow >= od) {
      const a = at(-ow + od, 0, ridge), b = at(ow - od, 0, ridge);
      p.polygon([e0, e1, b, a], roofColour, front);
      p.polygon([e3, a, b, e2], roofColour, back);
      p.polygon([e0, a, e3], roofColour, leftWay);
      p.polygon([e1, e2, b], roofColour, rightWay);
    } else {
      const a = at(0, -od + ow, ridge), b = at(0, od - ow, ridge);
      p.polygon([e0, e1, a], roofColour, front);
      p.polygon([e2, e3, b], roofColour, back);
      p.polygon([e0, a, b, e3], roofColour, leftWay);
      p.polygon([e1, e2, b, a], roofColour, rightWay);
    }
    p.polygon([e0, e1, e2, e3], roofColour.clone().multiplyScalar(0.6), V(0, -1, 0));
  }

  trees(trees, tileOf) {
    const trunk = new THREE.CylinderGeometry(0.16, 0.24, 2.8, 6).translate(0, 1.4, 0), crown = new THREE.IcosahedronGeometry(2.3, 1);
    const m = new THREE.Matrix4(), q = new THREE.Quaternion(), dark = new THREE.Color('#3f7a35'), light = new THREE.Color('#58923f');
    for (let k = 0; k < trees.length / 2; k++) {
      const x = trees[2 * k], z = trees[2 * k + 1], size = 0.85 + ((k * 7919) % 31) / 100, p = tileOf(x, z).solid;
      p.add(trunk.clone(), '#6b4a2e', m.compose(V(x, 0, z), q.identity(), V(1, size, 1)));
      q.setFromAxisAngle(UP, k * 1.7);
      p.add(crown.clone(), dark.clone().lerp(light, ((k * 104729) % 17) / 16), m.compose(V(x, 2.6 * size + 1.7, z), q, V(size, size * 0.95, size)));
    }
  }

  // The signs: their poles among the solid things of their tile, their plates (the faces and the grey backs) from one
  // canvas drawn once, a cell for every kind (and every number of a limit), the backs' cells after the faces'. A kind
  // this page does not know is a grey square.
  signs(signs, tileOf) {
    const kinds = ['Stop', 'GiveWay', 'PriorityRoad', 'NoLeftTurn', 'DeadEnd', 'EqualCrossroads', 'Bends', 'OneWay', 'NoEntry', 'BusStop', 'TownBegins', 'TownEnds'];
    const cells = new Map(kinds.map((kind, k) => [kind, k]));
    for (const [kind, , , , , , text] of signs) {
      const key = kind === 'SpeedLimit' ? 'SpeedLimit:' + text : kind;
      if (!cells.has(key)) cells.set(key, cells.size);
    }
    const count = cells.size, columns = 8, rows = Math.ceil(2 * count / columns);
    const canvas = document.createElement('canvas');
    canvas.width = columns * CELL;
    canvas.height = rows * CELL;
    const ctx = canvas.getContext('2d');
    for (const [key, index] of cells) {
      const [kind, text] = key.split(':');
      for (const back of [false, true]) {
        const cell = index + (back ? count : 0);
        ctx.save();
        ctx.translate((cell % columns) * CELL, Math.floor(cell / columns) * CELL);
        if (back) { signShape(ctx, kind, CELL); ctx.fillStyle = '#9aa0a6'; ctx.fill(); } else drawSign(ctx, kind, CELL, text ?? '');
        ctx.restore();
      }
    }
    for (const [kind, x, z, fx, fz, height, text] of signs) {
      const index = cells.get(kind === 'SpeedLimit' ? 'SpeedLimit:' + text : kind);
      const size = kind.startsWith('Town') ? 1.5 : height < 2 ? 0.6 : 0.8, tile = tileOf(x, z);
      tile.solid.add(new THREE.CylinderGeometry(0.04, 0.04, height + size * 0.3, 6).translate(x, (height + size * 0.3) / 2, z), '#8a8f96');
      const turn = Math.atan2(fx, fz);
      for (const [way, push, cell] of [[0, 0.06, index], [Math.PI, 0.04, index + count]]) {
        const plate = new THREE.PlaneGeometry(size, size), uv = plate.attributes.uv;
        const u0 = (cell % columns) / columns, v0 = 1 - (Math.floor(cell / columns) + 1) / rows;
        for (let i = 0; i < uv.count; i++) {
          const u = way ? 1 - uv.getX(i) : uv.getX(i);
          uv.setXY(i, u0 + u / columns, v0 + uv.getY(i) / rows);
        }
        tile.signs.push(plate.rotateY(turn + way).translate(x + fx * push, height, z + fz * push));
      }
    }
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.anisotropy = 4;
    return new THREE.MeshLambertMaterial({ map: texture, alphaTest: 0.5 });
  }

  // The traffic lights: their poles and boxes stand still among the solid things, their lamps (one mesh for all of
  // them) change with the moments.
  signalLamps(signals, tileOf) {
    const lamps = new THREE.InstancedMesh(new THREE.CircleGeometry(0.13, 14), new THREE.MeshBasicMaterial({ color: '#ffffff' }), Math.max(1, signals.length * 3));
    const m = new THREE.Matrix4(), q = new THREE.Quaternion(), dark = new THREE.Color('#222');
    signals.forEach(([x, z, fx, fz], k) => {
      const p = tileOf(x, z).solid;
      p.add(new THREE.CylinderGeometry(0.06, 0.06, 3.5, 6).translate(x, 1.75, z), '#8a8f96');
      p.add(new THREE.BoxGeometry(0.36, 1.05, 0.26).rotateY(Math.atan2(fx, fz)).translate(x + fx * 0.05, 3, z + fz * 0.05), '#222222');
      q.setFromAxisAngle(UP, Math.atan2(fx, fz));
      [3.32, 3, 2.68].forEach((y, n) => {
        lamps.setMatrixAt(3 * k + n, m.compose(V(x + fx * 0.19, y, z + fz * 0.19), q, V(1, 1, 1)));
        lamps.setColorAt(3 * k + n, dark);
      });
    });
    lamps.count = signals.length * 3;
    this.lamps = lamps;
    return lamps;
  }

  shelter(p, [x, z, hx, hz, length, depth]) {
    const g = new Pieces();
    g.box(-length / 2, length / 2, 2.35, 2.47, -depth / 2, depth / 2, '#3d4f5c');
    g.box(-length / 2, length / 2, 0.1, 2.35, depth / 2 - 0.06, depth / 2, '#9fc3d6');
    g.box(-length / 2 + 0.5, length / 2 - 0.5, 0.42, 0.5, depth / 2 - 0.55, depth / 2 - 0.1, '#6b4a2e');
    for (const [a, b] of [[-1, -1], [-1, 1], [1, -1], [1, 1]]) g.box(a * length / 2 - 0.05, a * length / 2 + 0.05, 0, 2.35, b * depth / 2 - 0.05, b * depth / 2 + 0.05, '#3d4f5c');
    p.list.push(g.geometry().rotateY(turnOf(hx, hz)).translate(x, 0, z));
  }

  // A guard rail on its posts, each piece in the tile of its middle.
  rail(points, tileOf) {
    for (let k = 2; k + 1 < points.length; k += 2) {
      const ax = points[k - 2], az = points[k - 1], bx = points[k], bz = points[k + 1];
      const length = Math.hypot(bx - ax, bz - az);
      if (length < 0.01) continue;
      const p = tileOf((ax + bx) / 2, (az + bz) / 2).solid;
      p.add(new THREE.BoxGeometry(length, 0.32, 0.08).rotateY(turnOf((bx - ax) / length, (bz - az) / length)).translate((ax + bx) / 2, 0.62, (az + bz) / 2), '#c9ccd1');
      p.add(new THREE.BoxGeometry(0.1, 0.75, 0.1).translate(ax, 0.375, az), '#6e7277');
    }
  }

  // The level crossings of the railway: on each way onto one, the lamps on their post (two red ones that blink in
  // turns, a white one over them) and the half barrier on its pivot. The posts and the barriers' boxes stand still;
  // the lamps (one mesh for all of them) and the arms move with the moments. A tram's crossing has signs only.
  crossingParts(crossings, tileOf) {
    const level = crossings.map((row, index) => ({ row, index })).filter(({ row }) => row[0] === 1);
    const lamps = new THREE.InstancedMesh(new THREE.CircleGeometry(0.11, 14), new THREE.MeshBasicMaterial({ color: '#ffffff' }), Math.max(1, level.length * 6));
    const m = new THREE.Matrix4(), q = new THREE.Quaternion(), dark = new THREE.Color('#1c1c1c');
    const arms = [];
    const striped = new Pieces();
    for (let k = 0; k < 7; k++) striped.box(k * 0.7, (k + 1) * 0.7, -0.06, 0.06, -0.04, 0.04, k % 2 ? '#ffffff' : '#c62828');
    const arm = striped.geometry();
    let n = 0;
    for (const { row, index } of level) {
      for (let a = 0; a < 2; a++) {
        const [wx, wz, px, pz, vx, vz, ax, az] = row.slice(1 + a * 8, 9 + a * 8);
        const solid = tileOf(px, pz).solid, rx = -wz, rz = wx, turn = Math.atan2(-wx, -wz);
        solid.add(new THREE.CylinderGeometry(0.06, 0.06, 2.4, 6).translate(px, 1.2, pz), '#8a8f96');
        solid.add(new THREE.BoxGeometry(0.62, 0.62, 0.05).rotateY(turn).translate(px - wx * 0.05, 2, pz - wz * 0.05), '#111214');
        solid.add(new THREE.BoxGeometry(0.3, 1.1, 0.3).translate(vx, 0.55, vz), '#d9d9d9');
        q.setFromAxisAngle(UP, turn);
        for (const [x, y, z] of [[px - rx * 0.18, 1.85, pz - rz * 0.18], [px + rx * 0.18, 1.85, pz + rz * 0.18], [px, 2.17, pz]]) {
          lamps.setMatrixAt(n, m.compose(V(x - wx * 0.09, y, z - wz * 0.09), q, V(1, 1, 1)));
          lamps.setColorAt(n++, dark);
        }
        const outer = new THREE.Group(), inner = new THREE.Group();
        outer.position.set(vx, 1, vz);
        outer.rotation.y = turnOf(ax, az);
        inner.add(new THREE.Mesh(arm, this.materials.fixed));
        outer.add(inner);
        this.static.add(outer);
        arms.push({ index, inner });
      }
    }
    lamps.count = n;
    this.static.add(lamps);
    return { lamps, arms, level };
  }

  // The names of the buildings the game names (the stations of the rescue game), over their roofs.
  labels(places) {
    for (const [name, x, z, building] of places ?? []) {
      const b = this.buildings[building];
      if (!b) continue;
      const canvas = document.createElement('canvas'), ctx = canvas.getContext('2d');
      canvas.width = 512;
      canvas.height = 96;
      ctx.fillStyle = 'rgba(20,28,36,0.78)';
      ctx.beginPath(); ctx.roundRect(4, 4, 504, 88, 18); ctx.fill();
      ctx.fillStyle = '#ffffff'; ctx.font = 'bold 54px Arial, sans-serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
      ctx.fillText(name.toUpperCase(), 256, 50);
      const texture = new THREE.CanvasTexture(canvas);
      texture.colorSpace = THREE.SRGBColorSpace;
      const label = new THREE.Sprite(new THREE.SpriteMaterial({ map: texture }));
      label.position.set(x, b[6] + ROOF_RISE + 3, z);
      label.scale.set(22, 4.1, 1);
      this.static.add(label);
    }
  }

  // ---- The vehicles: a body of a few pieces for every kind (a car by its model), its lamps apart, so they can light.
  template(kind, model, length, width) {
    const key = `${kind}:${model}:${length}:${width}`;
    let t = this.templates.get(key);
    if (t) return t;
    const paint = new Pieces(), fixed = new Pieces(), rear = new Pieces(), front = new Pieces(), left = new Pieces(), right = new Pieces(), bar = new Pieces();
    const half = length / 2, side = width / 2;
    let lampTop = 0.85, wheel = 0.32, roof = 1.5;
    const lamps = (rearLow, rearHigh, frontLow, frontHigh) => {
      for (const way of [-1, 1]) {
        rear.polygon([V(-half - 0.02, rearLow, way * (side - 0.1)), V(-half - 0.02, rearLow, way * (side - 0.45)), V(-half - 0.02, rearHigh, way * (side - 0.45)), V(-half - 0.02, rearHigh, way * (side - 0.1))], '#fff', V(-1, 0, 0));
        front.polygon([V(half + 0.02, frontLow, way * (side - 0.12)), V(half + 0.02, frontLow, way * (side - 0.5)), V(half + 0.02, frontHigh, way * (side - 0.5)), V(half + 0.02, frontHigh, way * (side - 0.12))], '#fff', V(1, 0, 0));
        const blink = way < 0 ? left : right, y = (rearLow + rearHigh) / 2;
        for (const end of [half + 0.03, -half - 0.03]) {
          blink.polygon([V(end, y - 0.08, way * (side - 0.02)), V(end, y - 0.08, way * (side - 0.22)), V(end, y + 0.08, way * (side - 0.22)), V(end, y + 0.08, way * (side - 0.02))], '#fff', V(Math.sign(end), 0, 0));
        }
        for (const along of [half - 0.25, -half + 0.25]) {
          blink.polygon([V(along - 0.18, y - 0.06, way * (side + 0.03)), V(along + 0.18, y - 0.06, way * (side + 0.03)), V(along + 0.18, y + 0.06, way * (side + 0.03)), V(along - 0.18, y + 0.06, way * (side + 0.03))], '#fff', V(0, 0, way));
        }
      }
    };
    const profile = kind === 'Ambulance' ? PROFILES.Van : kind === 'PoliceCar' ? PROFILES.Sedan : PROFILES[model] ?? PROFILES.Sedan;
    if (kind === 'Tram' || kind === 'Locomotive' || kind === 'Coach') {
      // A car of a tram (a glass band all along, a pantograph on the middle car) or of a train (the locomotive's cab at its
      // front, the coaches' windows), on dark bogies.
      const tram = kind === 'Tram', low = tram ? 0.35 : 0.9, high = tram ? 3.1 : 4.1;
      wheel = tram ? 0.35 : 0.45; roof = tram ? 3.3 : 4.25;
      paint.box(-half, half, low, high, -side, side, '#fff');
      fixed.box(-half, half, high, roof, -side + 0.15, side - 0.15, '#c9ccd1');
      if (tram) fixed.box(-half + 0.1, half - 0.1, 1.25, 2.5, -side - 0.01, side + 0.01, GLASS);
      else if (kind === 'Coach') fixed.box(-half + 1.2, half - 1.2, 2.3, 3.1, -side - 0.01, side + 0.01, GLASS);
      else fixed.box(half - 0.05, half + 0.02, 2.5, 3.4, -side + 0.25, side - 0.25, GLASS);
      fixed.box(-half + 1, half - 1, 0.15, low, -side + 0.3, side - 0.3, '#2b2b2b');
      if (tram && model === 'Pantograph') fixed.box(-1.2, 1.2, roof, roof + 0.7, -0.05, 0.05, '#3a3a3a');
      lamps(low + 0.3, low + 0.55, low + 0.3, low + 0.5);
    } else if (kind === 'Bus') {
      wheel = 0.48; roof = 2.9;
      paint.box(-half, half, 0.35, 1.2, -side, side, '#fff');
      fixed.box(-half + 0.05, half - 0.05, 1.2, 2.5, -side + 0.02, side - 0.02, GLASS);
      fixed.box(-half, half, 2.5, 2.9, -side, side, '#eef0f2');
      lamps(0.6, 0.85, 0.55, 0.75);
    } else if (kind === 'Lorry') {
      wheel = 0.5; roof = 3.1;
      paint.box(half - 2.4, half, 0.6, 3.1, -side, side, '#fff');
      fixed.box(half - 0.08, half + 0.02, 1.8, 2.8, -side + 0.15, side - 0.15, GLASS);
      fixed.box(-half, half - 2.8, 1.1, 4, -side, side, '#e6e6e6');
      fixed.box(-half, half - 2.4, 0.55, 1.1, -side + 0.2, side - 0.2, '#2b2b2b');
      lamps(0.8, 1.05, 0.7, 0.95);
    } else if (kind === 'FireEngine') {
      wheel = 0.5; roof = 2.86;
      paint.box(-half, half, 0.5, 2.7, -side, side, '#fff');
      fixed.box(-half + 0.6, half - 2, 2.7, 3, -0.45, 0.45, '#c9c9c9');
      fixed.box(half - 0.08, half + 0.02, 1.4, 2.5, -side + 0.15, side - 0.15, GLASS);
      fixed.box(-half - 0.01, half + 0.01, 1.05, 1.2, -side - 0.01, side + 0.01, '#f2f2ee');
      bar.box(half - 0.9, half - 0.4, 2.7, 2.86, -side + 0.2, side - 0.2, '#fff');
      lamps(0.8, 1.05, 0.8, 1.0);
    } else {
      const [top, tumble] = profile, clear = 0.28;
      const P = (k, across) => V(top[k][0] * half, top[k][1], across);
      const A = k => (k === 2 || k === 3 ? side - tumble : side);
      const tops = ['paint', 'glass', 'paint', 'glass', model === 'Pickup' ? 'bed' : 'paint'];
      for (let k = 0; k < 5; k++) {
        const quad = [P(k, -A(k)), P(k, A(k)), P(k + 1, A(k + 1)), P(k + 1, -A(k + 1))];
        if (tops[k] === 'paint') paint.polygon(quad, '#fff', UP); else fixed.polygon(quad, tops[k] === 'glass' ? GLASS : '#2e2e2e', UP);
      }
      for (const way of [-1, 1]) {
        const out = V(0, 0, way);
        paint.polygon([V(half, clear, way * side), P(0, way * side), P(1, way * side), P(4, way * side), P(5, way * side), V(-half, clear, way * side)], '#e9e9e9', out);
        fixed.polygon([P(1, way * side), P(2, way * A(2)), P(3, way * A(3)), P(4, way * side)], GLASS, V(0, 0.3, way));
        const stripe = kind === 'Ambulance' ? '#d32f2f' : kind === 'PoliceCar' ? '#1f4e9c' : null;
        if (stripe) fixed.polygon([V(half * 0.98, 0.5, way * (side + 0.01)), V(-half * 0.98, 0.5, way * (side + 0.01)), V(-half * 0.98, 0.68, way * (side + 0.01)), V(half * 0.98, 0.68, way * (side + 0.01))], stripe, out);
      }
      paint.polygon([V(half, clear, -side), V(half, clear, side), P(0, side), P(0, -side)], '#d0d0d0', V(1, 0, 0));
      paint.polygon([V(-half, clear, -side), V(-half, clear, side), P(5, side), P(5, -side)], '#d0d0d0', V(-1, 0, 0));
      fixed.polygon([V(half, clear, -side), V(-half, clear, -side), V(-half, clear, side), V(half, clear, side)], '#202020', V(0, -1, 0));
      lampTop = Math.min(top[0][1], top[5][1]) - 0.08;
      lamps(lampTop - 0.2, lampTop, lampTop - 0.16, lampTop);
      roof = Math.max(top[2][1], top[3][1]);
      if (model === 'Taxi' && kind === 'Car') fixed.box(-0.2, 0.2, roof, roof + 0.25, -0.4, 0.4, '#fff2a0');
      if (kind === 'PoliceCar') bar.box(-0.5, -0.15, roof, roof + 0.15, -side + 0.3, side - 0.3, '#fff');
      if (kind === 'Ambulance') bar.box(0.25 * half, 0.25 * half + 0.35, roof, roof + 0.15, -side + 0.3, side - 0.3, '#fff');
    }
    const tyre = new THREE.CylinderGeometry(wheel, wheel, 0.24, 12).rotateX(Math.PI / 2);
    for (const along of [half - 0.75 - wheel * 0.5, -half + 0.8 + wheel * 0.5]) {
      for (const way of [-1, 1]) fixed.add(tyre.clone().translate(along, wheel, way * (side - 0.1)), '#1a1a1a');
    }
    t = { paint: paint.geometry(), fixed: fixed.geometry(), rear: rear.geometry(), front: front.geometry(), left: left.geometry(), right: right.geometry(), bar: bar.geometry() };
    this.templates.set(key, t);
    return t;
  }

  paintOf(hex) {
    let material = this.paints.get(hex);
    if (!material) {
      material = new THREE.MeshLambertMaterial({ vertexColors: true, color: colourOf(hex).colour });
      this.paints.set(hex, material);
    }
    return material;
  }

  vehicle(id, kind, model, length, width, paint, driven) {
    const glb = driven && kind === 'Car' && this.car ? this.carVersion : 0;
    const key = `${kind}:${model}:${length}:${width}:${paint}:${glb}`;
    let v = this.vehicles.get(id);
    if (v && v.key === key) return v;
    if (v) this.moving.remove(v.group);
    const t = this.template(kind, model, length, width), group = new THREE.Group();
    const add = (geometry, material, shadow) => {
      if (!geometry) return null;
      const mesh = new THREE.Mesh(geometry, material);
      mesh.castShadow = shadow;
      group.add(mesh);
      return mesh;
    };
    if (glb) {
      const body = this.car.clone();
      body.scale.multiplyScalar(length);
      group.add(body);
    } else {
      add(t.paint, this.paintOf(paint), true);
      add(t.fixed, this.materials.fixed, true);
    }
    // (the body and its lamps; the cabin of the driven one comes beside them, for the view from its seat)
    const body = new THREE.Group();
    body.add(...group.children);
    group.add(body);
    v = {
      key, group, body, kind, model: glb !== 0, profile: model, length, width, paint, cabin: null,
      rear: add(t.rear, this.materials.rearOff, false), front: add(t.front, this.materials.front, false),
      left: add(t.left, this.materials.amber, false), right: add(t.right, this.materials.amber, false),
      bar: add(t.bar, this.materials.blueOff, false)
    };
    for (const lamp of [v.rear, v.front, v.left, v.right, v.bar]) if (lamp) body.add(lamp);
    this.vehicles.set(id, v);
    this.moving.add(group);
    return v;
  }

  // ---- The view from the driver's seat: the bonnet in the car's paint (a van, a lorry or a fire engine has none), the
  // dashboard with the steering wheel turned as the wheels are, the speedometer and the tell-tales of the indicators
  // and the blue lights, the pillars and the top of the windscreen. They are made once for the vehicle, round the eyes.
  seat(v, m, x, z, hx, hz, flags, indicator) {
    const dx = m.eye[0] - x, dz = m.eye[1] - z;
    const eye = { x: dx * hx + dz * hz, y: m.eye[4], z: dx * -hz + dz * hx };
    if (!v.cabin) v.cabin = this.cabin(v, eye);
    const c = v.cabin, parts = c.userData;
    c.visible = true;
    parts.wheel.rotation.x = (m.vehicles.find(row => row[13] & DRIVEN)?.[11] ?? 0) * 1.6;
    const speed = Math.abs(m.vehicles.find(row => row[13] & DRIVEN)?.[10] ?? 0) * 3.6;
    parts.needle.rotation.x = Math.PI * (0.75 + 1.5 * Math.min(1, speed / 140));
    const blink = m.indicators === 1, hazard = (flags & HAZARD) !== 0;
    parts.left.material = blink && (hazard || indicator < 0) ? this.materials.tellOn : this.materials.tellOff;
    parts.right.material = blink && (hazard || indicator > 0) ? this.materials.tellOn : this.materials.tellOff;
    parts.blue.visible = (flags & SIREN) !== 0;
    parts.blue.material = m.blue === 1 ? this.materials.blueOn : this.materials.blueOff;
  }

  cabin(v, eye) {
    const half = v.length / 2, side = v.width / 2, dark = '#2b2e33', black = '#111214';
    const cabOver = ['Van', 'Bus', 'Lorry', 'FireEngine', 'Ambulance'].includes(v.kind) || (v.kind === 'Car' && v.profile === 'Van');
    const [top] = v.kind === 'PoliceCar' ? PROFILES.Sedan : PROFILES[v.profile] ?? PROFILES.Sedan;
    const fixed = new Pieces(), paint = new Pieces();
    // The dashboard reaches to the foot of the windscreen, so no road shows between it and the bonnet.
    const front = cabOver ? half - 0.05 : top[1][0] * half + 0.02, dash = cabOver ? eye.y - 0.38 : top[1][1];
    fixed.box(eye.x + 0.55, front, eye.y - 0.9, dash, -side + 0.06, side - 0.06, dark);
    for (const way of [-1, 1]) fixed.box(eye.x - 0.4, front, eye.y - 0.9, eye.y - 0.3, way < 0 ? -side + 0.02 : side - 0.07, way < 0 ? -side + 0.07 : side - 0.02, '#25282c');
    if (!cabOver) {
      const A = side - 0.02;
      paint.polygon([V(top[0][0] * half, top[0][1], -A), V(top[0][0] * half, top[0][1], A), V(top[1][0] * half, top[1][1], A), V(top[1][0] * half, top[1][1], -A)], '#ffffff', UP);
    }
    for (const way of [-1, 1]) {
      // A pillar from the corner of the dashboard up and back to the roof.
      const low = V(front - 0.02, dash, way * (side - 0.07)), high = V(eye.x + 0.85, eye.y + 0.5, way * (side - 0.18));
      fixed.polygon([low, low.clone().setZ(way * (side - 0.14)), high.clone().setZ(way * (side - 0.26)), high], black, V(-1, 0, 0));
    }
    fixed.box(eye.x + 0.6, eye.x + 0.9, eye.y + 0.5, eye.y + 0.7, -side, side, black);
    const cabin = new THREE.Group(), parts = cabin.userData;
    const meshes = [fixed.mesh(this.materials.fixed), paint.mesh(this.paintOf(v.paint))].filter(Boolean);
    cabin.add(...meshes);
    // The steering wheel: its rim and three spokes, leaning back toward the driver; it turns about its own axis.
    const tilt = new THREE.Group(), wheel = new THREE.Group(), rim = this.materials.rim ??= new THREE.MeshLambertMaterial({ color: '#0c0c0d' });
    wheel.add(new THREE.Mesh(new THREE.TorusGeometry(0.18, 0.022, 8, 28).rotateY(Math.PI / 2), rim));
    wheel.add(new THREE.Mesh(new THREE.BoxGeometry(0.02, 0.025, 0.36), rim), new THREE.Mesh(new THREE.BoxGeometry(0.02, 0.18, 0.025).translate(0, -0.09, 0), rim));
    tilt.position.set(eye.x + 0.45, eye.y - 0.4, eye.z);
    tilt.rotation.z = 0.45;
    tilt.add(wheel);
    cabin.add(tilt);
    // The speedometer on the face of the dashboard, right of the wheel, its needle; the tell-tales beside it.
    const dial = new THREE.Group();
    dial.position.set(eye.x + 0.545, dash - 0.075, eye.z + 0.3);
    dial.add(new THREE.Mesh(new THREE.CircleGeometry(0.07, 24).rotateY(-Math.PI / 2), this.materials.dial ??= new THREE.MeshBasicMaterial({ color: '#2c3036' })));
    const needle = new THREE.Group();
    needle.add(new THREE.Mesh(new THREE.BoxGeometry(0.004, 0.006, 0.062).translate(-0.004, 0, 0.031), this.materials.needle ??= new THREE.MeshBasicMaterial({ color: '#ff6a2a' })));
    dial.add(needle);
    this.materials.tellOff ??= new THREE.MeshBasicMaterial({ color: '#1f3326' });
    this.materials.tellOn ??= new THREE.MeshBasicMaterial({ color: '#37d65a' });
    const arrow = (way) => {
      const shape = new THREE.Shape([new THREE.Vector2(way * 0.02, 0), new THREE.Vector2(-way * 0.012, 0.014), new THREE.Vector2(-way * 0.012, -0.014)]);
      const mesh = new THREE.Mesh(new THREE.ShapeGeometry(shape).rotateY(-Math.PI / 2), this.materials.tellOff);
      mesh.position.set(-0.002, 0, way * 0.11);
      dial.add(mesh);
      return mesh;
    };
    parts.left = arrow(-1);
    parts.right = arrow(1);
    parts.blue = new THREE.Mesh(new THREE.CircleGeometry(0.018, 12).rotateY(-Math.PI / 2), this.materials.blueOff);
    parts.blue.position.set(-0.002, 0.05, 0.17);
    dial.add(parts.blue);
    cabin.add(dial);
    parts.wheel = wheel;
    parts.needle = needle;
    v.group.add(cabin);
    return cabin;
  }

  // ---- What moves.
  setMoment(m) {
    this.moment = m;
    this.time = m.time;
    const seen = new Set();
    let driven = null;
    for (const [id, kind, model, x, z, hx, hz, length, width, paint, , , indicator, flags] of m.vehicles) {
      // (the middle car of a tram, the second of its three, carries the pantograph)
      const shape = kind === 'Tram' && (id - 5000) % 10 === 1 ? 'Pantograph' : model;
      const v = this.vehicle(id, kind, shape, length, width, paint, (flags & DRIVEN) !== 0);
      seen.add(id);
      v.group.position.set(x, 0, z);
      v.group.rotation.y = turnOf(hx, hz);
      // From the driver's seat its own body is not seen: its bonnet, its dashboard and its pillars are.
      const seat = (flags & DRIVEN) !== 0 && m.view === 'Inside';
      v.body.visible = !seat;
      if (seat) this.seat(v, m, x, z, hx, hz, flags, indicator);
      else if (v.cabin) v.cabin.visible = false;
      if (v.rear) {
        v.rear.material = flags & BRAKING ? this.materials.rearOn : flags & REVERSING ? this.materials.reversing : this.materials.rearOff;
        // A model has rear lamps of its own: only the brake lights and the reversing light are laid over them.
        v.rear.visible = !v.model || (flags & (BRAKING | REVERSING)) !== 0;
      }
      if (v.front) v.front.material = flags & FLASH ? this.materials.flash : this.materials.front;
      const blink = m.indicators === 1;
      if (v.left) v.left.visible = blink && ((flags & HAZARD) !== 0 || indicator < 0);
      if (v.right) v.right.visible = blink && ((flags & HAZARD) !== 0 || indicator > 0);
      if (v.bar) v.bar.material = flags & SIREN && m.blue === 1 ? this.materials.blueOn : this.materials.blueOff;
      if (flags & DRIVEN) driven = { x, z, hx, hz };
    }
    for (const [id, v] of this.vehicles) {
      if (!seen.has(id)) { this.moving.remove(v.group); this.vehicles.delete(id); }
    }
    if (this.crossings && m.crossings) {
      // Each way onto a level crossing: its red lamps by their turns, the white one, the arm down so far.
      const c = this.crossings, red = new THREE.Color('#ff2a1f'), white = new THREE.Color('#fff8e0'), dark = new THREE.Color('#1c1c1c');
      let n = 0;
      for (const { index } of c.level) {
        const [light, left, right] = m.crossings[index] ?? ['Off', 0, 0];
        for (let a = 0; a < 2; a++) {
          c.lamps.setColorAt(n++, light === 'Red' && left ? red : dark);
          c.lamps.setColorAt(n++, light === 'Red' && right ? red : dark);
          c.lamps.setColorAt(n++, light === 'White' && left ? white : dark);
        }
      }
      if (c.lamps.instanceColor) c.lamps.instanceColor.needsUpdate = true;
      for (const { index, inner } of c.arms) inner.rotation.z = (1 - (m.crossings[index]?.[3] ?? 0)) * 0.95 * Math.PI / 2;
    }
    if (this.lamps && this.signals) {
      const colours = { Red: ['#ff3b30', 3.32], Amber: ['#ffb020', 3], Green: ['#37d65a', 2.68] };
      const c = new THREE.Color(), dark = new THREE.Color('#1c1c1c');
      m.lights.forEach((light, k) => {
        [3.32, 3, 2.68].forEach((y, n) => this.lamps.setColorAt(3 * k + n, colours[light] && colours[light][1] === y ? c.set(colours[light][0]) : dark));
      });
      if (this.lamps.instanceColor) this.lamps.instanceColor.needsUpdate = true;
    }
    this.extras(m);
    this.aim(m, driven);
  }

  // The people, the beacons over the places to go, the fires, the ladders and the water.
  extras(m) {
    if (!this.extra) {
      this.extra = new THREE.Group();
      this.scene.add(this.extra);
      this.bodies = new THREE.InstancedMesh(new THREE.BoxGeometry(0.46, 1.45, 0.3).translate(0, 0.725, 0), new THREE.MeshLambertMaterial({ color: '#ffffff' }), 64);
      this.heads = new THREE.InstancedMesh(new THREE.SphereGeometry(0.13, 10, 8), new THREE.MeshLambertMaterial({ color: '#e8c39e' }), 64);
      this.bodies.castShadow = true;
      this.scene.add(this.bodies, this.heads);
    }
    const matrix = new THREE.Matrix4(), q = new THREE.Quaternion(), e = new THREE.Euler(), c = new THREE.Color();
    const figures = m.figures.slice(0, 64);
    figures.forEach(([x, z, height, clothes, flags, hx, hz], k) => {
      const lying = (flags & LYING) !== 0, turn = hx || hz ? turnOf(hx, hz) + Math.PI / 2 : 0;
      q.setFromEuler(e.set(0, turn, lying ? Math.PI / 2 : 0, 'YXZ'));
      this.bodies.setMatrixAt(k, matrix.compose(V(x, height + (lying ? 0.25 : 0), z), q, V(1, 1, 1)));
      this.bodies.setColorAt(k, c.copy(colourOf(clothes).colour));
      const head = lying ? V(x + Math.cos(-turn) * 0.95, height + 0.25, z + Math.sin(-turn) * 0.95) : V(x, height + 1.62 + ((flags & WAVING) ? 0.03 * Math.sin(m.time * 8) : 0), z);
      this.heads.setMatrixAt(k, matrix.compose(head, q.identity(), V(1, 1, 1)));
    });
    this.bodies.count = this.heads.count = figures.length;
    this.bodies.instanceMatrix.needsUpdate = this.heads.instanceMatrix.needsUpdate = true;
    if (this.bodies.instanceColor) this.bodies.instanceColor.needsUpdate = true;

    // (the meshes of these few things are made again in every moment; their shapes and paints are kept)
    for (const child of [...this.extra.children]) this.extra.remove(child);
    const shapes = this.shapes ??= {
      beam: new THREE.CylinderGeometry(0.9, 0.9, 30, 16, 1, true).translate(0, 15, 0),
      flame: new THREE.ConeGeometry(1, 2.4, 7).translate(0, 1.2, 0),
      puff: new THREE.IcosahedronGeometry(1, 1),
      rung: new THREE.BoxGeometry(1, 1, 1),
      drop: new THREE.SphereGeometry(1, 8, 6)
    };
    const paints = this.extraPaints ??= new Map();
    const paint = (key, make) => { let material = paints.get(key); if (!material) { material = make(); paints.set(key, material); } return material; };
    const place = (geometry, material, x, y, z) => { const mesh = new THREE.Mesh(geometry, material); mesh.position.set(x, y, z); this.extra.add(mesh); return mesh; };
    for (const [x, z, hex] of m.beacons) {
      place(shapes.beam, paint('beam' + hex, () => new THREE.MeshBasicMaterial({ color: colourOf(hex).colour, transparent: true, opacity: 0.28, depthWrite: false, side: THREE.DoubleSide })), x, 0, z);
    }
    for (const [index, flame] of m.fires) {
      const b = this.buildings[index];
      if (!b || flame <= 0) continue;
      const [x, z, , , width, depth, height] = b, strength = 0.5 + flame / 200;
      for (let k = 0; k < 3 + Math.floor(flame / 20); k++) {
        const angle = k * 2.4 + m.time * 0.7, size = (1.3 + 0.7 * Math.sin(m.time * 9 + k)) * strength;
        const colour = k % 2 ? '#ffd23c' : '#ff5a14';
        place(shapes.flame, paint(colour, () => new THREE.MeshBasicMaterial({ color: colour, transparent: true, opacity: 0.85 })),
          x + Math.cos(angle) * width * 0.3, height + ROOF_RISE * 0.4, z + Math.sin(angle) * depth * 0.3).scale.set(size, size * 1.4, size);
      }
      for (let k = 0; k < 4; k++) {
        const rise = (m.time * 2 + k * 3) % 12, shade = Math.round(Math.max(0.15, 0.6 - rise / 20) * 10) / 10;
        place(shapes.puff, paint('smoke' + shade, () => new THREE.MeshLambertMaterial({ color: '#464646', transparent: true, opacity: shade, depthWrite: false })),
          x + rise * 0.4, height + ROOF_RISE + 2 + rise, z - rise * 0.3).scale.setScalar(1.6 + rise * 0.25);
      }
    }
    for (const [fx, fz, low, tx, tz, high] of m.ladders) {
      const foot = V(fx, low, fz), top = V(tx, high, tz);
      const ladder = place(shapes.rung, paint('ladder', () => new THREE.MeshLambertMaterial({ color: '#d9d9d9' })), 0, 0, 0);
      ladder.position.copy(foot).lerp(top, 0.5);
      ladder.scale.set(0.8, 0.12, foot.distanceTo(top));
      ladder.lookAt(top);
    }
    for (const [fx, fz, tx, tz, height] of m.jets) {
      for (let k = 1; k <= 12; k++) {
        const u = (k + (m.time * 6) % 1) / 12, lift = height + (2.5 - height * 0.4) * u + 4 * Math.sin(Math.PI * u);
        place(shapes.drop, paint('water', () => new THREE.MeshBasicMaterial({ color: '#96cdff', transparent: true, opacity: 0.7 })),
          fx + (tx - fx) * u, lift, fz + (tz - fz) * u).scale.setScalar(0.25 + 0.25 * u);
      }
    }
  }

  // The camera by the view the player has chosen: from the driver's seat; behind the car (heading up); from above
  // and south of it, the north up; higher for the overview.
  aim(m, driven) {
    const camera = this.camera;
    const target = driven ? V(driven.x, 0, driven.z) : V(m.eye[0], 0, m.eye[1]);
    if (m.view === 'Inside') {
      const [x, z, hx, hz, height] = m.eye;
      // (a little down and wide, so the dashboard shows at the foot of the picture as in the games' own view)
      camera.fov = 70;
      camera.position.set(x, height, z);
      camera.lookAt(x + hx * 30, height - 2.4, z + hz * 30);
      this.chase = null;
    } else if (m.view === 'HeadingUp' && driven) {
      const wanted = V(driven.x - driven.hx * 9.5, 4.2, driven.z - driven.hz * 9.5);
      this.chase = this.chase ? this.chase.lerp(wanted, 0.18) : wanted;
      camera.fov = 60;
      camera.position.copy(this.chase);
      camera.lookAt(driven.x + driven.hx * 9, 1.2, driven.z + driven.hz * 9);
    } else {
      // (from high up with a narrow lens, so the near houses do not loom over the street)
      const overview = m.view === 'Overview';
      camera.fov = overview ? 55 : 38;
      camera.position.set(target.x, overview ? 150 : 88, target.z + (overview ? 80 : 42));
      camera.lookAt(target);
      this.chase = null;
    }
    camera.updateProjectionMatrix();
    this.sun.position.set(target.x - 70, 120, target.z + 60);
    this.sun.target.position.copy(target);
  }

  render() {
    this.renderer.render(this.scene, this.camera);
  }

  get stats() {
    const info = this.renderer.info;
    return { calls: info.render.calls, triangles: info.render.triangles, car: this.carTriangles ?? 0, shadows: this.renderer.shadowMap.enabled, tiles: this.tiles ?? 0 };
  }
}
