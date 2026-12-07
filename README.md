<div align="center">

<img src="docs/assets/logo.png" width="104" alt="LiquidBattery-iOS Logo" />

# LiquidBattery-iOS

**为 Windows 11 打造的 Apple iOS 26 液态玻璃（Liquid Glass）无线外设电量托盘插件**  
免装臃肿官方驱动全家桶 · 原生直读 **2.4G USB 接收器 / 有线 / 蓝牙 HFP & BLE** 鼠标、键盘、手柄与耳机电量

<p>
  <a href="https://github.com/comic7-hh/LiquidBattery-iOS/releases/latest">
    <img src="https://img.shields.io/badge/Release-v1.0.0%20(7.4%20MB)-30D158?style=for-the-badge&logo=github" alt="Latest Release" />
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

> 基于 Windows 11 原生 **DWM 硬件圆角 + 实时亚克力（Acrylic）背景透视** 与 **iOS 26 Liquid Glass 双层镜面折射高光** 构建，支持深色 / 浅色随系统自动切换。

![主界面多模式实机预览](docs/assets/showcase-views.png)

![灵动详情页与偏好设置预览](docs/assets/showcase-features.png)

---

## 💡 为什么做这个工具？

在 Windows 上使用无线电竞键鼠、手柄与蓝牙耳机时，长期存在两个痛点：
1. **2.4G 接收器电量“黑盒”**：Windows 系统设置只能显示部分蓝牙设备电量，对于插 **2.4G USB 接收器** 的无线鼠标、机械键盘和游戏手柄完全无能为力，往往被迫同时常驻几个 GB 的各家官方驱动全家桶。
2. **传统托盘小工具颜值与手感割裂**：常见硬件监控小工具要么是老旧直角灰框，要么套壳卡顿掉帧、静置唤醒慢半拍。

**LiquidBattery-iOS** 用不到 **8 MB** 的分发包，把 **底层多品牌私有 USB HID 协议直读引擎** 与 **120/144Hz 满帧 Apple iOS 26 液态玻璃交互动效** 合二为一。

---

## 🚀 核心亮点

- **🫧 iOS 26 Liquid Glass 光学材质 & 纯 GPU 硬件直通**
  - 底层调用 Windows 11 `DWMSBT_TRANSIENTWINDOW` 硬件亚克力与 `DWMWCP_ROUND` 硬件抗锯齿圆角，连同托盘右键快捷菜单也采用全圆角毛玻璃重绘。
  - 外框与每张设备卡片均配备**指针跟随动态镜面流光（Pointer Specular Sheen）**与折射内高光边缘，全程走 GPU `transform / opacity` 合成，锁满屏幕高刷。
- **🎯 1:1 复刻级 Apple 弹簧物理动效**
  - 右下角托盘锚点果冻弹簧缩放弹出/失焦顺滑收起；
  - 卡片错峰弹性浮现（Staggered Spring）与按压物理阻尼回弹；
  - 点击任意卡片通过 **Shared Layout (`layoutId`) 灵动岛式无缝形态变形**展开详情页，底层主页自动景深后退虚化；
  - 细节控复刻：按住时圆球横向微拉长的原生 iOS `UISwitch`、弹性滑块分段控制器、12 瓣经典 `UIActivityIndicatorView` 旋转加载器、等宽数字（`tabular-nums`）平滑滚动与低电量/充电呼吸光晕。
- **🖼️ 真机透明实物图 / SF Symbols 极简图标一键切换**
  - 内置高清透明底真机缩略图（罗技 GPW 2、狼蛛 F87 Pro、ATK 蜻蜓 A9 Plus、飞智黑武士 4 Pro、OPPO Enco Free4 等），主界面右上角、托盘右键菜单与设置页均可**一键秒切**实物图或极简矢量风；
  - 支持在设备详情页为**任意外设上传自定义本地图片**与自定义别名。
- **⚡ `< 10ms` 瞬时秒弹 · 全屏游戏快捷键 · 智能休眠缓存**
  - 开机 `--silent` 静默驻留右下角托盘，隐藏态 **0% CPU/GPU 占用**，点击托盘随时 `< 10ms` 零停顿秒开；
  - 内置 **`Alt + Shift + B` 全局呼出快捷键**（可在设置开关），全屏打游戏无需切出桌面即可瞄一眼手柄/鼠标剩余电量；
  - 外设静置进入无线省电休眠时自动保留磁盘持久化电量快照并标注月亮角标，唤醒或插拔 USB 接收器（`WM_DEVICECHANGE`）自动无感刷新；
  - 外设跌破预警阈值（默认 `20%`）自动推送 Windows 系统托盘低电量提醒与顶部红色胶囊预警横幅。

---

## 🎮 支持外设与协议矩阵

引擎采用模块化 `IBatteryProvider` 插件接口设计，目前已原生支持以下协议通道（并内置 **USB HID 硬件诊断面板** 方便快速查看任意新设备的 `VID:PID` 与 `UsagePage`）：

| 品牌 / 生态 | 代表型号（含实机验证） | 连接方式 | 底层通信协议 | 支持指标 |
| :--- | :--- | :---: | :--- | :--- |
| **Logitech 罗技** | **GPW 2 (PRO X Superlight)** / GPW 3 / G304 / G502X / MX 系列 | 2.4G Lightspeed / Bolt / Unifying / 有线 | `HID++ 2.0` (`0x1004` Unified / `0x1001` 毫伏放电曲线 / `0x1000`) | 电量 % · 充电态 · 电芯 `mV` 电压 |
| **Razer 雷蛇** | Viper V2/V3 Pro / DeathAdder V3 Pro / Basilisk V3 Pro 等 | 2.4G HyperSpeed / HyperPolling / 有线 | `OpenRazer 90-Byte Feature Report` (`0x07 0x80` / `0x84`) | 电量 % · 充电态 |
| **ATK / VXE / VGN** | **ATK 蜻蜓 A9 Plus** / VXE R1 / VGN 蜻蜓 F1 系列 (`VID 373B`) | 2.4G NearLink 星闪 / CompX / 有线 | `ATK NearLink 64B` & `CompX 17B` (`Report 0x08`, Cmd `0x04`) | 电量 % · 充电态 · 电芯 `mV` 电压 |
| **AULA 狼蛛 / CompX** | **狼蛛 F87 Pro** / F75 / F99 等三模机械键盘 (`3554:FA09`) | 2.4G 接收器 / 蓝牙 BLE / 有线状态识别 | `CompX 20-Byte Vendor HID` (`0xFF02`, `0x13 0x4A`) | 电量 % · 充电态 *(注：有线模式识别供电态)* |
| **Flydigi 飞智 & Xbox** | **飞智黑武士 4 Pro** / 八爪鱼系列 / Xbox Wireless 手柄 | 2.4G DInput / 2.4G XInput / 蓝牙 / 有线 | `Flydigi Vendor HID (0xFFA0)` + `XInputGetBatteryInformation` | 电量 % · 充电态 · XInput 档位 |
| **Sony PlayStation** | **PS5 DualSense** / DualSense Edge / PS4 DualShock 4 | USB 有线 / 蓝牙 / 2.4G 接收器 | `DualSense / DS4 Live Input Frame` (只读零打扰采样) | 电量 % · 充电态 |
| **全系蓝牙耳机 & 键鼠** | **OPPO Enco Free4** / AirPods / Sony WH·WF / Keychron 等 | 经典蓝牙音频 / 低功耗蓝牙 BLE | `Bluetooth HFP` + `BLE GATT 0x180F` (`IsConnected` 精准过滤断连设备) | 实时电量 % |
| **Windows 本机** | 笔记本电脑内置电池（设置页可选开关） | 内部电源总线 | `Win32 ACPI Power Status` | 电量 % · 交流电充电态 |

---

## 📦 快速下载与安装

1. 前往 [**Releases 页面**](https://github.com/comic7-hh/LiquidBattery-iOS/releases/latest) 下载最新的 `LiquidBattery-iOS-v1.0.0-win-x64.zip`。
2. 解压到任意固定目录，双击运行 **`LiquidBattery.exe`**（系统要求：Windows 11 + [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)，Windows 11 默认自带 Edge WebView2）。
3. 首次启动会自动弹出液态玻璃面板并在右下角生成动态环形电量托盘图标（建议将托盘图标从 `^` 折叠区拖到任务栏常显）：
   - **左键单击托盘图标**（或按 **`Alt + Shift + B`**）：弹出 / 收起液态玻璃面板；
   - **右键单击托盘图标**：打开圆角毛玻璃快捷菜单（刷新、切换真实设备图、管理开机自启、退出）。

---

## 🏗️ 系统架构

```mermaid
flowchart LR
    subgraph UI["前端渲染层 (React 19 + Framer Motion)"]
        A["iOS 26 Liquid Glass Shell"]
        B["环形卡片 / 详细列表 / 灵动详情"]
        C["真实设备图 & 自定义图引擎"]
        A --> B --> C
    end

    subgraph Host[".NET 10 原生宿主层 (WPF + Win11 DWM)"]
        D["Win11 DWM 硬件圆角 & 实时 Acrylic"]
        E["WebView2 纯 GPU 直通桥 (BridgeHost)"]
        F["动态环形托盘 & 圆角右键菜单 & Alt+Shift+B"]
    end

    subgraph Engine["多协议硬件探测引擎 (Win32 SetupAPI / Hid.dll / XInput)"]
        G["Logitech HID++ 2.0"]
        H["Razer 90B Control"]
        I["CompX / 狼蛛 & ATK NearLink"]
        J["Flydigi 0xFFA0 / Sony DualSense / XInput"]
        K["Bluetooth HFP & BLE GATT (IsConnected 过滤)"]
    end

    UI <-->|"JSON 双向消息"| E
    D --- E
    F --> E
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
只需在 `backend/Hardware/Providers/` 下新建一个实现 `IBatteryProvider` 接口的类（约 50 行代码），并注册到 `BatteryMonitorService.cs` 的 `_providers` 列表中即可。你也可以打开插件设置中的 **「USB HID 硬件诊断」** 直接查看目标接收器的 `VID:PID`、`UsagePage` 与输入/输出报文长度。

---

## 🗺️ Roadmap

- [x] Windows 11 原生 DWM 硬件圆角亚克力 + iOS 26 Liquid Glass 全套物理弹簧动效
- [x] 罗技 / 雷蛇 / ATK&VXE / 狼蛛&CompX / 飞智 / Xbox / PS5 DualSense / 蓝牙 HFP & BLE 多协议直读
- [x] 真机透明实物图与极简矢量图标一键切换 + 自定义图片上传
- [x] 开机静默自启动、`Alt + Shift + B` 全局呼出与后台低电量系统预警
- [ ] **v1.1**：24 小时电量放电曲线与剩余续航时间智能预估
- [ ] **v1.2**：外部 JSON 自定义 HID 报文规则加载器（免编译接入冷门无线外设）
- [ ] **v1.3**：桌面壁纸层常驻小组件模式（Desktop Pin Widget）

---

## 📄 License

本项目基于 [MIT License](LICENSE) 开源，欢迎 Star ⭐、Fork 与提交新外设协议 PR！
