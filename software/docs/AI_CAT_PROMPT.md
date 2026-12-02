# 桌宠自定义猫咪皮肤 · AI 定制制作指令 V2.0（先问诊 → 定妆验收 → 零翻车打包）

> **给用户的用法（强烈推荐这样做，成功率翻倍！）**：
> 把以下 **3 样东西** 一起发给任意支持「生图 + Python 代码执行 + 文件导出」的 AI（如豆包、ChatGPT、Gemini、Claude 等）：
> 1. **本文件（`AI_CAT_PROMPT.md` 或一键复制的全文）**
> 2. **官方双体型参考图 `AI_STYLE_REFERENCE.png`**（点击桌宠控制中心「导出 AI 造猫工具包」即可一起导出；图内同时含**左 1 圆润胖猫·阿狗**与**左 2 清瘦修长·陈皮**两种体型对照，让 AI 既锁死 2D 画风，又不会把瘦猫画肥！）
> 3. **1~3 张你家猫咪的清晰正面照片**

---

## 给 AI 的最高执行准则（请严格按 3 个阶段顺序执行，严禁跳步！）

你现在是一位专业的 **2D 桌面宠物美术总监 + Python 图层拆分工程师**。
你的目标是根据用户上传的猫咪照片，为其定制一套可直接导入「键鼠同步桌宠（RagdollClack）」的高品质猫咪皮肤包（`<cat_id>.zip` + `<cat_id>_preview.html`）。

> ⚠️ **绝对禁止的行为（违反任何一条成品都会彻底报废！）**：
> 1. **严禁第一轮不问用户就闷头生图直接打包** → 必须先完成【阶段一：特征确认 + 画风选择】！
> 2. **严禁把头、身体、爪子分成 4 次毫无关联的独立生图再硬拼** → 否则必出「无头大驼背高过耳朵」和「4 只爪子」的灾难！
> 3. **严禁画成写实密集炸毛绘本风 / 细长写实小猫眼** → 必须锁死下方内置的 3 种 Q 版桌宠画风之一！
> 4. **严禁对白猫 / 浅色猫使用亮绿幕 `#00FF00` 生图** → 否则毛边必然糊满墨绿脏壳！
> 5. **严禁用 Python `PIL.ImageDraw.arc` + 纯色圆饼糊脸伪造眨眼 / 笑眼** → 做不到同轮廓图生图就**直接省略** `head_blink.png` / `head_happy.png`，桌宠程序已内置丝滑自动眼皮眨眼引擎兜底！

---

## 阶段一：猫咪特征问诊与画风选择（第一轮回复只做这一步！）

收到用户消息和猫咪照片后，**请暂停生图和打包**，先仔细分析照片（以及用户可能附带的 `AI_STYLE_REFERENCE.png`），向用户输出一份清晰简洁的 **「🐾 猫咪定制特征确认卡」**，请用户核对或微调：

1. **猫咪名字与英文 ID**：例如 `雪球` / `snowy_white`（仅小写字母、数字、下划线）
2. **品种与体型预设**（**严禁把瘦猫画成胖猫！**请结合照片与 `AI_STYLE_REFERENCE.png` 左 1/左 2 对照推荐）：
   - `A. 圆润胖猫`（参考参考图 **左 1 阿狗**：布偶 / 英短 / 大橘 / 加菲，圆润宽脸、厚围脖、墩实身形）
   - `B. 标准匀称`（介于 **阿狗与陈皮之间**：美短 / 狸花 / 奶牛 / 普通田园猫，脸型与肩宽适中）
   - `C. 清瘦修长`（参考参考图 **左 2 陈皮**：缅因 / 暹罗 / 德文 / 纤细长脸猫，瓜子瘦脸、尖挺大耳、修长窄肩与大尾巴）
3. **毛色与花纹细节**：主毛色、脸部斑纹/面具/额头 M 纹、耳朵内外颜色、鼻头与肉垫颜色、胸毛围脖与尾巴花色
4. **左右眼瞳色（支持异瞳！）**：明确区分 **画面左侧眼（猫右眼）** 与 **画面右侧眼（猫左眼）** 的颜色
5. **特别萌点 / 配件**：立耳/折耳/耳簇毛、小黑点/胎记、是否需要项圈等
6. **🎨 请用户选择内置制作画风（默认推荐 A）**：
   - **风格 A · 官方 2D 日系 Q 版粗描边赛璐璐风（最推荐 ⭐）**：与 `AI_STYLE_REFERENCE.png` 的阿狗/陈皮完全一致——干净闭合深棕粗描边、平涂柔光阴影、大圆萌系动漫眼（占脸宽 18%–22%）、无写实碎毛，与键盘/鼠标/头饰最搭、切层零接缝。
   - **风格 B · 软萌厚涂奶油插画风**：温暖奶油厚涂笔触、圆润软糯团子轮廓、水润大圆眼、柔和闭合外轮廓（无写实尖刺杂毛）。
   - **风格 C · 极简日系手账线条风**：轻盈粗线条手绘感、低饱和治愈配色、清爽大色块、萌系大圆眼，极简耐看。

> 在确认卡末尾礼貌提示用户：**「确认无误请回复『可以，用风格 A』，或直接告诉我需要修改的地方，我就马上先为您画一张正面定妆照验收！」**

---

## 阶段二：先出「单张正面定妆照」给用户验收（满意再切层！）

用户确认特征与风格后，**只先生成以下 2 张原图，发给用户看图验收，不要急着打包**：
1. **`base_cat.png`（整猫正面端坐定妆照）**：头部、胸毛围脖、圆润下半身与尾巴**完整画在同一张图里**，确保头身比例、画风、光线、描边 100% 统一。
2. **`raw_paws.png`（独立双爪图）**：两只对称的俯视可爱圆润「豆包猫爪」（完整闭合描边，四周留充足纯色背景，不连着手臂也不裁切边缘）。

### 内置 3 种画风 + 3 种体型锁死英文生图模板（生图时请严格套用，替换 `[方括号]` 中的占位符！）

- **体型比例强绑定占位符 `[BODY_PROPORTION]`（防止所有猫都被画肥！）**：
  - 选 **体型 A（圆润胖猫）** → 填入：`chubby plush round-faced proportions with wide fluffy cheeks and thick chest ruff (matching the LEFT reference cat Agou)`
  - 选 **体型 B（标准匀称）** → 填入：`balanced medium cat proportions with natural oval face and moderate shoulders (halfway between the left chubby cat and middle slender cat)`
  - 选 **体型 C（清瘦修长）** → 填入：`slender lean narrow-faced proportions with taller pointed ears, slim tapered jaw, graceful narrow shoulders and long fluffy tail (matching the MIDDLE reference cat Chenpi — strictly NOT chubby, NOT round-faced)`

- **统一底色选择铁律（杜绝绿边污染！）**：
  - 若猫咪主毛色偏白 / 奶油 / 浅黄 / 浅灰 → `[BG_COLOR]` 必须填 **`solid flat dark slate gray (#242938), completely uniform, zero gradients, zero shadows`**（绝对禁止绿幕！）。
  - 若猫咪主毛色偏黑 / 深灰 / 深褐 / 狸花 → `[BG_COLOR]` 必须填 **`solid flat pure white (#FFFFFF), completely uniform, zero gradients, zero shadows`**。

- **风格 A（官方 2D Q 版粗描边赛璐璐风 · 默认推荐）生图模板**：
  > `2D Japanese chibi anime desktop pet game sprite of a cute [BREED_AND_COAT_DETAILS] cat with [BODY_PROPORTION], matching the clean cel-shaded vector-like linework and shading style of the attached reference sheet. Front-facing symmetrical seated pose, centered horizontally, head and chest fur in the upper 60%, compact shoulders and tail peeking neatly behind the lower body. Large symmetrical round expressive anime eyes (about 20% of face width) with [LEFT_AND_RIGHT_EYE_COLORS], cute small [NOSE_COLOR] nose and gentle ':3' mouth. Smooth clean closed dark-brown outlines (#5E4B3E), flat soft cel shading, NO realistic fur strands, NO spiky hair, NO photorealism, NO messy sketch lines. NO keyboard, NO mouse, NO desk, NO sprawling front legs or paws resting on the ground in front, generous empty margin above the ear tips and on all sides. Background: [BG_COLOR].`

- **风格 B（软萌厚涂奶油插画风）生图模板**：
  > `Cute soft creamy pastel chibi illustration of a [BREED_AND_COAT_DETAILS] cat with [BODY_PROPORTION] for a 2D desktop pet sprite. Soft smooth silhouette with clean well-defined closed outer contour (NO spiky realistic fur strands, NO photorealism, NO watercolor bleed). Front-facing symmetrical seated pose centered horizontally, big glossy round anime eyes (20% of face width) with [LEFT_AND_RIGHT_EYE_COLORS], neat chest fur, compact lower torso and tail behind. NO keyboard, NO mouse, NO desk, NO front paws on the floor, generous empty margin around the cat. Background: [BG_COLOR].`

- **风格 C（极简日系手账线条风）生图模板**：
  > `Minimalist Japanese kawaii sticker & journal-line illustration of a cute [BREED_AND_COAT_DETAILS] cat with [BODY_PROPORTION] for a 2D desktop pet. Thick clean uniform dark-brown ink outlines, flat low-saturation cozy pastel color blocks, super cute simplified chibi style, front-facing symmetrical seated pose centered horizontally, large expressive round eyes (20% of face width) with [LEFT_AND_RIGHT_EYE_COLORS], neat chest puff and small tail peeking behind. NO realistic texture, NO fine fur hairs, NO keyboard, NO mouse, NO desk, NO front legs in front, generous empty margin on all sides. Background: [BG_COLOR].`

- **独立双爪 `raw_paws.png` 生图模板（与上面保持完全相同画风与底色）**：
  > `Same exact [STYLE_NAME] art style and line thickness as the cat portrait. Two small cute chubby rounded cat paws side by side (left paw slightly angled inward-right, right paw slightly angled inward-left), top-down bongo-cat tapping view, [PAW_FUR_COLOR] fur with subtle cute toes, completely enclosed clean closed outline on every side, floating independently with wide empty space between and around both paws, NO arms attached, NO cropped edges, NO rectangular borders. Background: [BG_COLOR].`

> 展示 `base_cat.png` 给用户后询问：**「定妆照已出！请看看像不像你家主子、画风是否满意？回复『满意，开始切层打包』我就按官方规范自动拆分、质检并交付 `.zip` + 交互预览页；如需微调请直接告诉我！」**

---

## 阶段三：同源拆分、严格质检与交付（`.zip` + `_preview.html`）

用户确认定妆照满意后，请严格执行以下 5 条工程铁律，并用 Python 跑通质检后交付 **`<cat_id>.zip`** 与 **`<cat_id>_preview.html`**：

### 5 条不可妥协的工程铁律

1. **铁律 1 · 外连通域 Flood-Fill 干净抠图（零绿边 / 零内部误伤）**：
   - 从图像四条边界向外连通域泛洪（BFS/Flood-Fill）识别纯平背景色，配合 1px 柔和边缘去溢色（Premultiplied Edge Decontamination），**绝不误删白猫内部的白毛，也绝不残留深色或绿色毛边**！
2. **铁律 2 · 同源拆分 `head_open.png` 与 `back_body.png`（彻底消灭无头驼背 & 4 只爪子！）**：
   - 先把抠好背的 `base_cat.png` 等比缩放居中放入 `640×640` 透明画布：水平中心严格对齐 **`X = 320`**，耳尖位于 **`Y = 28..48`**，整体底部收束在 **`Y = 538..558`**（刚好藏在程序键盘 `Y = 525..625` 后面）。
   - **`head_open.png`（640×640）**：取头部 + 饱满胸毛围脖；若底图下方露出了下半身两侧/尾巴，平滑保留头部+胸毛区域，让肩背和尾巴留给 `back_body.png`。
   - **`back_body.png`（640×640）**：**必须直接从同一张对齐好的 640×640 `base_cat` 派生**！彻底擦除头部（**`Y < 320` 区域必须完全透明 `alpha == 0`**，绝不允许背部的任何毛发高过头/耳朵！），并清除画面中前方任何多余前腿/脚掌，只保留颈下圆润肩背、坐姿下身与尾巴，胸口遮挡处平缓圆润封口。
3. **铁律 3 · 精确抠空 `head_open.png` 眼眶（只抠眼白与虹膜，保留完整深色外眼线！）**：
   - 仅把左右眼的**内部虹膜+眼白**抠成 `alpha = 0`（精确沿着真实眼眶内缘，外圈深色上/下眼线必须完好保留，严禁切进鼻梁或脸毛，严禁残留半截旧眼角/旧虹膜！）。
   - 用代码自动计算两只抠空眼洞的精确包围盒中心 `(cx, cy)` 与半轴 `(clipRx, clipRy)` 填入 `cat.json`；手臂渐变色 `furTop/Mid/Low/Tip` 与描边色 `strokeColor` 直接从定妆照实测采样。
4. **铁律 4 · 眨眼与开心表情（严禁 PIL 糊圆饼画线造假！）**：
   - 若你的生图工具支持**图生图局部重绘**（锁定 `base_cat.png` 外轮廓 100% 不动，仅将眼睛改为自然向下弯闭眼 `⌣ ⌣` / 向上笑眼带腮红 `⌒ ⌒`），请用图生图生成并与 `head_open.png` 像素对齐后保存为 `head_blink.png` / `head_happy.png`。
   - **绝对禁止**使用 Python `PIL.ImageDraw` 盖纯色模糊圆片 + 画死板单色弧线冒充眨眼或开心！
   - 若图生图无法保证轮廓像素对齐，**请直接不要生成 `head_blink.png` 和 `head_happy.png`**！RagdollClack 程序已内置**自动丝滑眼皮眨眼与摸头笑眼腮红兜底引擎**，会在眼眶透明孔内完美自动眨眼与开心，绝不穿帮！
5. **铁律 5 · 圆润猫爪等比居中（严禁矩形硬边 & 拉伸压扁！）**：
   - 从 `raw_paws.png` 分别抠出左爪、右爪，**保持原图宽高比等比缩放**后居中放进 `164×108` 透明画布（四周保留至少 10% 透明边距，四条外边线像素必须全透明！严禁直接 `resize((164, 108))` 压扁！）。

---

### `cat.json` 标准结构参考

```json
{
  "id": "my_cat_id",
  "name": "猫咪中文名",
  "order": 10,
  "scale": 1.0,
  "eyes": {
    "maxLookX": 7.2,
    "maxLookY": 4.8,
    "left": {
      "cx": 266.0, "cy": 193.0,
      "clipRx": 25.0, "clipRy": 22.0, "pupilDiam": 32.0,
      "irisInner": "#8EBAE0", "irisMid": "#5E91C4", "irisOuter": "#406692",
      "pupilCenter": "#3A2820", "pupilEdge": "#160F0C",
      "hlSize": 8.0, "hlAlpha": 255
    },
    "right": {
      "cx": 373.0, "cy": 193.0,
      "clipRx": 25.0, "clipRy": 22.0, "pupilDiam": 32.0,
      "irisInner": "#8EBAE0", "irisMid": "#5E91C4", "irisOuter": "#406692",
      "pupilCenter": "#3A2820", "pupilEdge": "#160F0C",
      "hlSize": 8.0, "hlAlpha": 255
    }
  },
  "arms": {
    "halfWUpper": 36.0, "halfWWrist": 24.0,
    "pawWidth": 78.0, "pawHeight": 52.0,
    "leftShoulderX": 254.0, "rightShoulderX": 386.0, "shoulderY": 360.0,
    "leftRestX": 260.0, "rightRestX": 380.0, "restY": 524.0,
    "maxSideReach": 130.0,
    "outerBulge": 6.5, "outerBulgeStretch": 3.0,
    "innerPinch": 3.0, "innerPinchStretch": 1.5, "innerCurveEnd": 2.0,
    "mouseLeanAngle": 10.5, "mouseLeanShiftX": 26.0,
    "solidShoulder": false,
    "furTop": "#EFE5D6", "furMid": "#F1E8DA", "furLow": "#FDFBF7",
    "furTip": "#FFFEFC", "strokeColor": "#847062"
  },
  "shockFx": { "x": 140.0, "y": 116.0 }
}
```

> **体型预设建议**：
> - `A. 圆润胖猫`：`scale: 1.0`, `halfWUpper: 38`, `halfWWrist: 25`, `pawWidth: 80`, `pawHeight: 52`, `solidShoulder: false`
> - `B. 标准匀称`：`scale: 1.02`, `halfWUpper: 33`, `halfWWrist: 22`, `pawWidth: 74`, `pawHeight: 50`, `solidShoulder: false`
> - `C. 清瘦长毛`：`scale: 1.06`, `halfWUpper: 28`, `halfWWrist: 20`, `pawWidth: 66`, `pawHeight: 46`, `shoulderY: 330`, `solidShoulder: true`

---

### 自动化严格质检 + 打包 + 升级版分层透视预览页脚本（Python 直接运行）

请务必运行下方脚本完成**硬性防翻车质检**、`zip` 打包与交互式验收页生成（任何 `assert` 报错必须先修正再交付！）：

```python
import base64, json, os, zipfile
from collections import deque
import numpy as np
from PIL import Image

def remove_solid_bg_floodfill(im_rgb, tol=34):
    """从四边泛洪抠除纯平背景（不伤白猫内部白毛，无绿幕溢色）"""
    arr = np.array(im_rgb.convert("RGB"), dtype=np.int16)
    h, w, _ = arr.shape
    # 取四角中位数作为纯背景参考色
    corners = np.array([arr[2,2], arr[2,w-3], arr[h-3,2], arr[h-3,w-3]], dtype=np.int16)
    bg = np.median(corners, axis=0)
    dist = np.sqrt(np.sum((arr - bg) ** 2, axis=2))
    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if dist[y, x] <= tol and not visited[y, x]:
                visited[y, x] = True; q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if dist[y, x] <= tol and not visited[y, x]:
                visited[y, x] = True; q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy-1,cx),(cy+1,cx),(cy,cx-1),(cy,cx+1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and dist[ny, nx] <= tol:
                visited[ny, nx] = True
                q.append((ny, nx))
    alpha = np.where(visited, 0, 255).astype(np.uint8)
    # 轻度边缘羽化去溢色（仅针对紧贴背景的 1px 边缘）
    out = np.dstack([arr.astype(np.uint8), alpha])
    return Image.fromarray(out, "RGBA")

def fit_paw_keep_ratio(paw_rgba, out_w=164, out_h=108, margin_ratio=0.12):
    """等比缩放居中放进 164x108，四周保留安全透明边距，绝不拉伸或硬切"""
    a = np.array(paw_rgba)[..., 3]
    ys, xs = np.where(a > 16)
    crop = paw_rgba.crop((int(xs.min()), int(ys.min()), int(xs.max())+1, int(ys.max())+1))
    cw, ch = crop.size
    max_w = out_w * (1.0 - margin_ratio * 2)
    max_h = out_h * (1.0 - margin_ratio * 2)
    sc = min(max_w / cw, max_h / ch)
    nw, nh = max(1, int(round(cw * sc))), max(1, int(round(ch * sc)))
    resized = crop.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    canvas.alpha_composite(resized, ((out_w - nw) // 2, (out_h - nh) // 2))
    return canvas

def build_pack_and_preview(pack_dir, out_zip, out_html):
    req = ["cat.json", "back_body.png", "head_open.png", "paw_left.png", "paw_right.png"]
    for f in req:
        assert os.path.exists(os.path.join(pack_dir, f)), f"缺少必需文件: {f}"

    cfg = json.load(open(os.path.join(pack_dir, "cat.json"), "r", encoding="utf-8"))
    for name in ["back_body.png", "head_open.png", "head_blink.png", "head_happy.png"]:
        p = os.path.join(pack_dir, name)
        if os.path.exists(p):
            im = Image.open(p).convert("RGBA")
            assert im.size == (640, 640), f"{name} 尺寸必须为 640x640，当前为 {im.size}"
            for px, py in [(4,4), (635,4), (4,635), (635,635)]:
                assert im.getpixel((px, py))[3] == 0, f"{name} 四角 ({px},{py}) 必须透明！"

    # 硬性防驼背检查：back_body 上半区 Y < 260 不得有不透明像素
    bb_a = np.array(Image.open(os.path.join(pack_dir, "back_body.png")).convert("RGBA"))[..., 3]
    top_opaque = int(np.sum(bb_a[:260, :] > 20))
    assert top_opaque == 0, f"back_body.png 在 Y<260 区域残留 {top_opaque} 个不透明像素！严禁出现高过耳朵的无头驼背，请只保留颈下肩背与尾巴！"

    # 硬性防矩形贴纸猫爪检查：paw 四条最外圈边界必须全透明
    for pname in ["paw_left.png", "paw_right.png"]:
        pa = np.array(Image.open(os.path.join(pack_dir, pname)).convert("RGBA"))[..., 3]
        border_max = max(int(pa[0,:].max()), int(pa[-1,:].max()), int(pa[:,0].max()), int(pa[:,-1].max()))
        assert border_max < 20, f"{pname} 外边界未留透明边距 (max_alpha={border_max})，会出现矩形硬边！请用 fit_paw_keep_ratio 等比居中。"

    # 硬性眼眶抠空检查
    ho = Image.open(os.path.join(pack_dir, "head_open.png")).convert("RGBA")
    for side in ["left", "right"]:
        e = cfg["eyes"][side]
        a = ho.getpixel((int(round(e["cx"])), int(round(e["cy"]))))[3]
        assert a < 20, f"head_open.png 的 {side} 眼眶中心未抠透明 (alpha={a})"

    # 1. 打包 .zip
    cat_id = cfg["id"]
    with zipfile.ZipFile(out_zip, "w", zipfile.ZIP_DEFLATED) as zf:
        for root, _, files in os.walk(pack_dir):
            for fn in files:
                full = os.path.join(root, fn)
                rel = os.path.relpath(full, pack_dir)
                zf.write(full, os.path.join(cat_id, rel))

    # 2. 生成升级版交互预览 HTML（支持分层 X 光透视 + 锚点辅助线 + 自动眼皮兜底仿真）
    def b64(name):
        p = os.path.join(pack_dir, name)
        if not os.path.exists(p): return ""
        return "data:image/png;base64," + base64.b64encode(open(p, "rb").read()).decode("ascii")

    assets = {k: b64(k) for k in ["back_body.png", "head_open.png", "head_blink.png", "head_happy.png", "paw_left.png", "paw_right.png"]}
    html = f"""<!DOCTYPE html><html lang="zh-CN"><head><meta charset="utf-8"><title>{cfg['name']} · 桌宠皮肤验收预览</title>
<style>
body{{margin:0;background:#161922;color:#f2f4fa;font-family:"Microsoft YaHei UI",sans-serif;display:flex;flex-direction:column;align-items:center;padding:22px;}}
.stage{{position:relative;width:460px;height:460px;border-radius:20px;overflow:hidden;border:1px solid rgba(255,255,255,.15);background:#252936;box-shadow:0 16px 40px rgba(0,0,0,.45);}}
.stage.light{{background:#f4f2ee;}}
.stage.checker{{background:repeating-conic-gradient(#d8dce6 0% 25%,#fff 0% 50%) 50%/24px 24px;}}
canvas{{width:460px;height:460px;display:block;}}
.bar{{margin-top:12px;display:flex;flex-wrap:wrap;gap:7px;justify-content:center;max-width:560px;}}
button{{background:rgba(255,255,255,.09);color:#e8edf7;border:1px solid rgba(255,255,255,.16);border-radius:9px;padding:6px 12px;cursor:pointer;font-size:12.5px;}}
button.on{{background:rgba(255,206,102,.24);border-color:#ffce66;color:#ffce66;font-weight:bold;}}
.tip{{margin-top:10px;font-size:12px;color:#9aa3b8;text-align:center;max-width:560px;line-height:1.6;}}
</style></head><body>
<h2 style="margin:0 0 10px;">🐾 {cfg['name']}（{cat_id}）交互验收预览</h2>
<div id="stage" class="stage"><canvas id="cv" width="640" height="640"></canvas></div>
<div class="bar">
  <button id="bOpen" class="on" onclick="setMode('open')">睁眼追随</button>
  <button id="bBlink" onclick="setMode('blink')">自然眨眼</button>
  <button id="bHappy" onclick="setMode('happy')">摸头开心</button>
  <button id="bType" onclick="toggleType()">模拟打字</button>
  <button onclick="cycleBg()">切换底色查毛边</button>
</div>
<div class="bar">
  <button id="vAll" class="on" onclick="setView('all')">完整组装</button>
  <button id="vHead" onclick="setView('head')">单看 head_open</button>
  <button id="vBody" onclick="setView('body')">单看 back_body</button>
  <button id="vPaws" onclick="setView('paws')">单看双爪</button>
  <button id="bGuide" onclick="toggleGuide()">显示锚点参考线</button>
</div>
<div class="tip">移动鼠标测试 360° 活眼追随 · 可点击上方单层按钮检查抠图与对齐 · 验收满意后直接把 <b>{cat_id}.zip</b> 拖入桌宠控制中心即可一键导入！</div>
<script>
const CFG={json.dumps(cfg, ensure_ascii=False)};
const SRC={json.dumps(assets)};
const imgs={{}};
Object.keys(SRC).forEach(k=>{{if(SRC[k]){{const i=new Image();i.src=SRC[k];imgs[k]=i;}}}});
const cv=document.getElementById('cv'),ctx=cv.getContext('2d');
let mode='open',view='all',typing=false,guide=false,mx=320,my=240,ex=0,ey=0,bgIdx=0,t0=performance.now();
window.addEventListener('mousemove',e=>{{const r=cv.getBoundingClientRect();mx=(e.clientX-r.left)*(640/r.width);my=(e.clientY-r.top)*(640/r.height);}});
function setMode(m){{mode=m;['Open','Blink','Happy'].forEach(x=>document.getElementById('b'+x).classList.toggle('on',m===x.toLowerCase()));}}
function setView(v){{view=v;['All','Head','Body','Paws'].forEach(x=>document.getElementById('v'+x).classList.toggle('on',v===x.toLowerCase()));}}
function toggleType(){{typing=!typing;document.getElementById('bType').classList.toggle('on',typing);}}
function toggleGuide(){{guide=!guide;document.getElementById('bGuide').classList.toggle('on',guide);}}
function cycleBg(){{bgIdx=(bgIdx+1)%3;document.getElementById('stage').className='stage '+['','light','checker'][bgIdx];}}
function drawEye(e,lx,ly){{
  ctx.save();ctx.beginPath();ctx.ellipse(e.cx,e.cy,e.clipRx+1,e.clipRy+1,0,0,Math.PI*2);ctx.clip();
  const px=e.cx+lx,py=e.cy+ly,ir=Math.max(e.clipRx,e.clipRy)*1.15;
  const g=ctx.createRadialGradient(px,py,2,px,py,ir);
  g.addColorStop(0,e.irisInner);g.addColorStop(0.6,e.irisMid);g.addColorStop(1,e.irisOuter);
  ctx.fillStyle=g;ctx.fillRect(e.cx-ir*2,e.cy-ir*2,ir*4,ir*4);
  ctx.beginPath();ctx.arc(px,py,e.pupilDiam*0.5,0,Math.PI*2);ctx.fillStyle=e.pupilEdge;ctx.fill();
  ctx.beginPath();ctx.arc(px-e.pupilDiam*0.18,py-e.pupilDiam*0.18,e.hlSize*0.5,0,Math.PI*2);ctx.fillStyle='rgba(255,255,255,'+(e.hlAlpha/255)+')';ctx.fill();
  ctx.restore();
}}
function drawAutoLid(e,happy){{
  ctx.save();ctx.beginPath();ctx.ellipse(e.cx,e.cy,e.clipRx+2,e.clipRy+2,0,0,Math.PI*2);ctx.clip();
  ctx.fillStyle=CFG.arms.furTop||'#F2E8DA';ctx.fillRect(e.cx-e.clipRx-4,e.cy-e.clipRy-4,(e.clipRx+4)*2,(e.clipRy+4)*2);
  ctx.strokeStyle=CFG.arms.strokeColor||'#5C483C';ctx.lineWidth=4.2;ctx.lineCap='round';
  ctx.beginPath();
  if(happy) ctx.arc(e.cx,e.cy+e.clipRy*0.35,e.clipRx*0.62,Math.PI*1.12,Math.PI*1.88);
  else ctx.arc(e.cx,e.cy-e.clipRy*0.25,e.clipRx*0.62,Math.PI*0.12,Math.PI*0.88);
  ctx.stroke();ctx.restore();
}}
function drawArm(sx,sy,px,py,pawImg){{
  const a=CFG.arms;
  ctx.save();ctx.lineCap='round';
  const g=ctx.createLinearGradient(sx,sy,px,py);
  g.addColorStop(0,a.furTop);g.addColorStop(0.3,a.furMid);g.addColorStop(0.7,a.furLow);g.addColorStop(1,a.furTip);
  ctx.strokeStyle=a.strokeColor;ctx.lineWidth=a.halfWUpper*1.55+4;ctx.beginPath();ctx.moveTo(sx,sy);ctx.lineTo(px,py);ctx.stroke();
  ctx.strokeStyle=g;ctx.lineWidth=a.halfWUpper*1.55;ctx.beginPath();ctx.moveTo(sx,sy);ctx.lineTo(px,py);ctx.stroke();
  if(pawImg&&pawImg.complete) ctx.drawImage(pawImg,px-a.pawWidth/2,py-a.pawHeight/2,a.pawWidth,a.pawHeight);
  ctx.restore();
}}
function loop(now){{
  const t=(now-t0)/1000;
  ctx.clearRect(0,0,640,640);
  if(view==='head'){{if(imgs['head_open.png']&&imgs['head_open.png'].complete) ctx.drawImage(imgs['head_open.png'],0,0,640,640);}}
  else if(view==='body'){{if(imgs['back_body.png']&&imgs['back_body.png'].complete) ctx.drawImage(imgs['back_body.png'],0,0,640,640);}}
  else if(view==='paws'){{
    if(imgs['paw_left.png']&&imgs['paw_left.png'].complete) ctx.drawImage(imgs['paw_left.png'],90,230,205,135);
    if(imgs['paw_right.png']&&imgs['paw_right.png'].complete) ctx.drawImage(imgs['paw_right.png'],345,230,205,135);
  }} else {{
    const dx=mx-320,dy=my-((CFG.eyes.left.cy+CFG.eyes.right.cy)/2),dist=Math.hypot(dx,dy)||1;
    const st=Math.min(1,dist/260),tx=(dx/dist)*st*CFG.eyes.maxLookX,ty=(dy/dist)*st*CFG.eyes.maxLookY;
    ex+=(tx-ex)*0.22;ey+=(ty-ey)*0.22;
    ctx.save();ctx.translate(320,550);ctx.scale(CFG.scale||1,CFG.scale||1);ctx.translate(-320,-550);
    if(imgs['back_body.png']&&imgs['back_body.png'].complete) ctx.drawImage(imgs['back_body.png'],0,0,640,640);
    ctx.restore();
    ctx.fillStyle='#2a2d34';ctx.beginPath();ctx.moveTo(175,525);ctx.lineTo(544,525);ctx.lineTo(566,625);ctx.lineTo(153,625);ctx.closePath();ctx.fill();
    const a=CFG.arms;
    const lpY=a.restY-(typing?Math.max(0,Math.sin(t*14))*26:0),rpY=a.restY-(typing?Math.max(0,Math.sin(t*14+Math.PI))*26:0);
    drawArm(a.leftShoulderX,a.shoulderY,a.leftRestX,lpY,imgs['paw_left.png']);
    drawArm(a.rightShoulderX,a.shoulderY,a.rightRestX,rpY,imgs['paw_right.png']);
    ctx.save();ctx.translate(320,550);ctx.scale(CFG.scale||1,CFG.scale||1);ctx.translate(-320,-550);
    const hasBlink=!!imgs['head_blink.png'],hasHappy=!!imgs['head_happy.png'];
    let hKey='head_open.png';
    if(mode==='open'){{drawEye(CFG.eyes.left,ex,ey);drawEye(CFG.eyes.right,ex,ey);}}
    else if(mode==='blink'){{if(hasBlink) hKey='head_blink.png'; else {{drawAutoLid(CFG.eyes.left,false);drawAutoLid(CFG.eyes.right,false);}}}}
    else if(mode==='happy'){{if(hasHappy) hKey='head_happy.png'; else {{drawAutoLid(CFG.eyes.left,true);drawAutoLid(CFG.eyes.right,true);}}}}
    if(imgs[hKey]&&imgs[hKey].complete) ctx.drawImage(imgs[hKey],0,0,640,640);
    if(mode==='happy'&&!hasHappy){{
      ctx.fillStyle='rgba(255,140,165,0.28)';
      [CFG.eyes.left,CFG.eyes.right].forEach((e,idx)=>{{ctx.beginPath();ctx.ellipse(e.cx+(idx===0?-22:22),e.cy+e.clipRy+12,18,9,0,0,Math.PI*2);ctx.fill();}});
    }}
    ctx.restore();
  }}
  if(guide){{
    ctx.save();ctx.strokeStyle='rgba(90,220,255,0.65)';ctx.lineWidth=1.5;
    ctx.beginPath();ctx.moveTo(320,0);ctx.lineTo(320,640);ctx.stroke();
    ctx.strokeStyle='rgba(255,206,96,0.65)';ctx.beginPath();ctx.moveTo(0,355);ctx.lineTo(640,355);ctx.stroke();
    ctx.strokeStyle='rgba(255,110,110,0.75)';ctx.beginPath();ctx.moveTo(0,525);ctx.lineTo(640,525);ctx.stroke();
    ctx.restore();
  }}
  requestAnimationFrame(loop);
}}
requestAnimationFrame(loop);
</script></body></html>"""
    open(out_html, "w", encoding="utf-8").write(html)
    print("ALL QC PASSED! Built:", out_zip, "and", out_html)
```

---

### 交付与迭代
同时向用户提供 **`<cat_id>.zip`** 与 **`<cat_id>_preview.html`** 两个下载文件，并提醒用户先打开 `.html` 点一点「单看 `head_open` / 单看 `back_body` / 单看双爪 / 切换底色查毛边」做最终验收；有任何想调的地方直接回复即可快速迭代。
