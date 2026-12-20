# Slow Build / 盖房变慢

- [English](#english) — 1. Features · 2. Install · 3. Limits · 4. Next
- [中文](#中文) — 一、功能 · 二、安装 · 三、局限 · 四、下一步

> Cities: Skylines 1.21.2-f5 (offline / non-Steam build). 城市天际线 1.21.2-f5（离线版）. Self-made, personal use. 自制，个人使用。

## English

**Slow Build 0.1.0** — Private buildings (residential, commercial, industrial, office) construct N times slower, default 20×, including upgrade rebuilds.

### 1. Features

- Each construction step advances with probability 1/N (vanilla uses integer division, so multiplying construction time would not work).
- Factor 1–50, toggle upgrades, statistics to log.

### 2. Install

Building on section 1, installing is a file copy. Tested on 1.21.2-f5 only.

1. Copy the release folder `SlowBuild` (dll + CitiesHarmony.API.dll if present) to `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\`.
2. Requires the Harmony mod (CitiesHarmony) unless the mod is read-only.
3. Enable it in Content Manager → Mods. All settings are in Options → Mod Settings and apply immediately.

### 3. Limits

- Only private buildings; city service buildings are unchanged.

### 4. Next

Report issues with the game's `output_log.txt`; the mod logs with its own prefix.

---

## 中文

**盖房变慢 0.1.0**：住宅、商业、工业、办公楼盖得更慢，默认慢 20 倍，楼升级重建也算。

### 一、功能

- 每个施工步按 1/N 的几率推进（原版是整数除法，直接乘施工时间会失真甚至盖不完）。
- 倍数 1–50、升级是否变慢、统计写日志。

### 二、安装

承接上一节，安装就是拷文件。只在 1.21.2-f5 上测过。

1. 把发布包里的 `SlowBuild` 文件夹（dll，以及附带的 CitiesHarmony.API.dll）拷到 `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\`。
2. 需要先装 Harmony（CitiesHarmony），只读类 mod 除外。
3. 在「内容管理器 → 模组」里勾选。设置都在「选项 → 模组设置」，改了立即生效。

### 三、局限

- 只管私人建筑，城市服务建筑不变。

### 四、下一步

遇到问题附上游戏的 `output_log.txt`，本 mod 的日志都带自己的前缀。
