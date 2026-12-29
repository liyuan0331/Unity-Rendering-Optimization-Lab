# Which details should a renderer keep?

English · [简体中文](Rendering.zh-CN.md) · [Light Lab](../README.md) · [Experiment notes](../Research.md)

A painter can leave out thousands of leaves. Leave out one gap between two crowns, though, and the shape of the forest changes. Light Lab turns that observation into a set of small experiments. Each one asks what we can afford to approximate, how we can tell when it fails, and whether it saves enough time or memory to matter.

| Scene | Preserve | Try to reduce | Watch for |
| --- | --- | --- | --- |
| A moving shadow | Contact, direction and penumbra | Repeated visibility tests against stationary buildings | A brightness jump as the light clears a roof |
| A half-pixel cable | Center position, brightness and continuity | Subpixel samples | Gaps or an overly thick gray line |
| A night skyline | Distinct nearby windows and the distant pattern of light | Outlining each distant window | Rows of lights flickering together |
| Sky lanterns | Paper texture nearby and independent motion at a distance | Per-object state and CPU updates | Synchronized motion or halos showing through a foreground lantern |
| A smoking car | Soft density changes and a crisp car silhouette | Drawing empty regions of the smoke layer | A clipped plume or smoke in front of a window |
| A forest | Skyline, gaps, foliage color and wind | Individual distant trees and idle meshes | Crowns merging too early or meshes rebuilding on every turn |

These are separate studies. The WebGL demos use selected techniques from the project. They do not run the neural lighting models from the earlier scenes.

## 01–10 · Where should the next lighting sample go?

Open the [Cornell box](../Assets/01_CornellBox.unity) and compare direct lighting with a bounce. On an open stretch of wall, nearby points can receive similar reflected light. Corners, contact points and material boundaries can change much faster.

![Direct light and bounce lighting from the same camera](../Results/01_Direct_vs_Bounce.png)

Experiments 02–04 hold the sample budget fixed and change the placement of samples. Experiments 05–06 compare predicting a color at one point with estimating how it changes over a region. Experiments 07–10 introduce moving lights, reusable surface illumination and camera motion. Interpolation needs to respect surface identity. Two surfaces can be neighbors on screen and several meters apart in the scene.

**Where does machine learning help?** In 05, the [training script](../Tools/train_points.py) fits a small fully connected network to features that include position, normal, reflectance, the light and nearby geometry. The [inference shader](../Assets/PointLighting.hlsl) estimates bounce lighting at chosen points. A separate reconstruction step fills the gaps. To test generalization, use geometry and light positions outside the training set.

## 11 · Why does a plausible still image flicker in motion?

A roof edge can cross several fixed light samples at once. A small region of a red wall suddenly goes from bright to dark even when the average error across the frame is low. A second failure was more fundamental. The early stress scene was still computing shadows from hidden test objects. See the [shadow audit](../Results/10.1B/ShadowAudit/README.md).

- **11.0** derives features from the buildings that actually cast shadows, then estimates soft shadows. [Matched images](../Results/11/Comparison.png)
- **11.1** blends estimates from a 3 × 3 neighborhood of light positions. The receiving point stays fixed, so the interpolation does not mix a wall with the building next to it. [CityBlend.cs](../Assets/CityBlend.cs)
- **11.2** caches visibility for static geometry and integrates contributions over the current area light. A light that jumps can use the new footprint immediately. [CityVisibility.compute](../Assets/CityVisibility.compute)
- **11.3** draws the moving car shadow separately and reuses the stationary buildings’ contribution. [RoadShadow.cs](../Assets/RoadShadow.cs)

Test two motions. Move the light slowly to expose discontinuities. Then jump it to the other side and inspect the first frame for a lingering shadow. A slow sweep alone can hide a delay.

## 12 · How can a line move less than one pixel?

If a sample only checks whether a projected cable hits the pixel center, a tiny shift can make part of the cable disappear. The [12.3 stroke shader](../Assets/Stroke.shader) walks along the dominant screen axis of a line with known endpoints. It distributes intensity between neighboring pixels using a quadratic B-spline. Small shifts in the line center produce small changes in neighboring weights. This experiment uses only the current frame.

![Bridge cables and subpixel motion](../Results/12.3/Comparison.png)

A stable single line can still turn into a dark mass when hundreds of lines overlap. Version 12.4 compensates for overlap. Version 12.5 treats the distant pattern as a group. Version 12.6 assigns stable weights to bright windows and handles horizontal and vertical shrinkage separately. See the [window profiles](../Results/12.6/Comparison.png).

Track the line center, total local intensity and contrast together. A blurred image may score well on frame-to-frame change while losing the feature we wanted to keep. Compare the motion sequence against a high-sample reference.

## 13 · How much work can similar objects share?

### Lantern motion

[Duel.cs](../Assets/Experiments/Showcase/Duel.cs) selects the scene, workload and rendering path. [LanternField.SetPose](../Assets/Experiments/Showcase/LanternField.cs) updates the lanterns.

| Step | Native Unity LOD | Light Lab |
| --- | --- | --- |
| Select geometry | One LODGroup per lantern. The most distant level can use four triangles. | Keep individual nearby lanterns. Group a patch only if the entire patch stays distant enough. |
| Update motion | Update the position and rotation of each lantern. | Share motion parameters across 64 distant lanterns. Derive individual poses from the patch ID, lantern ID and wind on the GPU. |
| Retain state | Keep the lantern hierarchy and renderers alive. | Store group data for distant lanterns and reuse geometry and the paper atlas. |
| Compare | Use matching counts and times. | Verify body triangles and halo counts, then measure image differences. |

See [Patch.cginc](../Assets/Experiments/Showcase/Shaders/Patch.cginc) for pose generation and [LampAtlas.cs](../Assets/Experiments/Showcase/LampAtlas.cs) for the baked views. Each distant lantern still costs GPU work and screen coverage. If a player can collect, damage or move one specific lantern, its persistent state must survive the transition.

In the original [10,240-lantern test](../Results/13/ParityBench.csv), both paths averaged 956,158 body triangles per frame. Check [frame-by-frame counts](../Results/13/ParityFaces.csv) alongside [pixel differences](../Results/13/ParityQuality.csv). Matching geometry controls one variable. Materials, halos and shading can still differ.

### Car windows and smoke

Car windows have sharp boundaries. The trailing plume changes more gradually. Keep the vehicle and buildings on the main target and adapt the sampling density of separate effect layers.

- **Point lights.** The baseline uses individual Unity lights. [RoadLight.shader](../Assets/Experiments/Showcase/Shaders/RoadLight.shader) derives light positions and approximates attenuation on the wet road. Extending this to arbitrary moving receivers would require additional material and visibility handling.
- **Smoke.** Reuse particle geometry, bound the plume in the camera view, and restore its screen position during composition. If the bound cannot be guaranteed, use the full layer width. See `MistWidth`, `RenderMist` and `OnPostRender` in [Duel.cs](../Assets/Experiments/Showcase/Duel.cs). Check coverage, clipping and occlusion by the car.

## 14 · When should the renderer forget?

[ForestRun](../Assets/Experiments/Valley141/ForestRun.cs) updates the camera and load. [Scenery](../Assets/Experiments/Valley141/Scenery.cs) draws the shared surroundings. [ForestField](../Assets/Experiments/Valley141/ForestField.cs) decides how to represent each plot.

1. **Generate plots.** Each 40 m square uses one of 12 repeatable forest templates. First test tiles of 8 × 8 plots, then check the range and frustum of individual plots.
2. **Hold geometry constant.** The Unity path uses native LODGroups per plot and instanced materials. The grouped path submits matching meshes from visible plots together. This pair helps isolate the cost of managing objects and submitting draws.
3. **Change the distant representation.** Divide each plot into 4 × 4 patches. Weight foliage colors by tree height and crown width. Tall trees contribute to the silhouette, and the landmark tree stays separate. This keeps one tall tree from determining the color of an entire patch.
4. **Blend the boundary.** Canvas height, visible tree count, map scale and detail budget inform the merge distance. Near and medium levels briefly overlap. The far transition spans 110 m in [Grove.shader](../Assets/Experiments/Valley141/Shaders/Grove.shader).
5. **Leave room for a U-turn.** In 14.1, nearby shadows are prepared within 117 m and their cached data is dropped beyond 155 m. Unused meshes can be reclaimed after 150 frames, except levels required by native LOD. That delay represents a different amount of time at each frame rate.

Count mesh builds and releases, watch frame intervals on the return trip, and track used heap. Deleting an object does not guarantee an immediate drop to the startup heap reading. Use separate players to compare renderers. For a cache test, drive out and back in the same player. The [14.1 trace](../Results/14.1/Frames.csv) records the view, cumulative builds, evictions and resident meshes.

## Open questions

- Can we preserve small gaps in the skyline by considering screen-space separation as well as fixed plot boundaries?
- Can a pair of short trees form a landmark worth keeping even if neither is tall?
- How little state is needed to preserve individual damage and growth across repeated templates?
- Could a small model predict the visible cost of merging a crown? Test on unseen routes and include inference, data preparation and GPU memory in the cost.

The [contribution guide](../CONTRIBUTING.md) suggests three starting experiments. A camera position that breaks an assumption is a useful result.
