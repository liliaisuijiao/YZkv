# YZkv

**YZkv** 是面向 **A Dance of Fire and Ice** 的键位显示模组（UnityModManager），
由 **亦子离（[@liliaisuijiao](https://github.com/liliaisuijiao)）** 独立开发与维护，代码为本项目原创实现。


## 安装

1. 游戏已装 **UnityModManager**（UMM）
2. 把 `YZkv` 文件夹（含 `Info.json` + `YZkv.dll`）放进
   `A Dance of Fire and Ice\Mods\`
3. 启动游戏，UMM 的 Mods 列表里会出现 **YZkv**
4. 把任意 DM Note 预设 `.json` 放进 `Mods\YZkv\Presets\`
   （没有预设时面板会提示目录位置）



## 使用

| 操作 | 说明 |
| --- | --- |
| UMM 面板 → 模组设置 | 预设重载 / 刷新画面 / 布局切换 / 按键绑定 / 显隐 / 雨线 / 缩放 / 偏移 |
| `F9` | 显示 / 隐藏面板（可在 `config.json` 改 `ToggleKeyVk`） |
| `F10` | 键位编辑模式：拖动移动、Ctrl+左键改绑、右键重置该键 |
| 设置面板「刷新画面 / Refresh」 | 强制重建一层 |

> UMM 的 Mod Manager 面板打开时，它铺满全屏的窗口会吃掉鼠标事件；画面上的拖动 / Ctrl+左键 / 右键
> 需要先关掉面板再做，面板里的绑定按钮不受影响。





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


- 雨线的描边（`noteBorder*`）与双色渐变（`noteGradient`）未实现
- 计数只在本次游戏内累计


