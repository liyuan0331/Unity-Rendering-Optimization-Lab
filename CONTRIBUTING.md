# Help improve Light Lab

English · [简体中文](CONTRIBUTING.zh-CN.md) · [Project home](README.md) · [Rendering guide](Docs/Rendering.md) · [Research notes](Research.md)

A reproducible counterexample is a useful contribution. If native Unity runs faster on your device, or if a tree shadow disappears when you turn around, a scene and a few steps are enough to start a discussion. Issues and pull requests in either English or Chinese are welcome.

[Report a visual or performance issue](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/issues/new?template=observation.md) · [Suggest an experiment](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/issues/new?template=experiment.md)

## Three experiments you can try

### 1 · Keep the sky between two trees

Open the [forest stress test](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley-stress/). Select **Forest** or **Bridge** and leave the automatic tour by moving the camera. Hold your direction and viewport size steady. Approach a gap in the skyline and then reverse. Compare **Grouped** and **Adaptive** along that path.

Try retaining one extra crown only in patches with large height or color variation. Start in `Stand.Describe` in [ForestField.cs](Assets/Experiments/Valley141/ForestField.cs). Compare how much sky remains visible in the same crop and how abruptly it changes. Record the added triangles and GPU time, including views where the change makes the result worse.

### 2 · Keep just enough geometry for a U-turn

Repeatedly enter and leave the same area. Record the first approach, the immediate return and the return after a long absence separately. Change one variable, such as using elapsed time instead of a fixed idle frame count.

Inspect `Stand.Trim`, `ShadowPlot` and `Render` in [ForestField.cs](Assets/Experiments/Valley141/ForestField.cs). Compare the slowest frame, P95 frame interval, mesh rebuilds, resident meshes and used heap. Report both the improvement and the cost if a shorter stall comes with a growing cache. See the [sample frame log](Results/14.1/Frames.csv).

### 3 · Keep a half-pixel line continuous without widening it

In Unity choose **Light Lab → 12.3 - Continuous strokes**. In the Game view, press **F1** for a moving vertical line, **6** for the split comparison and **R** to reset. Each step shifts the line by 1/32 pixel. Use **F4** for a second check where cables meet the bridge tower.

Start in [Stroke.shader](Assets/Stroke.shader) and [StrokeStudy.cs](Assets/StrokeStudy.cs). Track the line center, brightness oscillation and apparent width. Check intersections and partial occlusion as well. See the [reference curves](Results/12.3/Comparison.png).

## Make a fair comparison

1. Record the commit, OS, GPU, Unity or browser version and viewport dimensions. Include the device model if you are testing a phone.
2. Keep the scene, camera route, view distance, count, detail budget and speed fixed. Start with a baseline. Describe changes to sample density, shadows or visible content.
3. For **lanterns**, check both the visible load and body triangles. For **trees**, compare native LOD with grouping first to isolate object management. Then compare grouping with adaptive rendering to test distant geometry. Optimized native Unity baselines are welcome.
4. Use **Benchmark** in the foreground. In 14.1 each mode runs the same 120-frame route twice in its own player. Separate the first pass from the repeat pass. If possible, run three times and name the statistic you report.
5. Mark missing GPU readings as unavailable. When both paths hit the refresh limit, frame rates alone can hide a difference. Report WebAssembly heap, browser process memory and VRAM separately.
6. Include a matched frame or a short clip with the region of interest marked. Crop out names, private paths and unrelated windows.

Share what you can reproduce. A bug report does not need a full benchmark.

## Send a pull request

Create a branch from `main`. Keep each change focused on one hypothesis. Explain which scenes it affects, what changed and where it might hurt image quality or performance. Include the matching `.meta` files for Unity assets. Leave local players, caches and recordings out of the source branch.

- Play, exit and reopen the changed scene. For shared shaders, check an older scene that uses the same code.
- For web changes, build the relevant demo and test its standalone file. Verify the default English UI and the Chinese UI with `?lang=zh`. Keep editor and WebGL timings separate.
- Run the [batch command](README.md) with `WebExperiments.Validate` for script and serialized reference checks. Run the scene to check actual visuals and performance.

If the improvement applies to only one workload or you could not test on mobile, say so. Light Lab uses the [MIT license](LICENSE).
