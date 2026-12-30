# Ridge study · 14.2 and 14.3

How much sky can a merged canopy preserve without adding tree triangles? When the camera moves, does the same patch keep switching back and forth?

![Original canopy, protected skyline and individual trees at the centre view](Comparison.png)

The three crops show the same camera at rest. The third is a reference drawn separately for validation. Hysteresis affects the moving sequence, so use the frame trace to study switching.

## Run the experiment

The [14.4 study](../14.4/README.md) retains all three modes. Choose **Light Lab → 14.2 - 14.4 - Ridge visibility** in Unity 2022.3.62f3. For the WebGL benchmark, choose **Light Lab → WebGL → Build 14.2 - 14.4 - Ridge**. Open `Builds/Ridge144/index.html` in a WebGL 2 browser. The standalone page and ZIP embed their own player. Use the language link for Chinese.

- **1 / 2 / 3** select the original merge, gap protection or hysteresis. **4** selects the new occlusion mode. **T** cycles all four.
- **Space** pauses. The web slider scrubs the camera. **R** returns to the centre. **F** marks the skyline in amber and additional tree overlaps in turquoise in mode 4.
- Use the density selector on the web or the arrow keys in Unity. **Benchmark** runs all four modes. The historical data below covers the first three. Keep the tab visible at a fixed size. **Save data** exports JSON.

## What changes

[RidgeRun](../../Assets/Experiments/Ridge143/RidgeRun.cs) moves an off-axis perspective camera along X. [RidgeField](../../Assets/Experiments/Ridge143/RidgeField.cs) uses the [14.1 stand generator](../../Assets/Experiments/Valley141/ForestField.cs) and hill function. The strip spans columns 18–29 and rows 17–19 of the 32 × 32 inventory. The 50k, 100k and 500k full-map presets yield 1,758, 3,515 and 17,579 trees here. Each 40 m plot contains sixteen 10 m patches plus one independent landmark. All three live modes use the same mesh of 612 cards, or 1,224 tree triangles. Terrain and sky are shared.

| Mode in CSV | Rendering rule |
| --- | --- |
| 0 · Original merge | Use the far canopy shape from 14.1, with the same tall tree, group centre and width rule. |
| 1 · Protect gaps | Store 32 normalized top heights per patch at the centre camera. At runtime, project the merged and fitted outlines onto two one-dimensional horizons sampled across up to 768 columns. Use the fitted outline if either comes within 1 vertical screen pixel of its horizon. |
| 2 · Hysteresis | Enter at 1 px. Leave only when both distances exceed 3 px. Keep a bit of state for each patch, with no accumulation of previous image colors. |

The [shader](../../Assets/Experiments/Ridge143/Ridge.shader) reads one state strip and a linearly filtered R8 height atlas. Each patch has a slot even while inactive. The atlas and state strip contain 19,584 and 612 bytes respectively before alignment, CPU tables and copies. State uploads are skipped when the selection is unchanged. The individual tree mesh is built on demand for the separate reference pass.

## Measurements

[Summary](Bench.csv) · [2,160 timed frames](Frames.csv) · [Web benchmark](../../Web/Ridge143/app.js)

One local run per density on Windows, headless Chrome 159.0.8154.113, AMD Radeon RX 6900 XT via ANGLE D3D11, 1280 × 720 drawing buffer, Unity WebGL 2. Density increased within one instance. Each mode warmed up for 30 frames. Its 240 measured positions start at −36 m, advance 0.6 m per step to +36 m, then return to −35.4 m. Playback uses a gentler sinusoidal motion. Modes run in the same order as the table. These are measurements of the isolated ridge, with fixed lighting and no wind. They do not measure throughput in the complete 14.1 valley.

| Trees | Original blocked area | Protected | Hysteresis | Immediate reversals, protected → hysteresis | Selection ms, hysteresis |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1,758 | 68.11% | 12.68% | 11.56% | 176 → 82 | 0.133 |
| 3,515 | 75.02% | 11.81% | 11.38% | 139 → 74 | 0.213 |
| 17,579 | 57.31% | 11.56% | 11.43% | 172 → 95 | 0.258 |

- **ms / p95 / fps** use browser frame intervals. **gpu** is asynchronous camera rendering time in milliseconds from EXT_disjoint_timer_query_webgl2. All nine rows had 240 valid samples. Near 60 FPS the differences in average FPS are too small to rank the modes. **selection** is average CPU time inside the selection routine including state upload submission. Individual CPU samples have coarse timer resolution.
- **heap** is the mean of periodic used WebAssembly heap readings in MiB. All modes share allocations. Browser memory and VRAM are excluded. Prior densities can leave cached allocations. These numbers cannot isolate the extra memory attributable to a mode.
- **active** counts selected patches on average. **changes** counts state changes per step, excluding initialization. **reversals** counts per-patch A–B–A events over the trip. It measures switching decisions. Visible flicker also depends on how much the silhouettes differ.
- In separate unlit passes the player reads the uppermost terrain or tree pixel per column. For a reference column, the lower of the two peaks within 8 px left and right defines a gap if at least one pixel higher. **blocked** is the fraction of all such gap area covered by the approximation, in percent. Exclude 8 columns on each side. **extra** measures excess sky in pixels per column. **mae** is mean absolute height error. **delta** is the mean absolute change in signed height error between adjacent positions, measured at fixed screen columns. It includes spatial misalignment during motion. Reading pixels happens after timing.
- A single height cannot represent holes inside a crown. Profiles are anchored at the centre and never refreshed. Strong parallax, unrestricted turns, wind and transitions from nearby geometry remain untested. The next comparison should isolate the cost and visible jump of refreshing those profiles.
