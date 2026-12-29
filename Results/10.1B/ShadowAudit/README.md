# 10.1B · Why was the red wall so dark?

English · [简体中文](README.zh-CN.md) · [Research notes](../../../Research.md)

[Occluder comparison](Comparison.png) · [Unity shadow toggle](Unity.png) · [Linear direct-light measurements](metrics.csv)

## Finding

The large dark patch came from the box in the earlier test scene. The hundred buildings cast a much smaller shadow lower down, near the buildings. In the marked region, the old model and the box-only reference removed almost the same amount of direct light.

| Occluders | Direct light lost in the crop |
| --- | ---: |
| [Model under test](Current.png) | 97.27% |
| [Unity with the original box](Block.png) | 97.37% |
| [Unity with the sphere](Sphere.png) | 0.00% |
| [Unity with both original objects](OldObjects.png) | 97.41% |
| [Unity with the visible buildings](Area.png) | 0.88% |

After forcing a refresh, [hiding the buildings](Hidden.png) and [keeping them visible](Current.png) yielded identical RGB values at all 439,755 shared visible pixels of the left wall. [Restoring the original room](Room.png) shows how the patch lines up with the box.

## How to read the images

The screenshot was matched at 1430 × 1179 with a 47° vertical field of view, position (0.76474, 1.63500, −2.22828), Euler angles (9.1083°, −21.23554°, 0°) and light phase 0.2625. The 12,000-pixel crop covers x = 315–464 and y = 735–814 inclusive, from the top left. The largest channel difference from the original capture in this region was 1/255.

Unity 2022.3.62f3 used the built-in forward path, D3D11 and Standard materials. The first test used a real-time point light near the panel center with [shadows off](UnityPointOff.png) and [on](UnityPoint.png). The buildings received outward normals and a uniform gray material. Compare shadow positions here, since the material and light intensity differ from the learned model.

For the area-light test, point samples covered a 0.82 × 0.66 panel centered near (0.418705, 1.998, −0.077881). Unity shadow maps provided visibility for each position. The test replaced only the room surfaces’ direct term, keeping the original angular factors, distance attenuation, indirect light, tone mapping and building colors. The buildings stayed visible as the set of occluders changed.

Loss is one minus the ratio of summed linear direct light in the crop to the [unoccluded reference](Free.png), before tone mapping. The box and building tests used 24 × 24 positions. Sphere, combined and repeat tests used 12 × 12. The two building measurements were 0.884% and [0.877%](Area12.png). The model used the direct channel of its original lighting atlas.

The [unshadowed](UnityStandardOff.png) and [shadowed](UnityStandardOn.png) Standard material images average 16 × 16 separate light positions. These offline checks do not measure real-time performance.

## Code path and follow-up

1. [StressStudy.Select](../../../Assets/StressStudy.cs#L46) hid the old objects with `Renderer.enabled` and displayed the combined buildings.
2. [NativeLighting.Paint](../../../Assets/NativeLighting.cs#L74) did not invalidate the cache for this change. Even a forced refresh left [BoxStudy.UploadScene](../../../Assets/BoxStudy.cs#L71) uploading the old box and sphere.
3. [SurfaceDirect.shadowFeatures](../../../Assets/SurfaceDirect.hlsl#L52) used only those two occluders. [WalkShade](../../../Assets/SurfaceLighting.hlsl#L43) wrote the inferred direct term to the atlas. [StressSurface](../../../Assets/StressSurface.shader#L31) drew the buildings without supplying their occlusion to the room lighting pass.

This audit was isolated from the rendering code. The later [11.0 study](../../../Assets/11_City.unity) supplied actual building heights. When testing a change, switch between the room and both city loads, move the light, and check that the old shadow disappears while the new shadow follows the buildings.
