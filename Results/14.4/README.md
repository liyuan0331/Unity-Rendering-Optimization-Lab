# Ridge visibility · 14.4

A tree can keep its own outline against the sky and still hide a bright tree behind it. This experiment measures which tree patch stays in front as the camera moves. It also checks for short brightness reversals inside the forest.

![Three aligned frames from the medium forest, with a disappearing crown in the upper middle frame](Comparison.png)

The top row shows 14.3. The lower row shows 14.4. The crops follow the same part of the ridge at one pixel per frame, enlarged 2×. [Frames 62–64](Interior/Comparison.png) show an example inside the forest.

## Reproduce

Open **Light Lab → 14.2 - 14.4 - Ridge visibility** in Unity 2022.3.62f3. For the browser, choose **Light Lab → WebGL → Build 14.2 - 14.4 - Ridge** and open `Builds/Ridge144/index.html`. The [existing scene](../../Assets/14_3_Ridge.unity) and [Web template](../../Web/Ridge143/) still use their original paths.

Use **3** for hysteresis and **4** for occlusion protection. Press **F** to see skyline patches in amber and additional overlapping patches in turquoise. **Space** pauses motion. Drag the slider or press **R** to return to the centre. Run **Benchmark** with a fixed, visible window. Save data exports timings, mask errors and flash counts. The drawing buffer size appears in the report.

## What changed

1. [RidgeRun](../../Assets/Experiments/Ridge143/RidgeRun.cs) moves the original camera ±36 m. All four modes share a single forest mesh with 612 cards and 1,224 triangles. The camera never turns, so one back-to-front order suffices for all frames.
2. [RidgeField](../../Assets/Experiments/Ridge143/RidgeField.cs) still bakes 32 top heights per patch at the centre. [RidgeVisibility](../../Assets/Experiments/Ridge143/RidgeVisibility.cs) checks 13 views spaced 6 m apart. It keeps the union of skyline candidates within 1 px at a reference width of 1,280. Two temporary 320 × 128 grids estimate which patch is visible with just those profiles or with all profiles fitted. Both use 8 m terrain slices.
3. If two different tree patches own a cell, the nearer patch gets a vote weighted by estimated colour and brightness contrast. A score of 18 in any view adds a patch to the protected set. This threshold is experimental. The two grids use 160 KiB of temporary array data. The cached route adds 612 bytes of flags plus bookkeeping, independent of the number of trees in the plots.
4. [Ridge.shader](../../Assets/Experiments/Ridge143/Ridge.shader) estimates pixel coverage from the centre and sides of a protected crown, then blends its boundary with the layer behind it. Colour transitions within a pixel also mix adjacent paint cells. The scene uses no image history or neural inference. The three older modes keep their hard cutouts.

## Measurements

[Summary](Bench.csv) · [2,880 timed frames](Frames.csv) · [2,490 three-frame checks](Flashes.csv) · [Benchmark implementation](../../Web/Ridge143/app.js)

One local WebGL 2 run per density on Windows in headless Chrome with AMD Radeon RX 6900 XT via ANGLE D3D11. The drawing buffer was 1280 × 720. The same browser instance ran medium, sparse and dense in that order. CSV modes 0–3 correspond to keys 1–4. The first three modes are described in [14.3](../14.3/README.md).

| Trees | Foreground error, 14.3 | Fixed skyline alone | 14.4 | Flash pixels, 14.3 → 14.4 | Worst frame | GPU ms | Plan ms |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 1,758 | 37.69% | 32.26% | 22.08% | 42,676 → 0 | 977 → 0 | 0.191 → 0.272 | 8 |
| 3,515 | 31.28% | 29.44% | 15.91% | 28,906 → 0 | 410 → 0 | 0.208 → 0.272 | 11 |
| 17,579 | 24.99% | 23.97% | 17.22% | 8,876 → 0 | 237 → 0 | 0.227 → 0.339 | 10 |

- **Timing.** Each mode warms up for 30 frames before 240 measurements on the 0.6 m folded path. GPU timings use asynchronous timer queries. All four modes ran near 60 FPS. The browser clock is coarse for CPU selection. Plan time covers a one-time analysis on first use per density, outside steady-state timing. Used WebAssembly heap is shared across modes and excludes browser and GPU allocations. It cannot establish independent memory savings.
- **Foreground error.** Test 25 independent viewpoints spaced 3 m apart. Assign each individual reference tree the ID of its patch. For pixels covered by a reference tree, count the fraction showing another patch, terrain or sky. This ignores differences within a patch and excess trees over reference sky. The matched position resets the hysteresis state, so modes 1 and 2 have identical foreground results here. The fixed skyline control isolates the contribution of the overlap test. These ID and skyline passes use hard masks to compare geometry before edge blending.
- **Flashes.** After timing, move horizontally by one screen pixel at 740 m depth for 417 positions. Compare 415 consecutive triples over rows 160–479, ignoring 8 columns on each side. Align the three images at that depth. Count a pixel if its middle luma differs from both neighbours by at least 40/255 and the neighbours differ by at most 15/255. The medium forest had 410 and 393 such pixels in frames 63 and 164, respectively, and zero in both frames under mode 4. A separate reverse sweep at 1920 × 1080 with 625 positions yielded 161,505 pixel events for 14.3 and zero for 14.4.
- **Limits.** This detector can miss subtle shimmer, longer changes and other speeds. Parallax can also trigger it. Fixed selections remove state reversals on this route. They cannot guarantee stable arbitrary camera movement, moving foliage or other devices. More sky can show through in some places. Medium excess sky rose from 1.58 to 1.61 px per column even though the share of blocked sky gaps fell from 11.38% to 9.78%. The full valley has not been evaluated with this rule.
