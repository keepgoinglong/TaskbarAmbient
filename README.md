# TaskbarAmbient

**让 Windows 11 的任务栏「无缝融入」它上方的内容。**

不是简单的透明或磨砂，而是把紧贴任务栏的那一条画面镜像到任务栏下层——页面、壁纸、视频的颜色会平滑地延伸进任务栏，看起来任务栏就像是从窗口里"长"出来的一样。工具提供**自适应调整**：自动配合打开的界面，实时取用界面颜色，形成最自然的效果。单进程、约 11 MB 内存、无窗口、无托盘图标。

## 效果

![效果演示](assets/demo.png)

## 工作原理

- 每 150 ms 定位任务栏窗口（`Shell_TrayWnd`）并获取其位置尺寸；
- 截取紧贴任务栏上方的一条画面（48 px 高），先缩小到 64×8、再高质量插值拉伸铺满整个任务栏——既保留画面整体的色彩过渡，又把采样和重绘开销压到极低；
- 当任务栏上方是纯桌面壁纸时自动隐藏，把画面交还给壁纸透明效果；前台窗口全屏（视频、游戏）时同样自动隐藏；
- Windows 11 的最大化窗口在任务栏底下藏着一条约 6 px 的边框阴影，透明任务栏会把它露成一条「黑线」。工具在任务栏顶部盖一条 8 px 高的**置顶点击穿透**（`WS_EX_TRANSPARENT`）补丁条，用同一张镜像图填充，把这条阴影盖掉。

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

- 仅适用于位于**屏幕底部**的任务栏；
- 依赖 150 ms 定时轮询，视频等高频变化场景下任务栏颜色有轻微跟随延迟；
- 多显示器、混合 DPI 缩放场景未充分测试；
- 任务栏本身必须透明（配合 TranslucentTB 等），否则看不到效果。

## License

[MIT](LICENSE)

---

## English

**TaskbarAmbient** makes the Windows 11 taskbar blend seamlessly with whatever sits directly above it, adapting automatically to the interface that is open. Instead of a hard blur or solid color, a downsampled mirror of the 48 px strip hugging the taskbar is painted *underneath* the transparent taskbar, so page, wallpaper and video colors flow smoothly into the bar. An 8 px top-most, click-through cap hides the ~6 px window-border shadow strip that maximized windows leave under a transparent taskbar.

- **Requirements**: Windows 10/11 (developed on Windows 11), .NET Framework 4.x (built into Windows), and a transparent taskbar such as [TranslucentTB](https://github.com/TranslucentTB/TranslucentTB).
- **Build**: run `build.bat` — it compiles the single C# source file `src/TaskbarAmbient.cs` with the in-box `csc.exe`. No SDK, no third-party dependencies.
- **Run**: double-click `TaskbarAmbient.exe`. No window, no tray icon, ~11 MB RAM. Add it to the registry `Run` key or the `shell:startup` folder for auto-start. The app is single-instance (extra launches exit silently), and every launch appends a line to `startup.log` next to the exe — handy for checking whether auto-start fired after a reboot.
- **Limitations**: bottom-positioned taskbar only; 150 ms polling (slight color lag during fast-moving video); multi-monitor / mixed-DPI not fully tested; the taskbar itself must be transparent.

## License

[MIT](LICENSE)