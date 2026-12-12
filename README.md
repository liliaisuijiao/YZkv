# YZkv

把 [DM Note](https://github.com/DmNote-App/DmNote) 的键位预设（`.json` + 内嵌图片）搬进
**A Dance of Fire and Ice** 的独立键位显示模组。

和 JipperKeyViewer 一样是 UnityModManager (UMM) 模组，但它**会读取预设里的 `embeddedLocalImages`**，
所以猫猫这类"按键上贴图"的皮肤能完整还原 —— Jipper 自带的 DM Note 导入器会把这些图片全部跳过。

> A standalone UMM key-viewer mod for A Dance of Fire and Ice that renders **DM Note presets with their
> embedded images**, which JipperKeyViewer's built-in DM Note importer drops.

本仓库**不包含任何截图或皮肤图片**：模组只负责按预设渲染，图片由你本地的 DM Note 预设提供。

## 功能

- **DM Note 预设直读**：`keys` / `keyPositions` / `statPositions` / `noteSettings` / `embeddedLocalImages`
- **四套布局**：4key / 5key / 6key / 8key，一键切换
- **内嵌图片**：idle / active 图片、`imageFit`（contain / cover / fill）、`imageMode: replace`
- **样式**：背景色、边框、圆角、字号、字重、斜体、`displayText`（空字符串/空格表示隐藏标签）
- **计数器**：inside / outside、对齐、颜色、字号；`statPositions` 的 KPS 面板
- **雨线**：按 DM Note 的 `noteShaders.ts` 算法实现 —— 按住时 note 从按键边缘以 `speed` 生长，
  `trackHeight` 封顶；松开后长度冻结并整条按 `travel` 移出，越远越淡；`reverse` 控制方向
- **键位编辑**（`F10`）：拖动单个键、右键重置、位置按布局存进 `config.json`
- **改键**：设置面板里按实际排在的按钮，点一下再按新键（Jipper 式捕获：只在面板可见时捕获、
  Esc 取消、鼠标键不参与、按住时的修饰键不误绑、绑定那一下不计数）
- **实时生效**：改键后键帽文字、输入、雨线立即跟随，无需重启

## 两个版本

同一套源码可以出两个构建，用编译符号 `DMNV_NO_IMAGES` 区分：

| | 完整版（本地用） | 发布版 |
| --- | --- | --- |
| 按键图片 | ✅ 按预设渲染 `embeddedLocalImages` | ❌ 编译期排除，键帽只显示绑定文字 |
| 装饰/背景节点图片（`key` 为空的节点） | ✅ | ✅ 保留原来的背景图 |
| 布局 / 计数器 / KPS / 雨线 / 改键 / 拖拽 | ✅ | ✅ |
| 用途 | 自己电脑上跑猫猫这类皮肤 | GitHub Release 分发 |

```powershell
# 完整版（有图）→ out\
.\build.ps1 -Managed "…\A Dance of Fire and Ice_Data\Managed"

# 发布版（无图）→ out-noimages\
.\build.ps1 -Managed "…\A Dance of Fire and Ice_Data\Managed" -NoImages

# 直接出发布包 → dist\YZkv.zip（内部用发布版 DLL）
.\package.ps1 -Managed "…\A Dance of Fire and Ice_Data\Managed" -Version 1.0.0
```

dotnet 构建同理：`dotnet build -p:NoImages=true -p:GameManaged=...`。

## 安装

1. 游戏已装 **UnityModManager**（UMM）
2. 把 `YZkv` 文件夹（含 `Info.json` + `YZkv.dll`）放进
   `A Dance of Fire and Ice\Mods\`
3. 启动游戏，UMM 的 Mods 列表里会出现 **YZkv**
4. 把任意 DM Note 预设 `.json` 放进 `Mods\YZkv\Presets\`
   （没有预设时面板会提示目录位置）

也可以从 [Releases](https://github.com/liliaishuijiao/YZkv/releases) 下载
`YZkv.zip` 解压到 `Mods\`。UMM 的更新检查读取仓库根目录的
[`Repository.json`](Repository.json)，发新版本时改它的 `Version` / `DownloadUrl` 并上传新的 zip 即可。

## 使用

| 操作 | 说明 |
| --- | --- |
| UMM 面板 → 模组设置 | 预设重载 / 刷新画面 / 布局切换 / 按键绑定 / 显隐 / 雨线 / 缩放 / 偏移 |
| `F9` | 显示 / 隐藏面板（可在 `config.json` 改 `ToggleKeyVk`） |
| `F10` | 键位编辑模式：拖动移动、Ctrl+左键改绑、右键重置该键 |
| 设置面板「刷新画面 / Refresh」 | 强制重建一层 |

> UMM 的 Mod Manager 面板打开时，它铺满全屏的窗口会吃掉鼠标事件；画面上的拖动 / Ctrl+左键 / 右键
> 需要先关掉面板再做，面板里的绑定按钮不受影响。

### 键位调整的存储

所有编辑写进 `config.json`，按「布局#节点序号」记录，不污染原始预设：

```json
{
  "Layout": "4key",
  "Scale": 1.0,
  "OffsetX": 0.0,
  "OffsetY": 360.0,
  "NoteEffect": true,
  "Overrides": {
    "4key#0": { "Dx": 96.0, "Dy": 64.0, "Key": "J" },
    "4key#7": { "Dx": 0.0, "Dy": 0.0, "Key": "LeftShift" }
  }
}
```

- `Dx` / `Dy`：相对预设坐标的偏移（DM Note 设计像素，1920×1080 基准）
- `Key`：空表示沿用预设里的键，否则使用这里的绑定（`KeyCode` 名，如 `J` / `LeftShift` / `Space` / `F5`，
  也接受 `LEFT SHIFT`、`NUMPAD DIVIDE` 这类 DM 写法）

## 构建

需要游戏本体（引用其 `Managed` 程序集），任选一种：

**A. dotnet SDK（推荐）**

```powershell
dotnet build YZkv.csproj -c Release `
  -p:GameManaged="D:\SteamLibrary\steamapps\common\A Dance of Fire and Ice\A Dance of Fire and Ice_Data\Managed"
```

**B. Roslyn csc（不想装 SDK）**

```powershell
# 需要 csc.exe（Roslyn）在 PATH，或 -Csc 指定路径
powershell -ExecutionPolicy Bypass -File build.ps1 `
  -Managed "D:\SteamLibrary\steamapps\common\A Dance of Fire and Ice\A Dance of Fire and Ice_Data\Managed"
```

产物在 `out\`，把 `out\YZkv.dll` + `Info.json` 放进 `Mods\YZkv\` 即可。

## 目录结构

```
YZkv/
├─ src/
│  ├─ Main.cs       UMM 入口 / 预设管理 / 设置界面 / 绑定状态
│  ├─ Overlay.cs    渲染、输入轮询、雨线、编辑模式、捕获
│  ├─ Paint.cs      颜色解析、圆角纹理、字体、KeyCode 映射
│  └─ Skin.cs       DM Note 预设解析
├─ Presets/         放你的 .json 预设（不随仓库分发皮肤与图片）
├─ Info.json        UMM 模组清单
├─ Repository.json  UMM 更新检查清单
├─ build.ps1        csc 构建脚本
└─ YZkv.csproj
```

## 已知限制

- 不解析 `customCSS` / `customJS` / 插件 / 自定义字体（猫猫皮肤本身未使用）
- 组合键（MultiKeySlot）只处理单键字符串
- 雨线的描边（`noteBorder*`）与双色渐变（`noteGradient`）未实现
- 计数只在本次游戏内累计

## 致谢与许可

- 预设格式与雨线算法参考 [DmNote-App/DmNote](https://github.com/DmNote-App/DmNote)（MIT）
- 改键交互参考 [adofaiex/JipperKeyViewer](https://github.com/adofaiex/JipperKeyViewer)
- 代码以 MIT 许可发布，见 [LICENSE](LICENSE)
- **皮肤与图片版权归原作者**，仓库不包含任何 DM Note 皮肤资源
