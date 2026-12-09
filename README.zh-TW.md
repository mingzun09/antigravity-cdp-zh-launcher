<div align="center">

# Antigravity CDP 無損中文啟動器

[简体中文](README.md) | [English](README.en.md) | **繁體中文**

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6.svg)](#快速使用)
[![Zero Patch](https://img.shields.io/badge/Binary-Zero%20Modification-brightgreen.svg)](#安全準則)

專為 Windows 版 **Google Antigravity** 打造的單檔案無損中文啟動器：雙擊即可全介面中文化（內建簡體中文詞庫），不修改官方安裝檔案、不破壞數位簽章，並支援跨電腦動態識別安裝路徑。

</div>

---

## 核心特性

- **零改包、零破簽（帳號安全友善）**：不修改、不解包、不替換官方安裝目錄下的 `resources\app.asar` 或任何二進位檔案，完整保留官方數位簽章；僅透過本機 `127.0.0.1:58321` Chrome DevTools Protocol (CDP) 在前端渲染層動態注入 UI 翻譯。
- **無黑框靜默守護與處理程序解耦**：採用 Windows GUI 子系統與系統匣圖示執行，雙擊不彈出終端機黑框；透過 Win32 處理程序脫離機制（`DETACHED_PROCESS | CREATE_NEW_PROCESS_GROUP`）啟動用戶端，退出系統匣守護**絕不會連帶關閉 Antigravity 用戶端**。
- **開箱即用單檔案（含專屬圖示）**：內建高畫質多解析度應用程式圖示、翻譯腳本與詞庫，編譯產物僅約 `0.62 MB` 的單一 `.exe`，目標電腦無需安裝 Node.js、Python 或 Go，雙擊即可執行。
- **跨電腦動態路徑識別**：無任何寫死的使用者名稱或磁碟代號，依序自動定位 `Antigravity.exe`：
  1. 正在執行的 `Antigravity` 處理程序真實路徑；
  2. 系統環境變數目錄（`%LOCALAPPDATA%`、`%ProgramFiles%`、`%ProgramFiles(x86)%`、`%USERPROFILE%`）；
  3. Windows 登錄檔（`App Paths` 與 `Uninstall` 安裝記錄）；
  4. 若安裝於自訂路徑，自動彈出檔案選擇對話框供手動指定。
- **正文嚴格隔離**：僅翻譯選單、側邊欄、設定項、權限彈窗等固定介面元件，自動跳過程式碼編輯區、輸入框與 AI 回覆正文；點擊標題列翻譯圖示可隨時切換中/英文。

---

## 安全準則

1. **純本機執行**：啟動器與注入腳本均不發起任何外部網路請求，不讀取本機登入憑證（Token）或 Cookie。
2. **隨時可逆**：關閉本啟動器並以官方捷徑啟動 Antigravity，即可 100% 恢復純原版英文狀態，不在系統或安裝目錄留下任何補丁殘留。
3. **可驗證建置**：所有原始碼公開可審計，可使用 Windows 內建的 .NET Framework 4.x 編譯器離線編譯，或核對 Release 頁面的 `SHA256SUMS.txt`。

---

## 快速使用

### 方式一：直接下載執行（推薦）

1. 前往 [Releases](../../releases/latest) 下載 `Antigravity-Hans-Launcher.exe`。
2. 建議核對 `SHA256SUMS.txt` 校驗檔案完整性。
3. **雙擊執行** `Antigravity-Hans-Launcher.exe`：
   - 無任何終端機視窗彈出，啟動並完成中文化後會在桌面右下角系統匣顯示專屬圖示；
   - 若 Antigravity 已開啟但未啟用除錯連接埠，程式會安全關閉現有視窗後自動以除錯模式重啟；
   - 右鍵點擊系統匣圖示可隨時選擇「退出漢化守護（保留用戶端執行）」，不會影響 Antigravity 正常運作；當 Antigravity 全部關閉後，系統匣守護也會自動結束。

### 方式二：從原始碼本機編譯（無需額外安裝編譯器）

Windows 10 / 11 系統內建 .NET Framework 4.x 編譯器（`csc.exe`），複製本倉庫後直接執行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build-exe.ps1
```

或雙擊倉庫根目錄下的 `build-exe.bat`，編譯產物將生成於 `dist\Antigravity-Hans-Launcher.exe`（同時生成 `dist\SHA256SUMS.txt`）。

---

## 致謝與授權條款

- 本專案啟動器原始碼採用 **[MIT License](LICENSE)** 授權。
- 介面翻譯引擎與詞庫源自開源專案 [yuexps/Antigravity-Hans](https://github.com/yuexps/Antigravity-Hans)，基礎編輯器在地化詞條包含 Microsoft VS Code Localization Packs（MIT License），詳見 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
