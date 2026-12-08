<div align="center">

<img src="docs/assets/logo.png" width="104" alt="LiquidBattery-iOS Logo" />

# LiquidBattery-iOS

**为 Windows 11 打造的 Apple iOS 26 液态玻璃（Liquid Glass）无线外设电量托盘插件**  
免装臃肿官方驱动全家桶 · 自动发现 **2.4G 接收器 / 有线 / 蓝牙 HFP & BLE** 鼠标、键盘、手柄与耳机电量

<p>
  <a href="https://github.com/comic7-hh/LiquidBattery-iOS/releases/latest">
    <img src="https://img.shields.io/badge/Release-v2.0.1%20(7.4%20MB)-30D158?style=for-the-badge&logo=github" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2011-0A84FF?style=for-the-badge&logo=windows11&logoColor=white" alt="Windows 11" />
  <img src="https://img.shields.io/badge/.NET-10.0%20Win32%20HID-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/UI-React%2019%20%2B%20Framer%20Motion-61DAFB?style=for-the-badge&logo=react&logoColor=black" alt="React 19" />
  <img src="https://img.shields.io/badge/License-MIT-FFD60A?style=for-the-badge" alt="MIT License" />
</p>

<p>
  <a href="#-实机界面预览">界面预览</a> •
  <a href="#-核心亮点">核心亮点</a> •
  <a href="#-支持外设与协议矩阵">外设支持矩阵</a> •
  <a href="#-快速下载与安装">快速安装</a> •
  <a href="#-系统架构">系统架构</a> •
  <a href="#-本地开发与构建">本地开发</a> •
  <a href="#-roadmap">Roadmap</a>
</p>

</div>

---

## ✨ 实机界面预览

> 基于 Windows 11 原生 **DWM 硬件圆角 + 实时亚克力（Acrylic）背景透视** 与 **iOS 26 Liquid Glass 双层镜面折射高光** 构建，支持深色 / 浅色与 **7 种 Apple 强调色 + 自定义任意色盘**。

![主界面多模式与强调色实机预览](docs/assets/showcase-views.png)

![v2.0 电量历史曲线、所有设备三态管理与柔和提示音设置](docs/assets/showcase-features.png)

---

## 💡 为什么做这个工具？

在 Windows 上使用无线电竞键鼠、手柄与蓝牙耳机时，长期存在两个痛点：
1. **2.4G 接收器电量“黑盒”**：Windows 系统设置只能显示部分蓝牙设备电量，对于插 **2.4G USB 接收器** 的无线鼠标、机械键盘和游戏手柄完全无能为力，往往被迫同时常驻几个 GB 的各家官方驱动全家桶。
2. **传统托盘小工具颜值、动效与通知体验割裂**：常见硬件监控小工具要么是老旧直角灰框，要么缺乏续航估算、悬停预览、柔和提醒音与隐藏设备管理。

**LiquidBattery-iOS** 用不到 **8 MB** 的轻量分发包，将 **自动发现多品牌 2.4G / 蓝牙协议直读引擎**、**电量历史曲线与续航预测**、**无焦点托盘悬停速览卡**、**柔和泛音通知** 与 **120/144Hz 满帧 Apple iOS 26 液态玻璃交互** 融为一体。

---

## 🚀 核心亮点 (v2.0 全面升级)

- **🫧 iOS 26 Liquid Glass 光学材质 · 深浅色主题与自选强调色**
  - 调用 Windows 11 `DWMSBT_TRANSIENTWINDOW` 硬件亚克力与 `DWMWCP_ROUND` 硬件抗锯齿圆角，连同托盘右键菜单、悬停速览卡和灵动胶囊通知均保持统一毛玻璃圆角美学；
  - 支持 **跟随系统 / 深色 / 浅色** 三态切换与 **7 种 Apple 官方强调色球 + 任意取色器**，全局联动液态玻璃光晕、开关、按钮、滑块与圆角托盘菜单。
- **⚡ 零空白常驻秒弹 · 全屏游戏无打扰交互**
  - 常驻 DOM + 同步 `CoreWebView2` 消息直推架构：**点击或收起插件首帧即完整呈现电量画面**，彻底杜绝空白窗口闪烁与静置卡顿（隐藏态自动暂停一切动画，0% CPU/GPU）；
  - 支持 **`Alt + Shift + B` 全局呼出快捷键** 与开机 `--silent` 静默驻留托盘。
- **👀 鼠标悬停任务栏图标，一次查看所有设备**
  - 突破 Windows 原生托盘 Tooltip 63 字符限制：鼠标悬停在任务栏图标上即可弹出无焦点 DWM 亚克力圆角**速览卡片**，一眼看尽全部设备的百分比、连接协议、自定义色进度条与预计剩余续航（绝不抢占全屏游戏或输入焦点）。
- **🔔 带柔和提示音的灵动岛事件通知**
  - 内置零依赖实时合成的 **Apple / MagSafe 风格柔和泛音和弦**（支持设置页一键试听与静音），搭配无焦点桌面右下角灵动胶囊通知：
    - **电量耗尽前约 1 小时提醒**（优先依据实际活跃放电斜率精准倒计时，样本学习期自动兜底低电阈值）；
    - **开始充电时提醒**（接入电源瞬间温暖双音提示）；
    - **电量充满时提醒**（充至 100% 轻柔三和弦提醒拔线）。
- **📈 电量历史曲线与「充满一次能用多久」续航预测**
  - 轻量级环形时序记录（本地 `battery_history.json`，零重型数据库依赖），自动剔除夜间静置/休眠零耗电空窗，精准拟合活跃耗电斜率；
  - 设备详情页内置交互式 **24 小时 / 7 天渐变面积折线图**（悬停查任意时刻电量、绿色高亮充电段），直观呈现 **充满一次预计可用时长** 与 **当前预计剩余续航**。
- **🎨 独立设备配色、图标、真机图与任务栏隐藏**
  - 每个设备均可单独设置 **圆环/进度条自定义颜色**、**8 款 SF Symbols 矢量图标**（鼠标/键盘/手柄/入耳/头戴/音箱/麦克风/电脑）、自定义名称与本地透明真机图；
  - 支持一键 **「从任务栏图标隐藏」**（不参与右下角托盘红标预警）或从主列表移除。
- **🗂️ 「所有设备」管理中心 + 2.4G / 蓝牙实时自动发现**
  - 底层订阅 Windows USB、HID、Classic Bluetooth 与 BLE 接口到达事件，新插 2.4G 接收器或连上蓝牙设备秒级自动发现；
  - 「所有设备」页面清晰分三组呈现：**列表中的设备**、**已移除的设备（支持一键恢复 / 清除历史）** 以及 **发现但不受支持的设备**（自动标出未适配 2.4G 接收器、纯有线 USB 与无电量服务蓝牙，并支持一键复制 `VID:PID`）。

---

## 🎮 支持外设与协议矩阵

引擎采用模块化 `IBatteryProvider` 插件接口设计，目前已原生支持以下协议通道（并内置 **USB HID 底层报文诊断** 与 **不受支持设备自动识别**）：

| 品牌 / 生态 | 代表型号（含实机验证） | 连接方式 | 底层通信协议 | 支持指标 |
| :--- | :--- | :---: | :--- | :--- |
| **Logitech 罗技** | **GPW 2 (PRO X Superlight)** / GPW 3 / G304 / G502X / MX 系列 | 2.4G Lightspeed / Bolt / Unifying / 有线 | `HID++ 2.0` (`0x1004` Unified / `0x1001` 毫伏放电曲线 / `0x1000`) | 电量 % · 充电态 · 电芯 `mV` · 续航预测 |
| **Razer 雷蛇** | Viper V2/V3 Pro / DeathAdder V3 Pro / Basilisk V3 Pro 等 | 2.4G HyperSpeed / HyperPolling / 有线 | `OpenRazer 90-Byte Feature Report` (`0x07 0x80` / `0x84`) | 电量 % · 充电态 · 续航预测 |
| **ATK / VXE / VGN** | **ATK 蜻蜓 A9 Plus** / VXE R1 / VGN 蜻蜓 F1 系列 (`VID 373B`) | 2.4G NearLink 星闪 / CompX / 有线 | `ATK NearLink 64B` & `CompX 17B` (`Report 0x08`, Cmd `0x04`) | 电量 % · 充电态 · 电芯 `mV` · 续航预测 |
| **AULA 狼蛛 / CompX** | **狼蛛 F87 Pro** / F75 / F99 等三模机械键盘 (`3554:FA09`) | 2.4G 接收器 / 蓝牙 BLE / 有线状态识别 | `CompX 20-Byte Vendor HID` (`0xFF02`, `0x13 0x4A`) | 电量 % · 充电态 · 续航预测 |
| **Flydigi 飞智 & Xbox** | **飞智黑武士 4 Pro** / 八爪鱼系列 / Xbox Wireless 手柄 | 2.4G DInput / 2.4G XInput / 蓝牙 / 有线 | `Flydigi Vendor HID (0xFFA0)` + `XInputGetBatteryInformation` | 电量 % · 充电态 · XInput 档位 |
| **Sony PlayStation** | **PS5 DualSense** / DualSense Edge / PS4 DualShock 4 | USB 有线 / 蓝牙 / 2.4G 接收器 | `DualSense / DS4 Live Input Frame` (只读零打扰采样) | 电量 % · 充电态 · 续航预测 |
| **全系蓝牙耳机 & 键鼠** | **OPPO Enco Free4** / AirPods / Sony WH·WF / Keychron 等 | 经典蓝牙音频 / 低功耗蓝牙 BLE | `Bluetooth HFP` + `BLE GATT 0x180F` (`IsConnected` 精准过滤断连设备) | 实时电量 % · 续航预测 |
| **Windows 本机** | 笔记本电脑内置电池（设置页可选开关） | 内部电源总线 | `Win32 ACPI Power Status` | 电量 % · 交流电充电态 |

---

## 📦 快速下载与安装

1. 前往 [**Releases 页面**](https://github.com/comic7-hh/LiquidBattery-iOS/releases/latest) 下载最新的 `LiquidBattery-iOS-v2.0.1-win-x64.zip`。
2. 解压到任意固定目录，双击运行 **`LiquidBattery.exe`**（系统要求：Windows 11 + [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)，Windows 11 默认自带 Edge WebView2）。
3. 首次启动会自动弹出液态玻璃面板并在右下角生成动态环形电量托盘图标（建议将托盘图标从 `^` 折叠区拖到任务栏常显）：
   - **鼠标悬停托盘图标**：无焦点速览全部在线外设实时电量与预计剩余续航；
   - **左键单击托盘图标**（或按 **`Alt + Shift + B`**）：零空白瞬时弹出 / 收起液态玻璃面板；
   - **右键单击托盘图标**：打开圆角毛玻璃快捷菜单（刷新、切换真实设备图、管理开机自启、退出）。

---

## 🏗️ 系统架构

```mermaid
flowchart LR
    subgraph UI["前端渲染层 (React 19 + Framer Motion)"]
        A["常驻零空白 iOS 26 Liquid Glass Shell"]
        B["环形卡片 / 详细列表 / 历史曲线详情"]
        C["所有设备三态管理 / 强调色 & 音效设置"]
        A --> B --> C
    end

    subgraph Host[".NET 10 原生宿主层 (WPF + Win11 DWM)"]
        D["Win11 DWM 硬件圆角 & 实时 Acrylic"]
        E["WebView2 同步直推桥 (BridgeHost)"]
        F["悬停速览卡 / 灵动岛通知 / 柔和泛音合成器"]
    end

    subgraph Engine["自动发现与时序续航引擎 (Win32 SetupAPI / HID / XInput)"]
        G["USB / HID / BT / BLE 实时热插拔监听"]
        H["7 大外设 Provider + 不受支持设备归类"]
        I["BatteryHistoryStore 活跃放电斜率建模"]
    end

    UI <-->|"JSON 双向同步消息"| E
    D --- E
    F --- E
    E --> Engine
```

---

## 🛠️ 本地开发与构建

### 环境要求
- **OS**: Windows 11 (22H2 及以上)
- **SDK**: `.NET 10.0 SDK` + `Node.js >= 20`

### 开发模式（支持前后端代码修改自动热更新 / 自动重启）
克隆仓库后，先安装一次前端依赖，随后直接运行根目录的一键开发脚本 `dev.ps1`：

```powershell
cd frontend
npm install
cd ..

# 启动一键联调（前端 Vite HMR 秒级热更新 + 后端 dotnet watch 修改 .cs 代码自动重新编译并重启应用）
powershell -ExecutionPolicy Bypass -File .\dev.ps1
```

### 构建独立发布包 (`dist\`)
```powershell
powershell -ExecutionPolicy Bypass -File .\build-release.ps1
```
构建完成后，独立可执行程序与静态资源将输出至 `dist\LiquidBattery.exe`。

### 如何扩展一款新的 2.4G 外设协议？
只需在 `backend/Hardware/Providers/` 下新建一个实现 `IBatteryProvider` 接口的类（约 50 行代码），并注册到 `BatteryMonitorService.cs` 的 `_providers` 列表中即可。打开插件的 **「所有设备」** 即可一键复制未适配设备的 `VID:PID`，或在 **「USB HID 底层报文诊断」** 中查看完整接口报告长度。

---

## 🗺️ Roadmap

- [x] **v1.0**：Windows 11 原生 DWM 硬件圆角亚克力 + iOS 26 Liquid Glass 全套物理弹簧动效 + 7 大外设协议直读 + 真机透明图一键切换
- [x] **v2.0**：零空白常驻秒开架构 · 2.4G/蓝牙实时自动发现 · 托盘悬停速览浮窗 · 约 1 小时低电/开始充电/充满三类柔和提示音灵动通知 · 电量历史折线图与充满续航预测 · 每设备独立颜色/图标/任务栏隐藏 · 全局深浅色自选强调色 · 「所有设备」三态管理中心
- [ ] **v2.1**：外部 JSON 自定义 HID 报文规则加载器（免编译接入更多小众 2.4G 外设）
- [ ] **v2.2**：桌面壁纸层常驻小组件模式（Desktop Pin Widget）

---

## 📄 License

本项目基于 [MIT License](LICENSE) 开源，欢迎 Star ⭐、Fork 与提交新外设协议 PR！
