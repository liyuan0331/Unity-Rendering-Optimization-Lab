# Light Lab research notes · Experiments 01–12.6

English · [完整中文实验记录](Research.zh-CN.md) · [Project home](README.md) · [Rendering guide](Docs/Rendering.md)

The WebGL demos grew out of three questions. Where does a lighting sample matter most? What makes a plausible shadow jump? When does a line become too fine to draw individually?

This English field guide covers all 23 early experiments. Each entry points to source, an image or the measurements that distinguish it from its predecessor. The [full Chinese notebook](Research.zh-CN.md) preserves the original protocols, tables and observations. Historical captures, data headers and editor annotations retain their original labels.

## Start here

Use Unity 2022.3.62f3 with the built-in pipeline and a GPU that supports compute shaders. Open the **Light Lab** menu. For 02–06 use the comparison windows to inspect the images already in the repository. Export commands regenerate local results and may replace files. In playable scenes, click the Game view before using the keyboard. For pixel-level tests, set the view scale to 1×.

## 01–06 · Predicting indirect light

| Study | Question and test | Evidence |
| --- | --- | --- |
| [01 · Cornell box](Assets/01_CornellBox.unity) | Toggle direct light and one diffuse bounce with Space. Watch color transfer to the white wall as samples accumulate. | [Side by side](Results/01_Direct_vs_Bounce.png) |
| 02 · Region count | Reconstruct the indirect component from regions. Inspect the base of the sphere at different sample budgets. | [Comparison](Results/02_Regions.png) · [Metrics](Results/02/metrics.csv) |
| 03 · Adaptive allocation | At a fixed 128-region budget, compare uniform, fitted, locally moved and adaptive centers. Then compare a larger fixed budget. | [Placement](Results/03_Adaptive.png) · [Centers](Results/03/sites.csv) |
| 04 · Placement before tracing | Use geometry, materials and direct light to choose centers before evaluating the bounce. Compare against placements that already know the reference. | [Comparison](Results/04_Placement.png) · [Validation](Results/04/validation.csv) |
| [05 · Learned bounce](Tools/train_points.py) | A small fully connected model predicts the indirect term at selected points. Compare sparse reconstruction and dense inference on the original scene and a variant. | [Images](Results/05_Neural.png) · [Cases](Results/05/cases.csv) · [Variant](Results/05/Variant/metrics.csv) |
| [06 · Regional gradients](Tools/train_regions.py) | Predict variation inside each region. Disable the gradient to isolate the effect of spatial change. | [Images](Results/06_Regional.png) · [Training](Results/06/training.csv) · [Metrics](Results/06/metrics.csv) |

For a useful control, inspect a flat patch, a contact point and a colored corner at the same sample count. Compare the indirect component on its own. Bright direct lighting can mask errors in the bounce.

## 07–10.1B · Motion, surfaces and edges

| Study | What changed | Evidence |
| --- | --- | --- |
| 07 · Moving light and sphere | Evaluate the region model while the light and occluder move. GPU timings cover the measured pass, excluding editor UI and readback. | [GPU samples](Results/07/gpu_single.csv) · [Quality](Results/07/quality.csv) |
| [08 · Surface lighting](Assets/SurfaceAtlas.cs) | Compute surface illumination before looking it up from the camera. Inspect gaps between objects near a screen-space overlap. | [Comparison](Results/08/Comparison.png) |
| [09 · Camera walk](Assets/WalkPath.cs) | Reuse surface lighting while changing the viewpoint. Check newly revealed areas. | [Start](Results/09/frame000.png) · [Later view](Results/09/frame420.png) |
| [10 · Native Game view](Assets/10_Native.unity) | Run the method on scene geometry. Compare normals, direct light and the full result in the Unity Game view. | [Split](Results/10/Split.png) · [Normals](Results/10/Normals.png) |
| [10.1 · Edge detection](Assets/10_1_Edges.unity) | Inspect silhouettes and gaps using geometry and color cues. Check smooth areas as well as detected edges. | [Overlay](Results/10.1/Comparison.png) · [Gap data](Results/10.1/gap.csv) |
| [10.1B · Stress scenes](Assets/10_1B_Stress.unity) | Test cities, grass, thin rods and wire mesh. A red-wall artifact exposed a mismatch between visible geometry and shadow casters. | [Views](Results/10.1B/Comparison.png) · [Shadow audit](Results/10.1B/ShadowAudit/README.md) |

The shadow audit changed the next experiment. With the visible buildings alone, the measured loss in a wall crop was about 0.88%. The old model predicted about 97%. Refreshing a cache could not supply geometry that was missing from the lighting inputs.

## 11–11.3 · Shadows that follow the scene

| Study | What to look for | Evidence |
| --- | --- | --- |
| [11.0 · Building shadows](Assets/11_City.unity) | Use the actual building height field and a learned estimate of the soft shadow. Compare with a coarse solution and a high-sample reference. | [Crop](Results/11/Detail.png) · [Quality](Results/11/quality.csv) |
| [11.1 · Continuous motion](Assets/11_1_Continuous.unity) | Move the light slowly across a rooftop. Blend neighboring light positions at the same receiving point. Inspect the red wall frame by frame. | [Comparison](Results/11.1/Comparison.png) · [Wall samples](Results/11.1/wall.csv) |
| [11.2 · Light jumps](Assets/11_2_Jump.unity) | Move the light abruptly. Reuse visibility for stationary geometry and apply the new light footprint immediately. Check the first new frame and its cost. | [Before and after](Results/11.2/Comparison.png) · [Jump trace](Results/11.2/instant.csv) |
| [11.3 · Moving car](Assets/11_3_Traffic.unity) | Keep stationary building visibility separate from the car shadow. Inspect the road the car just left. | [Car](Results/11.3/Cab.png) · [Timing](Results/11.3/timing.csv) |

Use both a slow sweep and a jump. One exposes discontinuities. The other reveals any delay that a smoother image may conceal.

## 12–12.6 · Subpixel stability

| Study | What to look for | Evidence |
| --- | --- | --- |
| [12.0 · Canvas](Assets/12_Canvas.unity) | Project geometry onto the image and reconstruct edge coverage. Compare the wheel, windows and distant skyline. | [Images](Results/12.0/Comparison.png) · [Quality](Results/12.0/quality.csv) |
| [12.1 · Flicker](Assets/12_1_Flicker.unity) | Find regions with repeated changes over a motion sequence. Check silhouettes and moving shadows separately. | [Heat map](Results/12.1/Taxi_Canvas_Heat.png) · [Frames](Results/12.1/frames.csv) |
| [12.2 · Stable decisions](Assets/12_2_Steady.unity) | Use relative depth to resolve competing edge estimates within one frame. Compare uncertain boundaries with clear occlusions. | [Images](Results/12.2/Comparison.png) · [Frames](Results/12.2/frames.csv) |
| [12.3 · Continuous strokes](Assets/12_3_Stroke.unity) | Shift a half-pixel line by 1/32 pixel per step. Compare center tracking, width and brightness against MSAA and coverage integration. | [Bridge](Results/12.3/Comparison.png) · [Profiles](Results/12.3/profiles.csv) · [Occlusion](Results/12.3/occlusion.csv) |
| [12.4 · Dense detail](Assets/12_4_Dense.unity) | Compare isolated strokes and overlap compensation on increasingly dense rods and wire mesh. Look for accumulated darkening. | [Images](Results/12.4/Comparison.png) · [Frames](Results/12.4/frames.csv) |
| [12.5 · Groups](Assets/12_5_Groups.unity) | Pull away and return. Observe when individual wires or windows become a texture, and whether that transition reverses smoothly. | [Images](Results/12.5/Comparison.png) · [Transition frames](Results/12.5/cuts.csv) |
| [12.6 · Bright windows](Assets/12_6_Accents.unity) | Assign stable importance to windows and handle horizontal and vertical shrinkage separately. Compare the same bright window during small camera motions. | [Profiles](Results/12.6/Comparison.png) · [Window samples](Results/12.6/scan.csv) |

### Reproduce a line test

Open 12.3. Press **F1** for a vertical line, **F2** for an oblique line, **F3** for rotation or **F4** for the bridge. Press **6** for a split view and **R** to reset. Inspect a sequence of small shifts, then check the line where it crosses the tower. A line can have a stable center and still lose contrast.

### Read the results in context

- Compare timings only when the hardware, viewport, workload and measured section match. Offline reference rendering and editor capture time are separate from the measured GPU passes.
- Inspect local crops alongside whole-frame errors. Fine wire can occupy too few pixels to change the average appreciably.
- Separate a reduction in flicker from a reduction in contrast. A method can improve a static comparison and still look worse during motion.

For the later lantern, street and forest studies, see the [WebGL experiments](README.md) and [rendering guide](Docs/Rendering.md).
