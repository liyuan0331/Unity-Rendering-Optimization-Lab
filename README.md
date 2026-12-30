# Unity Rendering Optimization Lab

English · [简体中文](README.zh-CN.md) · [Demo gallery](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/?lang=en) · [MIT license](LICENSE)

**Light Lab** explores performance optimization for Unity WebGL. Our longer-term goal is to allocate rendering work by visual importance, from the edge of a moving shadow to the silhouette of a distant forest.

## Play in your browser

Compare rendering paths on your own hardware. No Unity installation or ZIP file is required.

| Live WebGL demo | What to look for |
| --- | --- |
| [**13 · Sky lanterns and city lights**](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/lanterns/) | Watch 10,240 lanterns drift, then switch to moving lights and smoke on a city street. |
| [**14.0 · Valley highway**](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley/) | Follow the road across the red bridge. Compare three ways to draw the same forest of up to 500,000 trees. |
| [**14.1 · Forest stress test**](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley-stress/) | Expand the map to 32 million trees and compare frame time, GPU time and heap usage. |

Use a recent Chrome or Edge browser with hardware acceleration and WebGL 2. The demos open in English. Select **Guide → 中文** to switch languages. Press **T** to switch rendering modes and **Space** to pause. In the valley demos, **1–4** switch cameras and **F** shows the detail layers. Use a desktop browser for the largest scenes.

[![A yellow taxi approaches a red suspension bridge in the 14.1 forest stress test](Docs/Valley141.en.webp)](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley-stress/)

## What would a painter keep?

A painter might draw the bark on a nearby tree, suggest a distant forest with a few patches of color, and keep just a handful of tall trees along the ridge. As the camera moves down the highway, when should a patch of color become individual trees again? Can we make that transition hard to spot?

Light Lab is a collection of Unity rendering experiments built around that question. **The 3D scene tells us what is there. The image tells us which details matter.** We measure the time and memory saved by each approximation and look for the visual details it loses.

The [rendering guide](Docs/Rendering.md) and [research notes](Research.md) cover indirect light, moving shadows, subpixel lines, distant windows and the WebGL scenes. Early experiments use small neural networks to predict lighting. The three online demos use geometry, batching and shader techniques. They run without model inference.

## Two comparisons to try

### A forest seen from the road

Open [the stress test](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley-stress/) and look at the gaps between treetops against the sky. Move forward slowly, then retrace the same path. Compare the point where separate crowns begin to merge.

| Mode | How it draws the forest |
| --- | --- |
| Unity LOD | One native Unity `LODGroup` per 40 m plot, with shared meshes and instanced materials. |
| Grouped | Select visible plots, keep the same meshes and distance thresholds, then submit matching meshes together. |
| Adaptive | Merge distant crowns in 10 m patches. Preserve landmark trees and estimate foliage color from the projected size of the trees in each patch. |

The three modes share the road, buildings, cars, grass and camera path. The tree count covers the entire map. The number of visible trees changes with the camera.

The [14.4 ridge study](Results/14.4/README.md) follows up on a one-frame flicker between overlapping trees. Watch the tall green crown in [frame 164](Results/14.4/Comparison.png). Keeping the same patches detailed along the route and blending their edges reduced detected brightness reversals from 28,906 pixel events to zero in a 417-frame, 720p sweep with 3,515 trees. Camera GPU time rose from 0.21 to 0.27 ms on an RX 6900 XT. This local experiment uses a fixed camera path.

### Ten thousand lanterns with the same triangle count

[![Colorful sky lanterns, with detailed paper surfaces in the foreground](Docs/Showcase.en.webp)](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/lanterns/)

In [the lantern demo](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/lanterns/), both paths can draw a distant lantern with four triangles. Unity updates the individual lantern objects. The adaptive path shares motion parameters across 64 distant lanterns and reconstructs each pose on the GPU. Compare the paper texture up close and the rhythm of the lights in the distance.

Use **Compare** to freeze a frame and inspect geometry, layers, shading and compositing. Select **Point lights** for moving lights or **Smoke** for smoke. The wet road uses an approximate light falloff, and smoke uses a smaller render target around the plume. Check reflections, the edge of the car and the tail of the smoke for differences.

## What changes when two modes both reach 60 FPS?

At 500,000 trees, all three paths ran close to 60 FPS in the [14.0 test](Results/14.0/Bench.csv). Version 14.1 added GPU timing and larger maps so we could separate the cost of managing the trees from the cost of drawing them.

| 18 million trees | FPS | Frame interval | Camera GPU time | Used WebAssembly heap | Triangles per frame |
| --- | ---: | ---: | ---: | ---: | ---: |
| Unity LOD | 37.1 | 26.95 ms | 17.78 ms | 246.75 MiB | 19.19 M |
| Grouped | 60.0 | 16.66 ms | 10.31 ms | 48.84 MiB | 19.19 M |
| Adaptive | 60.0 | 16.67 ms | 3.09 ms | 48.87 MiB | 1.17 M |

**Unity LOD → Grouped.** Both modes submitted the same number of triangles. Grouping reduced the number of persistent scene objects. This step accounted for most of the heap savings in this test.

**Grouped → Adaptive.** Merging distant crowns reduced GPU time while heap usage stayed nearly flat. The tradeoff is visible in the shape of the treeline, the gaps between branches and the way foliage moves. Sparse forests can even cost more during transitions when two detail levels draw at once.

These are historical measurements from the separate 14.1 project on Windows, headless Chrome, an AMD Radeon RX 6900 XT, an 1880 × 1103 canvas and a 55% detail budget. Each cell is the median of three runs. To check the numbers, filter the [source CSV](Results/14.1/Bench.csv) to the nine rows with 18,000,000 trees in the second column, then group by rendering mode in the third column. GPU timing covers camera rendering. The heap figure excludes browser memory and VRAM.

For a fresh comparison, select **Benchmark** and keep the tab in the foreground. The test runs each mode in an independent player. Record the first pass separately from repeat measurements. A dash in the GPU column means that a reliable reading was unavailable.

## Run in Unity

1. Open the repository root in Unity Hub with **Unity 2022.3.62f3** and the built-in render pipeline.
2. Wait for compilation, then select an experiment from the **Light Lab** menu. Each entry below opens its scene and enters Play mode.
3. Click the Game view for keyboard input. Stop Play mode before switching experiments.

| Menu entry | Scene |
| --- | --- |
| 13 - Lanterns, lights and smoke | [13_Showcase.unity](Assets/13_Showcase.unity) |
| 14.0 - Forest valley | [14_0_Valley.unity](Assets/14_0_Valley.unity) · [First valley preview](Docs/Valley140.en.webp) |
| 14.1 - Forest valley stress test | [14_1_Valley.unity](Assets/14_1_Valley.unity) |
| 14.2 - 14.4 - Ridge visibility | [14_3_Ridge.unity](Assets/14_3_Ridge.unity) · [Sky gaps](Results/14.3/README.md) · [Tree overlap and flicker](Results/14.4/README.md) |

In the ridge study, use **1 / 2 / 3 / 4** to compare the original canopy merge, sky gap protection, hysteresis and occlusion protection. Press **Space** to pause, **F** to highlight protected patches and **R** to return to the centre. Mode 4 marks the skyline in amber and extra tree overlaps in turquoise. The local benchmark measures foreground errors and one-frame flashes separately from rendering time.

In the editor, press **T** to change renderers and **↑ / ↓** to adjust the workload. In the showcase, **Space** cycles through the three scenes. In the valley, move with **WASD**, change altitude with **Q / E**, hold the left mouse button to look around and press **F** to inspect detail layers.

Both valley scenes start at 50,000 trees in the editor. The 14.1 web demo starts at 18 million on desktop and 50,000 on touch devices. Start small when testing on a new device.

## Build and publish the web demos

Install **WebGL Build Support** for the same Unity version. Select WebGL under **File → Build Settings**. Keep Gzip compression enabled and turn off Data Caching and Decompression Fallback. Choose **Light Lab → WebGL → Build All** or build an individual scene. The build menu leaves the existing Build Settings scene list intact.

| Experiment | Standalone file | GitHub Pages directory |
| --- | --- | --- |
| 13 | `Builds/Showcase/index.html` | `lanterns/` |
| 14.0 | `Builds/Valley140/index.html` | `valley/` |
| 14.1 | `Builds/Valley141/index.html` | `valley-stress/` |
| 14.2 – 14.4 | `Builds/Ridge144/index.html` | Local experiment |

The [`gh-pages` branch](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/tree/gh-pages) serves the bilingual gallery and three self-contained HTML files. To update a demo, copy the corresponding standalone file into its directory on that branch. Keep the gallery at the branch root. Publishing source changes to `main` does not rebuild the demos.

The standalone files use WebGL 2 and `DecompressionStream`. Each build also produces a ZIP and a `Player/` directory for servers configured to serve the compressed assets with the correct Gzip and MIME headers. The templates under `Web/` need a Unity build to run.

For a batch build, close the project in Unity, set `UNITY_EDITOR` to the editor executable and run this from the repository root in PowerShell.

```powershell
& $env:UNITY_EDITOR -batchmode -nographics -buildTarget WebGL -projectPath "$PWD" -executeMethod WebExperiments.BuildAll -quit -logFile "$PWD/build.log"
```

The batch build checks scene scripts and the web scenes’ asset references. Use `WebExperiments.Validate` for those checks alone. The baked lantern atlas is included. Normal builds need neither Python nor an atlas rebake.

## Data and source

The original benchmarks predate the unified project. The integrated showcase keeps a roughly 1.69 MiB lantern atlas available when switching to the street. Remeasure memory on the current build before comparing it with the older figures.

| Experiment | Measurements |
| --- | --- |
| 13 · Lanterns | [Equal-triangle benchmark](Results/13/ParityBench.csv) · [Per-frame counts](Results/13/ParityFaces.csv) · [Image differences](Results/13/ParityQuality.csv) |
| 14.0 · Valley | [Four workloads](Results/14.0/Bench.csv) · [Frame data](Results/14.0/Frames.csv) |
| 14.1 · Stress test | [Scaling results](Results/14.1/Bench.csv) · [Frame data](Results/14.1/Frames.csv) |
| 14.2 – 14.3 · Skyline | [Sky gaps and hysteresis](Results/14.3/README.md) · [Frame data](Results/14.3/Frames.csv) |
| 14.4 · Ridge visibility | [Benchmark](Results/14.4/Bench.csv) · [Frame data](Results/14.4/Frames.csv) · [Brightness reversals](Results/14.4/Flashes.csv) |

| Source | Where to start |
| --- | --- |
| [WebExperiments.cs](Assets/Editor/WebExperiments.cs) | Editor menus, scene checks, WebGL builds and offline packaging |
| [Showcase](Assets/Experiments/Showcase) | `Duel` controls the scenes, `LanternField` draws lanterns and `WebCity` generates the street |
| [Valley140](Assets/Experiments/Valley140) and [Valley141](Assets/Experiments/Valley141) | `ForestRun` controls the camera and load, `ForestField` manages trees and `Scenery` draws the shared environment |
| [Ridge143](Assets/Experiments/Ridge143) | `RidgeVisibility` selects patches along the route. `Ridge.shader` draws overlapping crowns and blends their edges in mode 4. |
| [Web](Web) | Browser controls, timing and performance comparisons |
| [Tools](Tools) and [Results](Results) | Training scripts, reference images and measurements from the earlier studies |

Unity metadata, model data and reference images are included. The [Git ignore rules](.gitignore) keep caches, local builds, recordings and temporary captures out of the source branch.

## Help improve Light Lab

Can we preserve a sliver of sky between distant trees? Can we avoid rebuilding a mesh when the camera turns back? Can a half-pixel line move smoothly without getting thicker?

[Open an issue](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/issues/new/choose) with a camera position, a short clip or a result from your hardware. Reports where native Unity wins are especially useful. For a code change, describe the scene, what you held constant and where image quality or performance got worse. See the [contribution guide](CONTRIBUTING.md) or [browse pull requests](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/pulls).

Released under the [MIT license](LICENSE). Install Unity and its platform modules separately.
