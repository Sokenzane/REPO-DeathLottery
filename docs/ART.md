# Death Lottery wheel art

[Sprites](#sprites) · [Disc](#disc) · [Emblems](#emblems) · [Exquisite Corpse](#exquisite-corpse) · [Previews](#previews) · [Blender model](#blender-model) · [Rebuild](#rebuild)

## Sprites

The thirteen sprites in `assets/` are 8-bit RGBA PNGs with straight alpha and four pixels of colour extension under transparent edges. Use sRGB colour, bilinear filtering, clamp wrap and ordinary source-over blending. Dimensions below use pixels measured from the top left. The rim frame is 1024 × 1024 with its centre at (512, 512). Multiply every placement and display size by the desired rim width divided by 1024.

| File | Source size | Pivot in source | Placement in rim frame |
| --- | --- | --- | --- |
| `glow.png` | 640 × 640 | 320, 320 | Centre, stretched to 1280 × 1280 behind the wheel. White, tinted by the game |
| `rim.png` | 1024 × 1024 | 512, 512 | Centre, native size |
| `bulbs_a.png` | 1024 × 1024 | 512, 512 | Same transform as the rim |
| `bulbs_b.png` | 1024 × 1024 | 512, 512 | Same transform as the rim |
| `hub.png` | 384 × 384 | 192, 192 | Centre, native size, upright |
| `hub_good.png`, `hub_bad.png`, `hub_none.png` | 384 × 384 | 192, 192 | Replace `hub.png` once the wheel stops |
| `pointer.png` | 256 × 256 | 128, 128 | Hinge at (512, 20), native size, tip at about (512, 138) |
| `emblems.png` | 1024 × 512 | 128, 128 per cell | See [Emblems](#emblems) |
| `card_good.png`, `card_bad.png`, `card_none.png` | 512 × 256 | 256, 128 | Separate panel, 64 px 9-slice borders on all four sides |

Draw the glow, disc with emblems, rim, one lamp layer, hub and pointer in that order. Reserve space above the rim for the scythe and around it for the glow. The pointer pivots at the red jewel. The preview places soft black shadows 9 px below the hub and scythe with an 8 px blur. The card has no baked text or badge. Preserve its corners and stretch the centre and edges. The previews use 838 × 250 panels.

The 12 metal pegs sit at 15° + 30° × index. The 24 lamp centres sit at 7.5° + 15° × index, radius 450. Layer A lights even indices and B lights odd indices except 15, the broken lamp near 8 o'clock. The dark glass and crack belong to the rim. The pegs are fixed hardware. They trigger the scythe ticks independently of the wedge edges.

## Disc

Draw an annulus from **radius 144 to 420 px**. The slight overlap beneath the hub and rim prevents seams. Positive angles run clockwise from noon. Each prize spans 360° × weight / total weight across its wedges. Divide that span equally between copies. Start half a first wedge before noon and accumulate the spans clockwise. The default first edge is −7.2°. At rest the tip points to sector 0. The order below uses the atlas indices from [Emblems](#emblems).

```text
Index     0     4     2     6     3     5    7     1     6     2     5     3
Degrees  14.4  36.0  30.6  39.6  27.0  30.6  18.0  36.0  39.6  30.6  30.6  27.0
```

The preview uses the following colour treatment in sRGB. Interpolate linearly between stops and multiply the base colour by both factors.

| Distance | Stops in px | Brightness factors |
| --- | --- | --- |
| Radius | 144, 181, 255, 339, 386, 405, 420 | 0.28, 0.60, 0.94, 1, 0.78, 0.36, 0.25 |
| Arc length from nearest divider | 0, 4, 14 | 0.32, 0.55, 1 |

Centre a 7.2 px `#6B3426` divider and 4.2 px `#FFCD70` highlight on each boundary. Add a 2 px `#FFE099` line at radius 385. Thin dividers proportionally when either neighbour is narrower than 5°. For wedges wider than 0.15 radians, centre a gold diamond on the axis from radius 172 to 225, with its widest points 10 px either side at radius 207. See `tools/preview.py` for the drawing reference and `tools/layout.py` for shared values.

## Emblems

The atlas has four columns and two rows of 256 × 256 cells. Count from zero across the top row, then the bottom. For a bottom-left texture origin, the lower-left corner of cell i is (256 × (i mod 4), 256 × (1 − floor(i / 4))).

| Index | Outcome | Colour | Emblem |
| --- | --- | --- | --- |
| 0 | Resurrection | `#08B48A` | Haloed heart |
| 1 | Life Insurance | `#E69122` | Banknotes |
| 2 | Last Will | `#498EE6` | Ghost |
| 3 | Funeral Tax | `#B63465` | Coin and down arrow |
| 4 | Hungry Monster | `#EB4837` | Horns and fangs |
| 5 | Booby-Trapped Coffin | `#9852CC` | Coffin with lit fuse |
| 6 | Nothing | `#466078` | Crossed eyes |
| 7 | Exquisite Corpse | `#FFBB23` | Skull in a striped party hat with wind-up teeth |

Keep each badge upright on its wedge axis. For arc widths from 0.125 to 0.45 radians, interpolate the radius from 356 down to 312 px and clamp outside that range. The side is the smaller of 136 px and the arc length at that radius. The gold wedge’s badge is about 104 px before scaling. The wheel adds a moving pale yellow highlight and a soft fade over 0.066 radians beside each gold edge. The static preview shows one highlight position and adds a 4 px blur shadow 6 px below the badges.

## Exquisite Corpse

The baked parts give a little clockwork head a broad grin, a tilted striped cone and a double-loop brass key. The Blender source uses millimetres, front +Y and up +Z. Unity uses metres, front +Z and up +Y. The exporter swaps Y and Z and reverses winding. The runtime attaches the moving parts at the following pivots relative to the head centre.

| Node | Unity pivot in metres | Motion |
| --- | --- | --- |
| Upper | (0, 0, 0) | Follows the head |
| Jaw | (0, −0.153, 0.075) | Opens around X, faster when running |
| Key | (0.292, −0.142, 0.082) | Turns around X |
| Hat | (0.069, 0.173, 0) | Rocks at the brim |

The 2,880 triangles are in `assets/corpse_mesh.bin.gz` (BMV1). The 512 × 512 RGB atlas in `assets/corpse_atlas.bin.gz` (BMA1) combines enamel, brass, paper and contact shading. Both streams are embedded. The game supplies its own head and two animated legs. The renders decode the exported accessories and use an original stand-in head and feet to show placement. The scale view assumes the head centre is 0.4 m above the floor.

## Previews

The room is an illustrated backdrop. The examples use Impact and Segoe UI Bold from Windows. No font files ship with the art.

| Image | Layout |
| --- | --- |
| [Dead player](preview/wheel.png) | 1920 × 1080, 750 px rim centred at (960, 550), lamps A |
| [Living player](preview/living.png) | 1920 × 1080, 300 px rim centred at (1710, 540), lamps B |
| Result: [good](preview/result.png), [bad](preview/result-bad.png), [nothing](preview/result-none.png) | 1920 × 1080, lit wedge, skull and card |
| [Emblems](preview/emblems.png) | 1440 × 820, each design at 180 and 40 px |
| [Front](preview/corpse-front.png) | Closed grin and striped hat |
| [Three-quarter](preview/corpse-angle.png) | Jaw open 12°, key turned 27° |
| [Scale](preview/corpse-scale.png) | Orthographic view with a 1.8 m silhouette |
| [Corridor](preview/corpse-corridor.png) | Dark hall and warm light at player height |

## Blender model

Import `tools/blender/model.py` with its sibling dependency `tools/layout.py` in place. The front faces −Y, +Z is up and 512 px equal one metre. The wheel centre is the world origin. Import leaves the scene alone. Calling `build()` links the full assembly to the active collection and returns a dictionary of object lists keyed by part. For a subset, pass names such as `build(parts=["rim", "hub", "pointer"])`.

The available groups are `rim`, `bulbs_a`, `bulbs_b`, `wedges`, `hub` and `pointer`. Each object has `node` and `mat` tags. The scythe objects share the hinge origin. The model includes 12 coloured felt sectors with brass dividers for reuse in artwork. The sprites omit those sectors. The badges are separate 2D art.

## Rebuild

Run from the mod root in PowerShell with bpy 5.3.1, NumPy and Pillow. The scripts also look for Pillow in the base Python 3.13 installation. The renderer resets its own Blender scene. Run it in a separate process as shown. It uses Cycles on CPU at 12 samples, one layer at a time.

```powershell
$python = 'E:\Projects\_Tools\blender-venv\Scripts\python.exe'
& $python -B tools/blender/render.py
'good','bad','none' | ForEach-Object { & $python -B tools/blender/render.py --mood $_ }
& $python -B tools/preview.py --bake
```

The renderer stages five layers and three skull moods under `_tmp/wheel/`. The second command writes the thirteen PNGs and six previews. After checking them, the staged layers can be discarded. For a front render of the complete model, run the renderer with `--check` to write `_tmp/wheel/assembly.png`.

To redraw only the previews from the shipped PNGs, run the following command with the same interpreter.

```powershell
& $python -B tools/preview.py
```

Rebuild only the emblem atlas and HUD previews with the following command.

```powershell
& $python -B -c "import sys; sys.path.insert(0,'tools'); import art,preview; art.bake_emblems(); preview.main()"
```

Bake the four moving parts and verify their decoded vertices, normals, winding, indices and UVs before rendering all four creature views.

```powershell
& $python -B tools/blender/corpse.py
& $python -B tools/blender/corpse_preview.py
```
