# Unity 渲染性能优化实验室

**羽安自适应渲染 · Light Lab**

当前重点是 Unity WebGL 性能优化，长期研究如何根据视觉重要性分配渲染预算。

[English](README.md) · 简体中文 · [演示目录](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/?lang=zh) · [参与优化](CONTRIBUTING.zh-CN.md)

| 直接在线体验 | 观察重点 |
| --- | --- |
| [**13 · 天灯与街景**](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/lanterns/?lang=zh) | 一万盏天灯的运动、夜间动态点光和车尾烟雾 |
| [**14.0 · 山谷公路**](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley/?lang=zh) | 沿红桥穿过森林，对照三种绘制方式，最多 50 万棵 |
| [**14.1 · 森林压力测试**](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley-stress/?lang=zh) | 放大地图到 3,200 万棵，比较帧间隔、GPU 时间和已用堆 |

上方链接直接进入中文演示。打开「说明」可切换到英文。点击链接即可在浏览器中运行，无需安装 Unity 或下载压缩包。建议使用开启硬件加速的近期 Chrome 或 Edge。按 **T** 切换渲染方式，**空格**暂停。山谷场景按 **1–4** 选镜头，按 **F** 查看分层。高负载测试建议使用桌面设备。

## 我们在研究什么

**三维世界告诉我们画面里有什么，二维画布决定这些细节该怎样呈现。**

画家画一片树林，会仔细勾出路边的树干，在远处用几块颜色交代树林的疏密，在山脊上留下几棵高树的轮廓。摄像机沿公路向前走时，哪一刻应该把色块重新画成一棵棵树？怎样让人看不出切换的瞬间？

Light Lab 是一组 **Unity 与 WebGL 渲染实验**。我们用光照、阴影、细线、天灯和山谷来验证这个想法，记录每种简化节省的时间、占用的内存和损失的画面细节。

[渲染思路与源码导读](Docs/Rendering.zh-CN.md) · [实验记录与原图](Research.zh-CN.md) · [一起优化](CONTRIBUTING.zh-CN.md) · [MIT 许可证](LICENSE)

[![山谷压力测试，沿林道驶向红桥](Docs/Valley141.png)](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/valley-stress/?lang=zh)

## 第一次看，试试这两个镜头

1. **沿林道向红桥走。** 打开 14.1，按 **T** 依次比较三种方式。先看路边树干，再盯着两侧树梢之间露出的天空。按 **F** 看分层，缓慢前后移动，找出树冠突然连成一片的位置。
2. **看一万盏天灯升起。** 打开 13，观察近处的灯纸花纹和远处的灯群。两种方式对足够远的灯都可以用 4 个三角形。即便面数一样，每帧要更新的对象和保存的状态也可以差很多。

欢迎带着反例来。能稳定复现的闪烁、一次切换时的卡顿，或某台设备上没有优势的测试结果，都能帮助我们改进算法。[提交观察或优化想法](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/issues/new/choose)

## 在 Unity 中运行

要研究源码或修改实验，用 Unity Hub 添加包含 `Assets`、`Packages`、`ProjectSettings` 的项目根目录。推荐 Unity **2022.3.62f3**，内置渲染管线。等脚本编译完成，从 **Light Lab** 菜单选择实验。下面的入口会打开对应场景并进入播放模式。停止播放后可切换实验。

| 菜单 | 场景 | 适合观察的细节 |
| --- | --- | --- |
| 14.2 - 14.4 - Ridge visibility | [14_3_Ridge](Assets/14_3_Ridge.unity) | **1 / 2 / 3 / 4** 切换原始合并、空隙保护、滞回稳定和遮挡保护。**空格**暂停，**R** 回中心。第四档按 **F** 看橙色的天际线与青色的树间遮挡。[天际线实验](Results/14.3/README.md) · [遮挡和闪烁实测](Results/14.4/README.md) |
| 14.1 - Forest valley stress test | [14_1_Valley](Assets/14_1_Valley.unity) | 从 1 万到 3,200 万棵。观察远景树冠合并、移动时网格的生成与释放 |
| 14.0 - Forest valley | [14_0_Valley](Assets/14_0_Valley.unity) | [首版山谷](Docs/Valley140.png)，1 万到 50 万棵。比较 Unity LOD、分组和自适应 |
| 13 - Lanterns, lights and smoke | [13_Showcase](Assets/13_Showcase.unity) | 10,240 盏天灯开场，切换动态点光和车尾烟雾 |

点击 Game 视图后按 **T** 切换渲染方式，**↑ / ↓** 调整负载。山谷用 **WASD** 移动，**Q / E** 升降，按住鼠标左键转向，**F** 显示分层。天灯与街景用 **空格** 切换内容。性能面板、自动巡航和对照测试在网页中提供。

山谷在编辑器里从 5 万棵开始。14.1 网页在桌面默认 1,800 万棵，触屏默认 5 万棵。数字表示整张地图的树量。一帧实际提交的三角形还取决于机位、遮挡、视距和渲染方式。建议先在低档验证，再逐步加压。

## 各场景比较什么

[![13 天灯，羽安自适应渲染](Docs/Showcase.png)](https://liyuan0331.github.io/Unity-Rendering-Optimization-Lab/lanterns/?lang=zh)

- **天灯**。两边远景都可用每盏 4 个三角形。原生组由每盏灯的 LODGroup 选级。自适应组让 64 盏远灯共享运动参数，在 GPU 上恢复各自的姿态。可用“过程对比”定格画面，观察几何、分层、着色与合成。
- **动态点光和烟雾**。保留车身与建筑轮廓，分别处理路面光照和局部烟雾。近似衰减、采样频率和烟雾覆盖范围都会影响结果。比较速度时也要检查高光、遮挡和边缘。
- **山谷**。Unity 组按林地块使用 LODGroup，分组模式批量提交相同网格，自适应模式进一步合并远景树冠。三组共用城市、车辆和草地。切换路径时观察林缘和山脊，也可以用“分层”查看近远景边界。
- [**14.4 山脊实验**](Results/14.4/README.md) 研究树丛相互遮挡时的单帧闪烁。观察[第 164 帧](Results/14.4/Comparison.png)里突然变矮的绿色树冠。在 3,515 棵树、720p、417 帧的固定横移测试中，沿途保持同一批精细轮廓并混合边缘后，检测到的亮度回跳从 28,906 像素次降至 0。RX 6900 XT 上的相机 GPU 耗时从 0.21 增至 0.27 毫秒。

网页的“性能对比”在独立播放器里采样。比较时使用相同设备、窗口大小、路线和负载。帧率达到屏幕刷新上限时，也要看每帧耗时和可用的 GPU 计时。已用堆指 WebAssembly 堆，显存和浏览器进程内存另计。截图只记录一次运行。编辑器、网页和不同设备的数字不能直接互推。

## 同样是 60 FPS，还能看出差别吗？

14.0 在 50 万棵档的三条路径都接近 60 FPS。[这组记录](Results/14.0/Bench.csv)很难说明哪一条还有更多余量。14.1 加入 GPU 计时并扩大视距和地图，让我们把两个问题分开看。

| 1,800 万棵档 | 复测 FPS | 平均帧间隔 | 相机 GPU 时间 | WebAssembly 已用堆 | 每帧全场三角形 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Unity 原生 LOD | 37.1 | 26.95 ms | 17.78 ms | 246.75 MiB | 1,918.74 万 |
| 羽安分组 | 60.0 | 16.66 ms | 10.31 ms | 48.84 MiB | 1,918.74 万 |
| 羽安自适应 | 60.0 | 16.67 ms | 3.09 ms | 48.87 MiB | 116.79 万 |

**先看前两行。** 两者按相同的模型和距离分档，提交面数相同。分组路径减少了常驻的 Unity 场景对象，改为按可见地块组织绘制。这一轮主要的堆内存差异就发生在这里。

**再看后两行。** 合并远景树冠后，GPU 绘制时间继续下降，已用堆几乎不变。代价是远处树与树之间的空隙、树梢轮廓和运动可能不同。低密度时，同时绘制两档来平滑切换还可能增加面数。

数据来自整合前的 [14.1 原始记录](Results/14.1/Bench.csv)，Windows、无头 Chrome、RX 6900 XT、1880 × 1103、细节预算 55%。筛选树量为 18,000,000 的九行，每条路径三轮，表中各项分别取中位数。树量指整张地图，GPU 时间只覆盖相机绘制，堆读数不含显存和浏览器进程。原生组也用了分块和实例化。以上数字只描述这组实验，欢迎补充其他设备和更好的原生配置。

## 构建网页

安装同版本的 **WebGL Build Support**。在 **File → Build Settings** 切换到 WebGL，保留项目的 Gzip 压缩设置，关闭 Data Caching 和 Decompression Fallback。选择 **Light Lab → WebGL → Build All** 或单独构建一个场景。菜单会为每次构建指定唯一场景，保留项目原有的 Build Settings 场景列表。

| 实验 | 离线网页 |
| --- | --- |
| 13 | `Builds/Showcase/index.html` |
| 14.0 | `Builds/Valley140/index.html` |
| 14.1 | `Builds/Valley141/index.html` |
| 14.2 – 14.4（本地实验） | `Builds/Ridge144/index.html` |

用支持 WebGL 2 和 DecompressionStream 的近期 Chrome 或 Edge 打开生成的单文件网页。每个目录还有包含该网页的 ZIP，以及适合 HTTP 服务的 `Player/` 目录。后者需要服务器为压缩文件提供正确的 Gzip 响应头和 MIME 类型。直接打开 `Web/` 下的模板无法运行 Unity。

也可以关闭该工程的编辑器，在项目根目录用 PowerShell 构建。将环境变量 `UNITY_EDITOR` 指向 Unity 可执行文件。

```powershell
& $env:UNITY_EDITOR -batchmode -nographics -buildTarget WebGL -projectPath "$PWD" -executeMethod WebExperiments.BuildAll -quit -logFile "$PWD/build.log"
```

批处理构建先检查所有场景的脚本及四个网页场景的资源引用。只检查引用可将方法换成 `WebExperiments.Validate`。打包由 Unity 编辑器完成，无需另装 Python。重烘天灯图集会覆盖已有资源，常规构建直接使用随工程提供的图集。

### 更新 GitHub Pages

公开站点使用 [`gh-pages` 分支](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/tree/gh-pages) 的根目录。三个演示分别来自 `Builds/Showcase`、`Builds/Valley140` 和 `Builds/Valley141`。更新时，把对应的单文件 `index.html` 放入该分支的 `lanterns/`、`valley/` 或 `valley-stress/`，保留站点根目录的双语首页。仅推送 `main` 分支的源码不会重新构建线上演示。

## 历史对照数据

下表记录整合前各独立工程的测量结果，方便复查实验方法。当前整合版的天灯场景直接引用约 1.69 MiB 的图集，离开天灯切换到街景时仍保留这份数据，供下次进入天灯时复用。实际内存差异需要在同一台设备上重测。

| 版本 | 测量记录 |
| --- | --- |
| 13 天灯 | [同面数对比](Results/13/ParityBench.csv) · [逐帧面数](Results/13/ParityFaces.csv) · [画面差异](Results/13/ParityQuality.csv) |
| 14.0 山谷 | [四档汇总](Results/14.0/Bench.csv) · [逐帧采样](Results/14.0/Frames.csv) |
| 14.1 山谷 | [加压测试](Results/14.1/Bench.csv) · [逐帧采样](Results/14.1/Frames.csv) |

## 代码和实验数据

| 路径 | 用途 |
| --- | --- |
| [WebExperiments.cs](Assets/Editor/WebExperiments.cs) | 运行菜单、引用检查、构建和离线打包 |
| [Showcase](Assets/Experiments/Showcase) | `Duel` 调度场景，`LanternField` 绘制天灯，`WebCity` 生成街景 |
| [Valley140](Assets/Experiments/Valley140) 和 [Valley141](Assets/Experiments/Valley141) | 各自的 `ForestRun` 控制相机和负载，`ForestField` 处理树木，`Scenery` 绘制道路与环境 |
| [Ridge143](Assets/Experiments/Ridge143) | `RidgeVisibility` 选出沿途需要保护的树丛，`Ridge.shader` 处理树冠边缘。[14.4 数据](Results/14.4/Bench.csv) · [逐帧回跳记录](Results/14.4/Flashes.csv) |
| [Web](Web) | 四个场景的页面、交互和测量脚本 |
| [研究记录](Research.zh-CN.md) · [Tools](Tools) · [Results](Results) | 01 至 12.6 的实验方法、训练脚本、测量数据及对照图。部分实验依赖计算着色器 |

早期实验包含神经网络光照预测。13 和 14 系列使用几何简化、分组、按需生成和着色器采样，运行这些网页无需训练模型。

源码保留 Unity 的 `.meta`、模型数据、包版本以及早期对照窗口需要的图片。构建物、录像、临时截图和 Unity 缓存由 [Git 忽略规则](.gitignore) 排除。分享演示可单独分发构建的 ZIP。

## 欢迎一起优化

目前最想验证的三个问题是 **树梢合并时能否留住天空的缝隙**、**回头时能否少重建一次网格**、**半像素宽的线能否在移动中保持亮度和位置**。每个问题都有可运行的场景和现成的对照方法。

[参与指南](CONTRIBUTING.zh-CN.md) · [报告问题](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/issues) · [查看改进](https://github.com/liyuan0331/Unity-Rendering-Optimization-Lab/pulls)

项目采用 [MIT 许可证](LICENSE)。Unity 编辑器和所依赖的平台工具需另行安装。
