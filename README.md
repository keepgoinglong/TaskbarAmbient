# TaskbarAmbient

**让 Windows 11 的任务栏「无缝融入」它上方的内容。**

不是简单的透明或磨砂，而是把紧贴任务栏的那一条画面镜像到任务栏下层——页面、壁纸、视频的颜色会平滑地延伸进任务栏，看起来任务栏就像是从窗口里"长"出来的一样。工具提供**自适应调整**：自动配合打开的界面，实时取用界面颜色，形成最自然的效果。单进程、约 11 MB 内存、无窗口、无托盘图标。

## 效果

![效果演示](assets/demo.png)

## 工作原理

- 定位任务栏窗口（`Shell_TrayWnd`）并按 64 列检测上方是否被普通窗口覆盖（兼容动态壁纸）；通过 `UpdateLayeredWindow` 逐像素 Alpha 渲染，**仅在有窗口覆盖的区域生效并做横向羽化**，半屏/浮动窗口旁的纯桌面区域保持完全透明；
- 正常状态下每 150 ms 采样一次紧贴任务栏上方 **28 px** 高的画面，缩小到 64×8 后做**垂直镜像翻转（FlipY）**，让任务栏顶边严格衔接窗口底边；同时复用 GDI 位图缓冲并启用 `TileFlipXY` 边界翻转，消除双三次插值边缘发暗；
- 在 64×8 浮点缓冲上做掩码加权多遍可分离模糊与轻微去饱和，抹平彩色封面碎块与滚动条竖线；结合系统任务栏主题色做**自适应亮度保护**（深色任务栏遇浅色网页时顶边无缝衔接、主体轻柔微雾，仅右侧系统托盘区局部柔和压暗，保证白色时钟与托盘图标清晰可读）；
- 画面静止时自动跳过重绘与纹理上传；色彩或覆盖区域变化时做四通道平滑插值过渡（临时提速至约 30 fps 缓动，稳定后自动回落到 150 ms 轮询）；
- 全部为纯桌面壁纸、前台窗口全屏（视频、游戏）、任务栏开启自动隐藏，或系统锁屏 / 休眠时，自动隐藏窗口并暂停截屏采样；
- Windows 11 的最大化窗口在任务栏底下藏着一条约 6 px 的边框阴影，透明任务栏会把它露成一条「黑线」。工具在任务栏顶部盖一条 8 px 高的**置顶点击穿透**逐像素补丁条，同样仅在有窗口覆盖的列生效，底部 3 px 柔和羽化衔接。

## 依赖

- **Windows 10 / 11**（在 Windows 11 上开发和测试）
- **.NET Framework 4.x**（Win10/11 均自带，无需安装任何 SDK）
- **透明任务栏**：[TranslucentTB](https://github.com/TranslucentTB/TranslucentTB) 或同等工具。本工具工作在任务栏**下层**，需要任务栏本身是透明的才能看到效果。

## 构建

```bat
build.bat
```

使用 Windows 自带的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` 直接编译单文件源码 `src\TaskbarAmbient.cs`，约 1 秒出 exe，无任何第三方依赖、无需安装 Visual Studio。

## 使用

双击 `TaskbarAmbient.exe` 即可运行（无窗口、无托盘图标，进程管理器里看到 `TaskbarAmbient.exe` 即在工作）。

开机自启（二选一）：

```bat
:: 注册表 Run 键
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v TaskbarAmbient /t REG_SZ /d "D:\你的路径\TaskbarAmbient.exe" /f
```

或把 exe 的快捷方式放进 `Win+R` → `shell:startup` 打开的启动文件夹。

两个位置都放也没关系：程序是单实例的，重复拉起时后来的实例会静默退出。

排查自启动：exe 所在目录下的 `startup.log` 每次启动都会记录一行时间与 PID（重复启动和未捕获异常也会记录），重启后查看即可确认自启是否生效。

## 已知限制

- 仅适用于位于**屏幕底部**且非自动隐藏状态的任务栏；
- 依赖 150 ms 定时采样，视频等高频变化场景下任务栏颜色有轻微跟随延迟（色彩过渡本身经过平滑插值处理）；
- 多显示器、混合 DPI 缩放场景未充分测试；
- 任务栏本身必须透明（配合 TranslucentTB 等），否则看不到效果。

## License

[MIT](LICENSE)

---

## English

**TaskbarAmbient** makes the Windows 11 taskbar blend seamlessly with whatever sits directly above it, adapting automatically to the interface that is open. Every 150 ms it checks 64 columns above the taskbar (compatible with animated wallpapers) and renders via per-pixel alpha `UpdateLayeredWindow` so only window-covered regions show ambient color with feathered horizontal edges—leaving desktop areas clear. A narrow **28 px** strip is downsampled to 64×8, **vertically mirrored (FlipY)** to align cleanly with window bottom edges, softened via mask-weighted separable blur and slight desaturation, and protected with adaptive brightness scrimming (keeping white clock/tray icons readable on bright web pages while preserving dark-mode appearance). Static frames skip repainting, transitions ease smoothly at ~30 fps, and capture pauses automatically on desktop-only views, fullscreen windows, auto-hidden taskbars, lock screen, and sleep. An 8 px top-most, click-through cap with a 3 px feathered bottom edge hides the ~6 px window-border shadow strip only over covered columns.

- **Requirements**: Windows 10/11 (developed on Windows 11), .NET Framework 4.x (built into Windows), and a transparent taskbar such as [TranslucentTB](https://github.com/TranslucentTB/TranslucentTB).
- **Build**: run `build.bat` — it compiles the single C# source file `src/TaskbarAmbient.cs` with the in-box `csc.exe`. No SDK, no third-party dependencies.
- **Run**: double-click `TaskbarAmbient.exe`. No window, no tray icon, ~11 MB RAM. Add it to the registry `Run` key or the `shell:startup` folder for auto-start. The app is single-instance (extra launches exit silently), and every launch appends a line to `startup.log` next to the exe — handy for checking whether auto-start fired after a reboot.
- **Limitations**: bottom-positioned, non-auto-hidden taskbar only; 150 ms sampling interval (slight color lag during fast-moving video, smoothed via lerp); multi-monitor / mixed-DPI not fully tested; the taskbar itself must be transparent.

## License

[MIT](LICENSE)