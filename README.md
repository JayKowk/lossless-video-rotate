# 视频无损旋转（Windows）

[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](./LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-blue.svg)
![Runtime](https://img.shields.io/badge/runtime-.NET%20Framework%204.x-512BD4.svg)

右键批量把视频旋转 ±90° / 180°，**只改写容器里的旋转标记，不重新编码**：画质、码率、时长、文件大小全部不变，一个视频 1 毫秒左右就能转完。

编译好的程序就在本目录：`视频无损旋转.exe`（约 400 KB，单文件，不需要安装、不需要 .NET SDK 或 ffmpeg）。

> 只想用、不想看代码？直接下载仓库里的 `视频无损旋转.exe` 双击运行即可（Win10 / Win11 自带 .NET Framework 4.x，免装环境）。原理和用法见下文。

---

## 一、原理（为什么能"无损"）

MP4 / MOV 这类容器会在每个视频轨道的 `tkhd` 盒里存一个 3×3 的**显示矩阵（display matrix）**，播放器（Windows 照片、剪映、Pr、达芬奇、ffmpeg……）读它来决定画面怎么转。

本工具做的事就是：**读出这个矩阵 → 乘上一个旋转矩阵 → 把新的 36 字节写回文件**。码流（`mdat`）一个字节都不碰，所以不存在重新编码，也就不存在画质损失。

实测数据（一个 200×120 的测试视频）：

| 项目 | 结果 |
| --- | --- |
| 文件大小 | 2367 字节 → 2367 字节（完全一致） |
| 变化字节数 | 仅 5 个字节（矩阵里的 a/b/c/d 四个系数） |
| ffprobe 读取 | `rotation=90` / `Display Matrix: rotation of 90.00 degrees` |
| 转完后解码出帧 | 画面确实顺时针转了 90°（红块从左上移到右上） |

细节上做了这些处理：

- **只在 `vide` 轨道上动手**：靠 `mdia/hdlr` 的 handler_type 判断，音频轨道的矩阵保持原样。
- **累加而不是覆盖**：手机拍出来的视频本身可能已经带 90° 标记，所以新矩阵 = 旋转矩阵 × 原矩阵。连点两次"顺时针 90°"= 180°，再点"复位"就回到编码方向。
- **吸附到标准矩阵**：结果是 90° 的整数倍时写成精确标准值，避免浮点误差越叠越大。
- **保留原文件的 `matrix[8]`**：ffmpeg / 苹果写的是 `0x40000000` 而不是 `1.0`，这里跟着原文件走，不擅自改。
- **遇到镜像矩阵直接跳过**：带镜像（负行列式）的视频强行加旋转会让画面错位，宁可不动也不乱动。
- **写失败会回滚**：改写前把 36 字节原值留在内存里，写入异常时尽力恢复，再 `Flush(true)` 落盘。

---

## 二、四种旋转

| 菜单项 | 命令行参数 | 说明 |
| --- | --- | --- |
| 顺时针旋转 90° | `--rotate cw90` | 竖屏拍歪了最常用 |
| 逆时针旋转 90° | `--rotate ccw90` | |
| 旋转 180° | `--rotate rot180` | 上下颠倒 |
| 清除旋转（复位） | `--rotate reset` | 清掉标记，回到编码时的原始方向 |

转错了不用慌：反方向再转一次，或者点"复位"。

---

## 三、怎么用

### 1. 图形界面

双击 `视频无损旋转.exe`：

- 把视频拖进虚线框（支持多选、也支持直接拖文件夹，会递归找里面的视频）；
- 或者点「选择视频文件…」，选完会问你要哪种旋转；
- 结果列表会显示每个文件的「原角度 → 旋转后」和状态，双击某一行可以直接在资源管理器里定位文件。

### 2. 加到鼠标右键菜单

点界面右下角的「添加到右键菜单」，之后在资源管理器里右键视频就能看到这 4 条命令（直接平铺，不是子菜单）：

```
无损旋转 · 顺时针 90°
无损旋转 · 逆时针 90°
无损旋转 · 旋转 180°
无损旋转 · 清除（复位）
```

> 为什么是平铺而不是二级子菜单：Windows 的级联菜单在本机实测三种写法（嵌套 `shell\shell`、
> `ExtendedSubCommandsKey`（值形式/子键形式）、`SubCommands` + CommandStore）全部失败——Shell
> 要么只画出一级、要么把整条菜单隐藏（用 `IContextMenu::QueryContextMenu` 枚举菜单树验证，
> 结果与用户实际看到的现象一致）。因此改用四个并列动词，任何 Windows 版本都稳定可用。
> 实测：`HKCU\Software\Classes\SystemFileAssociations\.mp4\shell\VideoRotate1-cw90` …`4-reset`，
> 键名里的数字前缀保证菜单顺序固定。

- 只写 `HKCU`（当前用户），**不需要管理员权限**，不需要重启；
- 多选文件时能一起处理（`MultiSelectModel=Player`，命令行收到多个文件路径）；
- **Windows 11**：新版右键菜单是折叠的，要先点菜单最下面的「显示更多选项」，才看得到这 4 条；
- 程序换位置以后菜单会失效，重新点一次「添加到右键菜单」即可；
- 不想要了点「移除」，4 条命令的注册表项会被整棵删掉，掏空后残留的空容器也会一并清理。

### 3. 命令行

```powershell
# 单个文件
.\视频无损旋转.exe --rotate cw90 "D:\video\a.mp4"

# 多个文件（右键菜单多选时就是这么调的）
.\视频无损旋转.exe --rotate ccw90 "a.mp4" "b.mov" "c.m4v"

# 静默装/卸右键菜单
.\视频无损旋转.exe --install
.\视频无损旋转.exe --uninstall
```

成功会弹一个右下角的小提示，1.6 秒自动消失；有失败会弹窗列出原因。

---

## 四、支持的格式与限制

**支持**：`.mp4` `.m4v` `.mov` `.3gp` `.3g2`（都是 ISO BMFF 容器，有 `tkhd` 显示矩阵）
**不支持**：`.mkv` `.avi` `.wmv` `.flv` `.ts` —— 这些容器没有旋转标记，想转只能重新编码，不在本项目范围内。

其它已知情况：

- **分片 MP4（fragmented MP4）**：能写，但部分播放器不读 `moov` 里的矩阵，会看不到变化（程序会提示）。
- **`cmov`（压缩 moov）**：极罕见的老文件，直接报"暂不支持"。
- **个别软件不认旋转标记**：Windows 照片、剪映、Premiere、达芬奇、ffmpeg 系都认；某些老旧播放器或网页上传预览可能忽略它。
- **只读文件 / 被占用的文件**：会报"没有写权限"或"文件被占用"，不会写坏文件。
- 转完不会重新生成缩略图缓存，资源管理器里可能还显示旧缩略图（刷新或重进目录即可）。

---

## 五、项目结构

```
视频旋转项目/
├─ 视频无损旋转.exe        # 编译好的成品（单文件，直接分享）
├─ build.ps1               # 一键编译脚本
├─ 使用说明.txt             # 给朋友的极简说明
├─ src/
│  ├─ Mp4Rotation.cs       # 核心：MP4 盒子解析 + 显示矩阵读写（无任何界面依赖）
│  ├─ MainForm.cs          # 图形界面（拖放、批量、列表、DPI 自适应布局）
│  ├─ MenuInstaller.cs     # 右键菜单的注册表安装/卸载
│  ├─ Program.cs           # 入口：命令行 / 图形界面分流、DPI 感知
│  ├─ ToastForm.cs         # 右下角自动消失的完成提示
│  ├─ AssemblyInfo.cs      # 版本信息
│  └─ app.manifest          # 提权级别、DPI 声明
├─ tools/                  # 开发辅助（不参与成品）
│  ├─ dump.cs              # 控制台版：打印文件里的显示矩阵，验证用
│  ├─ menucli.cs           # 控制台版：静默装/卸右键菜单，验证用
│  ├─ menutest.cs          # 控制台版：调 Shell 的 IContextMenu 枚举真实右键菜单树
│  ├─ regtest.cs           # 控制台版：验证注册表安装/卸载
│  └─ make-icon.cs         # PNG → 多尺寸 .ico
└─ build/                  # 编译产物（图标、中间文件）
```

---

## 六、重新编译

机器上不需要 .NET SDK，用 Windows 自带的 C# 编译器（.NET Framework 4.x / `csc.exe`）即可：

```powershell
git clone https://github.com/JayKowk/lossless-video-rotate.git
cd lossless-video-rotate
.\build.ps1                # 出 .\视频无损旋转.exe
.\build.ps1 -DevDump       # 顺便编出 build\dump.exe（开发验证用）
```

脚本会自动找 `Framework64` / `Framework` 下的 `csc.exe`，路径与当前工作目录无关。

产物是单文件、约 400 KB，Win10 / Win11 / Win7(SP1) 自带 .NET Framework 4.x 就能跑，不需要另装运行时。

改图标：替换 `build\icon.png`，然后

```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:exe /out:build\makeicon.exe /r:System.dll /r:System.Drawing.dll tools\make-icon.cs
build\makeicon.exe build\icon.png build\app.ico
```

---

## 七、验证记录（本机实测）

用 ffmpeg 生成带明显方位标记（左上红块、右下蓝块）的测试视频，逐项跑过：

| 用例 | 命令 | 结果 |
| --- | --- | --- |
| 顺时针 90° | `--rotate cw90` | 画面 120×200，红块左上→右上 ✔ |
| 逆时针 90° | `--rotate ccw90` | 红块左上→左下 ✔ |
| 180° | `--rotate rot180` | 红块左上→右下 ✔ |
| 连续两次 90° | `cw90` ×2 | 动画角度 90°→180° ✔（等于 180°） |
| 90° 后复位 | `cw90` → `reset` | 角度回到 0°，画面复原 ✔ |
| moov 在文件头（+faststart） | `ccw90` | 正常 ✔ |
| 3GP 容器 | `cw90` | 正常 ✔ |
| 批量 3 个文件一次调用 | `cw90 a b c` | 3 个全部 90° ✔ |
| 注册表安装 / 卸载 | `install` / `uninstall` | 5 个扩展名 × 4 个动词全部写入并清理干净 ✔ |

方向是用"ffmpeg 按播放器规则解码出一帧、再肉眼比对红蓝块位置"来校准的（只信 ffprobe 的 `rotation` 数字容易把正负号搞反）。

---

## 八、开源说明

- **许可证**：[MIT](./LICENSE)，可自由使用、修改、商用、再分发，保留版权声明即可。
- **代码规模**：6 个 `.cs` 文件，约 1000 行，无第三方依赖，全部逻辑都在 `src/` 里，改旋转/加格式只需要动 `Mp4Rotation.cs`。
- **欢迎提 Issue / PR**：尤其是新的容器格式支持（MKV 的 `ProjectionPoseRoll` 之类）、更多播放器兼容性反馈。
- **免责**：程序只改写容器里的 36 字节矩阵，写前会把原值留在内存里、失败时回滚，但任何直接改文件的工具都存在理论风险，重要素材请先备份。

### 已知不做的事

- 不做重新编码（那就不叫无损了）；
- 不支持 `.mkv` / `.avi` / `.wmv` / `.flv` / `.ts`（容器里没有旋转标记，想转只能重编码）；
- 不在资源管理器「菜单栏/功能区」加按钮：微软官方明确答复功能区不可自定义，Win11 命令栏也没有第三方扩展点，所以用右键菜单 + 命令行两条路。

