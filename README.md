# 视频无损旋转 · Lossless Video Rotate

[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](./LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-blue.svg)
![Runtime](https://img.shields.io/badge/runtime-.NET%20Framework%204.x-512BD4.svg)

Windows 右键菜单批量无损旋转视频：顺时针 / 逆时针 90°、180°、复位。  
Batch lossless video rotation straight from the Windows right-click menu.

![界面预览 · Screenshot](docs/screenshot.png)

[中文](#中文) · [English](#english)

---

## 中文

### 功能

- **四条右键命令**：顺时针旋转 90°、逆时针旋转 90°、旋转 180°、清除旋转（复位）。
- **真正无损**：只改写视频容器里的显示矩阵，不重新编码。画质、码率、时长、文件大小完全不变，一个文件毫秒级完成。
- **批量处理**：多选视频一次全部转好；也可以直接把文件夹拖进界面，会递归查找里面的视频。
- **零依赖**：单文件 exe（约 400 KB），免安装、免 .NET SDK、免 ffmpeg，Windows 10 / 11 自带所需运行环境。
- **不需要管理员权限**：右键菜单只写入当前用户注册表，随时可以一键移除，不影响其他人和其他软件。
- **支持格式**：`.mp4` `.m4v` `.mov` `.3gp` `.3g2`。不支持 `.mkv` `.avi` `.wmv` `.flv` `.ts`——这些容器里没有旋转标记，想转只能重新编码。

### 使用方法

**1. 下载并运行**

从 [Releases](https://github.com/JayKowk/lossless-video-rotate/releases/latest) 下载 exe（或仓库根目录里的 `视频无损旋转.exe`），双击打开。

**2. 添加右键菜单**

点界面右下角的「添加到右键菜单」，看到「已添加」提示就不用再开这个软件了。

**3. 右键旋转**

在资源管理器里右键一个（或多个）视频，菜单里直接出现这四条命令（平铺，不是子菜单）：

```
无损旋转 · 顺时针 90°
无损旋转 · 逆时针 90°
无损旋转 · 旋转 180°
无损旋转 · 清除（复位）
```

> **Windows 11**：新版右键菜单是折叠的，要先点菜单最下面的「显示更多选项」才看得到。
> 刚添加完如果没出现，关掉资源管理器窗口重开一个（或注销重进）即可。

**4. 在界面里转（不动右键菜单也行）**

把视频拖进虚线框（支持多选、也支持直接拖文件夹），或点「选择视频文件…」，选完会问你要哪种旋转。结果列表会显示每个文件的「原角度 → 旋转后」。

**5. 转错了怎么办**

反方向再转一次，或点「清除（复位）」回到视频本来的方向。文件不会损坏。

**6. 移除右键菜单**

打开软件点「移除」，四条命令的注册表项会被整棵删除。

**7. 命令行（可选）**

```powershell
# 单个文件
.\视频无损旋转.exe --rotate cw90 "D:\video\a.mp4"

# 多个文件（右键菜单多选时就是这么调的）
.\视频无损旋转.exe --rotate ccw90 "a.mp4" "b.mov" "c.m4v"

# 四种方向：cw90 / ccw90 / rot180 / reset
# 静默装、卸右键菜单
.\视频无损旋转.exe --install
.\视频无损旋转.exe --uninstall
```

---

## English

### Features

- **Four right-click commands**: rotate 90° clockwise, 90° counter-clockwise, 180°, and clear rotation (reset).
- **Truly lossless**: only the display matrix inside the video container is rewritten — no re-encoding. Image quality, bitrate, duration and file size stay exactly the same, and each file takes milliseconds.
- **Batch friendly**: rotate a whole multi-selection at once, or drop a folder onto the window and it will find the videos inside recursively.
- **No dependencies**: a single ~400 KB exe. No installer, no .NET SDK, no ffmpeg — Windows 10 / 11 already ship the required runtime.
- **No admin rights**: the context menu is written to the current user's registry only, and can be removed with one click without affecting anyone else.
- **Supported formats**: `.mp4` `.m4v` `.mov` `.3gp` `.3g2`. Not supported: `.mkv` `.avi` `.wmv` `.flv` `.ts` — these containers have no rotation flag, so rotating them would require re-encoding.

### Usage

**1. Download and run**

Get the exe from [Releases](https://github.com/JayKowk/lossless-video-rotate/releases/latest) (or use `视频无损旋转.exe` in the repo root) and double-click it.

**2. Add the context menu**

Click **Add to context menu** at the bottom right. Once you see the confirmation, you can close the app.

**3. Rotate from the right-click menu**

Right-click one or more videos in File Explorer — the four commands appear directly in the menu (flat items, not a submenu):

```
Lossless rotate · 90° clockwise
Lossless rotate · 90° counter-clockwise
Lossless rotate · 180°
Lossless rotate · Clear (reset)
```

> **Windows 11**: the new context menu is collapsed by default — click **Show more options** at the bottom of the menu first.
> If the items don't show up right after adding, close and reopen the Explorer window (or sign out and back in).

**4. Rotate inside the app (optional)**

Drag videos into the dashed area (multi-select and folders are fine), or click **Choose videos…** and pick a rotation when asked. The result list shows each file's original angle → new angle.

**5. Rotated the wrong way?**

Just rotate in the opposite direction, or click **Clear (reset)** to return to the original orientation. The file is never damaged.

**6. Remove the context menu**

Open the app and click **Remove**; all four registry entries are deleted.

**7. Command line (optional)**

```powershell
# single file
.\视频无损旋转.exe --rotate cw90 "D:\video\a.mp4"

# multiple files (this is what the multi-select context menu does)
.\视频无损旋转.exe --rotate ccw90 "a.mp4" "b.mov" "c.m4v"

# rotations: cw90 / ccw90 / rot180 / reset
# silently install / uninstall the context menu
.\视频无损旋转.exe --install
.\视频无损旋转.exe --uninstall
```
