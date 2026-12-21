# TaskbarAmbient

**让 Windows 11 的任务栏「自适应融入」上方内容——装好即用，无需任何第三方工具。**

内置任务栏透明化（相当于自带 TranslucentTB 的核心能力），并在此基础上更进一步：工具会**自动配合打开的界面**，实时取用紧贴任务栏的画面颜色、平滑延伸进任务栏——页面、壁纸、视频的颜色都自然过渡，看起来任务栏就像是从界面里"长"出来的一样。

单进程、十几 MB 内存、无窗口、无托盘图标、零第三方依赖。

## 效果

![效果演示](assets/demo.png)

## 特性

- **内置任务栏透明化**：不再需要 TranslucentTB 等任何外部工具，双击即用；
- **自适应调整**：自动配合打开的窗口实时取色，形成最自然的过渡效果；
- **智能隐藏**：桌面上没有任何窗口时自动隐藏，把画面交还给壁纸透明；全屏视频/游戏时同样自动隐藏；
- **补丁条**：8 px 置顶点击穿透的小条，消除最大化窗口在透明任务栏下露出的边框阴影「黑线」；
- **零配置**：没有设置界面、没有配置文件，开机自启只需一条注册表命令。

## 工作原理

- 启动时通过未公开的 `SetWindowCompositionAttribute` API 把任务栏（含副屏任务栏）设为全透明，并周期性重应用，防止被系统重置；
- 每 150 ms 定位任务栏窗口（`Shell_TrayWnd`）并获取其位置尺寸；
- 截取紧贴任务栏上方的一条画面（48 px 高），先缩小到 64×8、再高质量插值拉伸铺满整个任务栏——既保留画面整体的色彩过渡，又把采样和重绘开销压到极低；
- 当任务栏上方是纯桌面壁纸时自动隐藏；前台窗口全屏时同样自动隐藏；
- Windows 11 的最大化窗口在任务栏底下藏着一条约 6 px 的边框阴影，透明任务栏会把它露成一条「黑线」。工具在任务栏顶部盖一条 8 px 高的**置顶点击穿透**（`WS_EX_TRANSPARENT`）补丁条，用同一张镜像图填充，把这条阴影盖掉。

## 依赖

- **Windows 10 / 11**（在 Windows 11 23H2 上开发和测试）
- **.NET Framework 4.x**（Win10/11 均自带，无需安装任何 SDK）

无需任何其它工具。如果你之前装过 TranslucentTB，建议退出或卸载它，避免两者对同一个任务栏重复设置透明效果。

## 构建

```bat
build.bat
```

使用 Windows 自带的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` 直接编译单文件源码 `src\TaskbarAmbient.cs`，约 1 秒出 exe，无任何第三方依赖、无需安装 Visual Studio。

## 使用

双击 `TaskbarAmbient.exe` 即可运行（无窗口、无托盘图标，进程管理器里看到 `TaskbarAmbient.exe` 即在工作）。任务栏会立即变为透明并开始自适应取色。

开机自启（二选一）：

```bat
:: 注册表 Run 键
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v TaskbarAmbient /t REG_SZ /d "D:\你的路径\TaskbarAmbient.exe" /f
```

或把 exe 的快捷方式放进 `Win+R` → `shell:startup` 打开的启动文件夹。

## 已知限制

- 仅适用于位于**屏幕底部**的任务栏；
- 依赖 150 ms 定时轮询，视频等高频变化场景下任务栏颜色有轻微跟随延迟；
- 多显示器：副屏任务栏会被透明化，但自适应镜像层目前只作用于主屏；
- 若同时运行 TranslucentTB 等同类工具，两者会互相覆盖透明设置，建议只保留其一。

## License

[MIT](LICENSE)

---

## English

**TaskbarAmbient** makes the Windows 11 taskbar adapt to whatever is behind it — no third-party tool required. Built-in taskbar transparency (TranslucentTB's core capability) plus adaptive color mirroring: a downsampled mirror of the 48 px strip hugging the taskbar is painted *underneath* the transparent taskbar, so page, wallpaper and video colors flow seamlessly into the bar. An 8 px top-most, click-through cap hides the ~6 px window-border shadow that maximized windows leave under a transparent taskbar. One process, no window, no tray icon, no dependencies, ~15 MB RAM.

- **Requirements**: Windows 10/11 (developed on Windows 11 23H2) and .NET Framework 4.x (built into Windows). Nothing else — if you have TranslucentTB installed, quit or uninstall it to avoid conflicts.
- **Build**: run `build.bat` — it compiles the single C# source file `src/TaskbarAmbient.cs` with the in-box `csc.exe`. No SDK, no third-party dependencies.
- **Run**: double-click `TaskbarAmbient.exe`. No window, no tray icon. Add it to the registry `Run` key or the `shell:startup` folder for auto-start.
- **Limitations**: bottom-positioned taskbar only; 150 ms polling (slight color lag during fast-moving video); adaptive mirror layer is main-display only; don't run alongside another transparency tool.

## License

[MIT](LICENSE)