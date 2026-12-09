<div align="center">

# Antigravity CDP 无损中文启动器

**简体中文** | [English](README.en.md) | [繁體中文](README.zh-TW.md)

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6.svg)](#快速使用)
[![Zero Patch](https://img.shields.io/badge/Binary-Zero%20Modification-brightgreen.svg)](#安全准则)

专为 Windows 版 **Google Antigravity** 打造的单文件无损中文启动器：双击即可全界面汉化，不修改官方安装文件、不破坏数字签名、跨电脑动态识别安装路径。

</div>

---

## 核心特性

- **零改包、零破签（账号安全友好）**：不修改、不解包、不替换官方安装目录下的 `resources\app.asar` 或任何二进制文件，保持官方数字签名完整；仅通过本地 `127.0.0.1:58321` Chrome DevTools Protocol (CDP) 在前端渲染层动态注入 UI 翻译。
- **无黑框静默守护与进程解耦**：采用 Windows GUI 子系统与系统托盘图标运行，双击不弹出终端黑框；通过 Win32 进程脱离机制（`DETACHED_PROCESS | CREATE_NEW_PROCESS_GROUP`）拉起客户端，退出托盘守护**绝不会连带关闭 Antigravity 客户端**。
- **开箱即用单文件（含专属图标）**：内置高清多分辨率应用图标、汉化脚本与词库，编译产物仅约 `0.62 MB` 的单个 `.exe`，目标电脑无需安装 Node.js、Python 或 Go，双击即可运行。
- **跨电脑动态路径识别**：无任何硬编码用户名或盘符，自动按以下顺序定位 `Antigravity.exe`：
  1. 正在运行的 `Antigravity` 进程真实路径；
  2. 系统环境变量目录（`%LOCALAPPDATA%`、`%ProgramFiles%`、`%ProgramFiles(x86)%`、`%USERPROFILE%`）；
  3. Windows 注册表（`App Paths` 与 `Uninstall` 安装记录）；
  4. 未在常规路径找到时，自动弹出文件选择对话框供手动指定。
- **正文严格隔离**：仅翻译菜单、侧边栏、设置项、权限弹窗等固定界面组件，自动跳过代码编辑区、输入框与 AI 回复正文；点击标题栏翻译图标可随时切换中/英文。

---

## 安全准则

1. **纯本地运行**：启动器与注入脚本均不发起任何外部网络请求，不读取本地登录凭证（Token）或 Cookie。
2. **随时可逆**：关闭本启动器并以官方快捷方式启动 Antigravity，即可 100% 恢复纯原版英文状态，不在系统或安装目录留下任何补丁残留。
3. **可验证构建**：所有源码公开可审计，可使用 Windows 系统自带的 .NET Framework 4.x 编译器离线从源码编译，或核对 Release 页的 `SHA256SUMS.txt`。

---

## 快速使用

### 方式一：直接下载运行（推荐）

1. 前往 [Releases](../../releases/latest) 下载 `Antigravity-Hans-Launcher.exe`。
2. 建议核对 `SHA256SUMS.txt` 校验文件完整性。
3. **双击运行** `Antigravity-Hans-Launcher.exe`：
   - 无任何终端窗口弹出，客户端拉起并完成汉化后会在桌面右下角系统托盘显示专属图标；
   - 若 Antigravity 已打开但未开启调试端口，程序会安全关闭现有窗口后自动以调试模式重启；
   - 右键点击托盘图标可随时选择「退出汉化守护（保留客户端运行）」，不会影响 Antigravity 正常工作；当 Antigravity 全部关闭后，托盘守护也会自动退出。

### 方式二：从源码本地编译（无需额外安装编译器）

Windows 10 / 11 系统自带 .NET Framework 4.x 编译器（`csc.exe`），克隆本仓库后直接执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build-exe.ps1
```

或直接双击仓库根目录下的 `build-exe.bat`，编译产物将生成在 `dist\Antigravity-Hans-Launcher.exe`（同时生成 `dist\SHA256SUMS.txt`）。

---

## 项目结构

```text
.
├── assets/
│   ├── app.ico                         # 多分辨率程序与托盘图标
│   ├── app.manifest                    # Windows DPI 感知与权限清单
│   └── generate-icon.ps1               # 图标离线生成脚本
├── src/
│   └── Program.cs                      # C# 无窗口托盘守护与本地 CDP 注入器源码
├── resources/
│   ├── antigravity-hans-overlay.js     # 主界面 DOM 实时翻译引擎与词库
│   └── swarm-overlay.js                # Swarm 面板翻译脚本
├── build-exe.ps1                       # PowerShell 单文件编译与哈希生成脚本
├── build-exe.bat                       # Windows 一键编译批处理入口
├── LICENSE                             # MIT 开源许可证
└── THIRD_PARTY_NOTICES.md              # 第三方开源资源声明
```

---

## 致谢与许可证

- 本项目启动器代码采用 **[MIT License](LICENSE)** 开源。
- 界面翻译引擎与词库源自开源项目 [yuexps/Antigravity-Hans](https://github.com/yuexps/Antigravity-Hans)，基础编辑器本地化词条包含 Microsoft VS Code Localization Packs（MIT License），详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
