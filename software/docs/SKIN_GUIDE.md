# 自定义皮肤与扩展开发指南（猫咪 / 键盘 / 鼠标）

本桌宠采用 **「交互靠拆层 + 演出靠整段动画」的混合插件架构**，并将 **猫咪（Cats）**、**键盘（Keyboards）**、**鼠标（Mice）** 完全拆分为独立外置皮肤包，全部存放在程序同级目录的 `packs/` 下：

```text
RagdollClack/
├── RagdollClack.exe
├── packs/
│   ├── cats/                # 猫咪皮肤包（每个子文件夹 = 一只独立猫咪）
│   │   ├── agou/            # 阿狗（实时交互 + 内置 60FPS 骨骼换场）
│   │   ├── chenpi/          # 陈皮（异瞳 + 纤细体型 + 内置 60FPS 骨骼换场）
│   │   └── _template/       # 空白配置模板（下划线开头自动忽略）
│   ├── keyboards/           # 键盘主题包（纯 JSON 即可秒换配色）
│   │   ├── cream_retro/     # 复古奶油 60%
│   │   ├── dark_hacker/     # 暗夜极客黑
│   │   └── matcha_milk/     # 抹茶奶霜绿
│   └── mice/                # 鼠标皮肤包（1 张透明 PNG + mouse.json）
│       ├── cream_wireless/  # 复古奶油无线鼠
│       └── midnight_wireless/ # 暗夜磨砂无线鼠
└── assets/                  # 公共图标、音效等共享资源
```

**无需重新编译任何代码！** 呼出类 uTools 半透明控制面板（悬停点击 **「✦ 面板」** / **`Ctrl + Alt + Space`** / 单击托盘图标）：
- **最省事**：直接把做好的 `.zip` 皮肤包或文件夹 **拖进半透明面板松手** 即可自动识别导入并生效！
- 也可以点击面板内的 **「导入 .zip」 / 「导入文件夹」 / 「热重载」**。

---

## 一、如何制作并导入一只新猫咪（`packs/cats/<你的猫ID>/`）

### 第 1 部分：实时交互层（必需，仅 4~5 张静态透明 PNG）

因为 **360° 眼球追随鼠标/打字键位** 和 **左右爪精准拍全键盘 + 抓鼠标 2D 滑动** 需要程序按实时坐标驱动，所以只需提供 4~5 张 `640 × 640` 透明静态图：

| 文件名 | 是否必需 | 建议尺寸 | 说明 |
| :--- | :---: | :---: | :--- |
| **`cat.json`** | **必需** | UTF-8 JSON | 基础配置文件（直接复制 `packs/cats/_template/cat.json` 修改） |
| **`back_body.png`** | **必需** | `640 × 640` | **身体与尾巴层（Z0）**：不含前臂、不含头部，用于呼吸与倾身 |
| **`head_open.png`** | **必需** | `640 × 640` | **睁眼头部 + 胸毛层（Z4）**：**两个眼眶内部抠成透明**，程序在背后驱动 360° 活瞳孔 |
| **`paw_left.png`** | **必需** | 约 `164 × 108` | **左手猫爪头**：程序自动生成毛绒弯曲前臂，打字时精准拍键、滑鼠标时握住鼠标 |
| **`paw_right.png`** | **必需** | 约 `164 × 108` | **右手猫爪头**：同上 |
| **`head_blink.png`** | 可选 | `640 × 640` | 自然眨眼头部（`⌣ ⌣`），不提供时沿用 `head_open.png` |
| **`head_happy.png`** | 可选 | `640 × 640` | 摸头眯眼静态图（若提供了 `anims/pet` 动画则优先播放整段动画） |

---

### 第 2 部分：整段演出动画层（推荐！直接放动画，无需拆骨骼）

**离场动画（`leave`）、进场动画（`enter`）、摸头动画（`pet`）** 全部支持直接丢进 `anims/` 目录自动识别——**无需写额外代码、甚至不用在 `cat.json` 里写配置**：

```text
packs/cats/你的新猫/
├── cat.json
├── back_body.png / head_open.png / paw_left.png / paw_right.png
└── anims/                    # 全部可选！以下 3 种格式任选其一：
    ├── leave/                # 【格式A：透明 PNG 序列帧文件夹】001.png, 002.png, ...
    ├── enter.gif             # 【格式B：透明背景 GIF 动图】自动读取每帧真实延迟
    └── pet_sheet.png         # 【格式C：横排精灵表 SpriteSheet】配合 cat.json 的 sheet + frames
```

| 动画槽位 | 自动识别路径（任选一种） | 触发时机 | 播放层级 |
| :--- | :--- | :--- | :--- |
| **离场动画** | `anims/leave/` 或 `anims/leave.gif` | 切走当前猫咪时播放（播完后空桌停顿 1 秒） | 键盘与鼠标正后方（桌面纹丝不动） |
| **进场动画** | `anims/enter/` 或 `anims/enter.gif` | 切入该猫咪时播放（结尾自动平滑过渡到实时坐姿） | 键盘与鼠标正后方（桌面纹丝不动） |
| **摸头动画** | `anims/pet/` 或 `anims/pet.gif` | 单击或轻蹭猫头时循环播放（同时飘起爱心） | 键盘与鼠标正后方（桌面纹丝不动） |

> **制作小技巧**：所有动画画布建议同样为 **`640 × 640` 透明背景**（键盘位置在底部 `Y = 525~625` 区域），程序会自动把动画播在键盘后面，完全不会盖住你的键鼠！

#### 可选微调配置（在 `cat.json` 的 `"anims"` 区块中）

如需自定义帧率、时长、缩放或微调偏移（或使用横排精灵表），可在 `cat.json` 添加：

```json
"anims": {
  "leave": { "path": "anims/leave", "fps": 24, "scale": 1.0, "offsetX": 0, "offsetY": 0 },
  "enter": { "path": "anims/enter.gif", "duration": 1.6, "scale": 1.0 },
  "pet":   { "sheet": "pet_sheet.png", "frames": 12, "fps": 16, "loop": true }
}
```

#### 动画播放优先级
1. **整段动画（`anims/`）最高优先**：只要放了 `leave` / `enter` / `pet`，立即直接播放你的动画。
2. **兼容内置骨骼（`spine/`）**：若无 `anims/` 但存在 `spine/`（如内置的阿狗、陈皮），自动跑 60 FPS 骨骼四足走跑。
3. **自动降级保底**：如果只放了 4 张静态交互图（没放任何动画），换猫时也会自动启用内置的「惊吓 → 弹跳离场 → 弹跳进场」过渡，零门槛可用！

---

### 第 3 部分：`cat.json` 基础配置示例

```json
{
  "id": "my_orange_cat",
  "name": "大橘",
  "order": 3,
  "scale": 1.0,
  "eyes": {
    "maxLookX": 7.8,
    "maxLookY": 5.2,
    "left": {
      "cx": 266.0, "cy": 193.0,
      "clipRx": 25.5, "clipRy": 22.5, "pupilDiam": 35.0,
      "irisInner": "#E8B858", "irisMid": "#C88A28", "irisOuter": "#8A5612",
      "pupilCenter": "#3A2820", "pupilEdge": "#160F0C",
      "hlSize": 8.5, "hlAlpha": 255
    },
    "right": {
      "cx": 373.0, "cy": 193.0,
      "clipRx": 25.5, "clipRy": 22.5, "pupilDiam": 35.0,
      "irisInner": "#E8B858", "irisMid": "#C88A28", "irisOuter": "#8A5612",
      "pupilCenter": "#3A2820", "pupilEdge": "#160F0C",
      "hlSize": 8.5, "hlAlpha": 255
    }
  },
  "arms": {
    "halfWUpper": 40.0, "halfWWrist": 27.0,
    "pawWidth": 82.0, "pawHeight": 54.0,
    "leftShoulderX": 248.0, "rightShoulderX": 392.0, "shoulderY": 370.0,
    "leftRestX": 256.0, "rightRestX": 384.0, "restY": 524.0,
    "maxSideReach": 138.0,
    "mouseLeanAngle": 10.5, "mouseLeanShiftX": 24.0,
    "solidShoulder": false,
    "furTop": "#F2C48D", "furMid": "#F5D0A2", "furLow": "#FDEBD2", "furTip": "#FFF8EE",
    "strokeColor": "#8C6848"
  }
}
```

---

## 二、如何自定义键盘（`packs/keyboards/<ID>/keyboard.json`）

只需 **1 个 `keyboard.json`** 即可秒换整套机械键盘外壳、键帽、点缀键、按下高亮与气泡配色：

```json
{
  "id": "sakura_pink",
  "name": "樱花粉限定",
  "order": 4,
  "baseFill": "#F2C6D4",
  "baseStroke": "#C98FA3",
  "wellFill": "#E4AFC0",
  "keyBg": "#FFF8FA",
  "keyBorder": "#E5BAC8",
  "accentBg": "#FF8EB3",
  "accentBorder": "#D9668D",
  "litBg": "#FF5C93",
  "litBorder": "#D92B68",
  "glowColor": "#FF7AA8",
  "textColor": "#7A4858",
  "accentTextColor": "#FFFFFF",
  "litTextColor": "#FFFFFF",
  "popupBg": "#FFF8FA",
  "popupBorder": "#D9668D",
  "popupText": "#7A4858"
}
```

---

## 三、如何自定义鼠标（`packs/mice/<ID>/`）

只需 **1 张透明 PNG 鼠标俯视图 + 1 个 `mouse.json`**：

```json
{
  "id": "pink_wireless",
  "name": "樱花粉无线鼠",
  "order": 3,
  "image": "mouse.png",
  "width": 82.0,
  "height": 80.0,
  "padCenterX": 128.0,
  "padCenterY": 552.0,
  "padRangeX": 32.0,
  "padRangeY": 40.0,
  "clickGlowColor": "#FF8EB3"
}
```
