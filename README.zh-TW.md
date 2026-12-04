# XXMI Skin Manager

[English](README.md) | **繁體中文**

給 **XXMI / 3DMigoto** 遊戲使用的造型 mod 管理器，根據 [JASM（Just Another Skin Manager）](https://github.com/Jorixon/JASM) 的功能與操作方式獨立重新製作。

- **接續 JASM：** 使用和 JASM 相同的 mod 設定檔與預設組合格式，可以直接接手 JASM 管理的 mod，不需要搬動任何檔案。
- **不限遊戲：** 任何使用 XXMI 或 3DMigoto 的遊戲都能管理，例如原神、崩壞：星穹鐵道、鳴潮、絕區零、崩壞3rd、明日方舟：終末地。
- **透過 XXMI Launcher 啟動遊戲：** 直接讀取 XXMI 的設定，自動找到 Mods 資料夾與 `d3dx_user.ini`。

> [!WARNING]
> **使用前請先備份你的 Mods 資料夾。**

## 專案狀態

- 目前是第一個公開版本（v1.0.0）。
- 程式介面目前只有**繁體中文**。
- 原始碼公開，但**只允許非商業用途**（見[授權](#授權)）。
- 這是**非官方**的粉絲專案，與 JASM、XXMI，以及各遊戲的開發商都沒有關係。

## 為什麼做這個專案

JASM 是很好用的造型 mod 管理器，但作者已經不再積極開發與維護，而且它只支援原神、崩壞：星穹鐵道、鳴潮、絕區零四款遊戲，新遊戲（例如明日方舟：終末地）無法使用，也沒有完整支援 XXMI。

XXMI Skin Manager 參考 JASM 的功能與操作方式，用相同的技術（C# + WinUI 3）重新製作，並且：

- 不內建任何遊戲的角色資料，角色由你自己建立，或從 JASM 的公開資料庫匯入，所以任何遊戲都能用。
- 直接支援 XXMI Launcher 啟動遊戲。
- 保留 JASM 的檔案格式，原本的 JASM 使用者可以無痛轉移。

## 功能

- 原生 Windows 程式，深色主題，單一 exe，不需要安裝
- 角色總覽：角色卡片、搜尋、**屬性圖示篩選列**（可以多選）、依屬性 / 分類 / 稀有度分組、釘選角色
- 排序方式和 JASM 相同：名稱、mod 數量、最近新增 mod、上線日期、稀有度；Others 固定在最前面，接著是釘選的角色
- 直接把壓縮檔（zip / rar / 7z）、資料夾或 GameBanana 網址**拖進程式**安裝，會自動判斷是哪個角色
- 自動把未分類的 mod 歸到對應角色的資料夾，可以在角色之間移動 mod
- 從程式直接**透過 XXMI Launcher 啟動遊戲**
- 監看 Mods 資料夾，新增或移除 mod 時自動更新畫面
- 查看與**修改 mod 的按鍵**（修改前自動備份 ini），可以替每個按鍵與狀態寫備註
- 保存 / 還原 mod 的按鍵狀態（`d3dx_user.ini`），切換預設組合時可以自動同步
- 預設組合：建立、套用、唯讀、複製、找回遺失的 mod
- GameBanana：程式內下載與安裝、每 2 小時自動檢查更新
- 單選模式、遊戲內造型、同時啟用多個 mod 的衝突提醒
- 圖庫檢視、Mod 總覽樹、自訂指令
- 匯出（複製）所有 mod 到指定資料夾，可以移除管理器設定檔
- 用 F10 或程式內的按鈕重新載入 mod（會先切換到遊戲視窗再送出 F10，不需要另外的程式）

## 快捷鍵

- **空白鍵**：在角色頁，開 / 關選取的 mod
- **F10**：讓遊戲重新載入 mod
- **F5**：在角色頁，從硬碟重新讀取這個角色的 mod
- **Ctrl + F**：搜尋
- **Esc**：在角色頁，返回角色總覽
- **Delete**：在角色頁，把選取的 mod 移到垃圾桶
- **Ctrl + S**：在 mod 面板，儲存修改

## 下載

到 [Releases](../../releases) 下載最新的 `XXMISkinManager-vX.Y.Z-win-x64.zip`，解壓縮到任何資料夾，執行 `XXMISkinManager.exe` 即可，不需要安裝。

- 如果單一 exe 無法啟動，請改下載 `-folder.zip` 版本。
- 程式資料都存在 exe 旁邊的 `XSM_Data` 資料夾，可以整個資料夾帶著走。

## 系統需求

- Windows 10（1809 以上）或 Windows 11，64 位元
- [XXMI Launcher](https://github.com/SpectrumQT/XXMI-Launcher)（建議），或任何 3DMigoto 環境
- 不需要另外安裝 .NET 或 Windows App SDK（已包含在程式中）
- Windows 10 若無法顯示 webp 圖片，請安裝 [WebP 影像延伸模組](https://apps.microsoft.com/detail/9pg2dk419drg)

## 第一次使用

### 從 JASM 轉移

1. 在歡迎頁按「**從 JASM 匯入**」，程式會自動找到這台電腦的 JASM 資料（`%LOCALAPPDATA%\JASM`）。
2. 選擇要匯入的遊戲後按「匯入」。
   - JASM 的 Mods 資料夾會直接沿用，**不會搬動任何 mod**。
   - 會匯入預設組合、自訂角色，以及 JASM 的完整角色清單、名稱、別名、頭像、屬性圖示（從 JASM 的 GitHub 下載）。

### 新增遊戲

1. 在歡迎頁或「設定」按「**新增遊戲**」。
2. 選擇 XXMI 的模型匯入器，例如：

   | 遊戲 | 模型匯入器 |
   |---|---|
   | 原神 | GIMI |
   | 崩壞：星穹鐵道 | SRMI |
   | 鳴潮 | WWMI |
   | 絕區零 | ZZMI |
   | 崩壞3rd | HIMI |
   | 明日方舟：終末地 | EFMI |

3. 按「**依 XXMI 設定自動填入資料夾**」，程式會自動找到 Mods 資料夾。
4. JASM 不支援的遊戲（例如終末地）請到「**角色管理**」新增角色，並在「**屬性管理**」設定屬性與圖示。

## 和 JASM 的相容性

| 項目 | 說明 |
|---|---|
| mod 設定檔 | 使用相同的 `.JASM_ModConfig.json`（名稱、作者、網址、預覽圖、備註、按鍵狀態），兩邊可以互相沿用 |
| 預設組合 | 使用相同的 JSON 格式，可以從 JASM 匯入 |
| 資料夾結構 | 支援 JASM 的 `Mods\分類\角色\mod`，也支援一般的 `Mods\角色\mod` |
| 開關 mod | 和 JASM 一樣，在資料夾名稱前加上或移除 `DISABLED_` |
| 角色資料 | 不內建，可以從 JASM 的公開資料庫匯入，或自己建立 |
| F10 重新載入 | 不需要 JASM 的 Elevator 程式，由主程式直接送出 |

## 資料存放位置

| 資料 | 位置 |
|---|---|
| 程式設定、預設組合、屬性圖示、垃圾桶、下載快取、紀錄檔 | exe 旁邊的 `XSM_Data\` |
| mod 資料（和 JASM 相同格式） | 每個 mod 資料夾裡的 `.JASM_ModConfig.json` |
| 本程式額外的 mod 資料（按鍵備註） | 每個 mod 資料夾裡的 `.xsm_mod.json` |
| 角色資料（名稱、別名、屬性、造型…） | 每個角色資料夾裡的 `.xsm_character.json` 與 `.xsm_avatar.*` |

刪除 mod 時會先移到 `XSM_Data\Games\遊戲\Trash`，需要時可以搬回去。匯出 mod 時可以選擇移除 `.JASM_` 與 `.xsm_` 開頭的設定檔。

## 限制與注意事項

- 角色資料可以從 JASM 的公開資料庫匯入，但 JASM 已停止更新，之後推出的新角色需要自己在「角色管理」新增。
- 如果遊戲以系統管理員身分執行，本程式也要以系統管理員身分執行，F10 才送得進去（「設定」頁有按鈕）。
- 以系統管理員身分執行時，Windows 不允許從檔案總管拖放檔案進來，請改用「新增壓縮檔」按鈕。
- 變更主題後需要重新啟動程式。
- 這個程式還沒有經過大量測試，一定會有錯誤，遇到問題歡迎到 [Issues](../../issues) 回報。

## 從原始碼建置

1. 安裝 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（x64）。
2. 下載這個倉庫：`git clone` 或下載 zip。
3. 執行 `build.bat`，產生單一 exe（在 `dist\single\`）；或執行 `build.bat folder`，產生資料夾版本（在 `dist\folder\`）。

推送 `v1.0.0` 這類標籤時，GitHub Actions 會自動建置並建立 Release（見 `.github/workflows/release.yml`）。

## 常見問題

### 按 F10 沒有反應

- 如果遊戲以系統管理員身分執行，本程式也必須以系統管理員身分執行。
- 3DMigoto 只在遊戲視窗位於前景時接受按鍵，程式會先切換到遊戲視窗再送出 F10。如果找不到遊戲視窗，請到「設定 → 遊戲 → 編輯」填寫「遊戲程序名稱」。

### 解壓縮後的檔名是亂碼

有些舊的 zip 沒有標記檔名的編碼。請到「設定 → 壓縮檔中文檔名」調整。

### 匯入 JASM 後角色清單是空的

請確認可以連上網路（需要從 JASM 的 GitHub 下載角色資料），然後到「角色管理 → 從 JASM 匯入」再匯入一次。

### 可以和 JASM 同時使用嗎？

可以，兩邊讀寫相同格式的 mod 設定檔。但請不要兩個程式同時開著操作同一個 Mods 資料夾。

## 免責聲明

- 這是非官方的粉絲專案，與 HoYoverse、Hypergryph / GRYPHLINE、Kuro Games、GameBanana、JASM 專案、XXMI 專案都沒有關係，也沒有獲得它們的認可。所有遊戲名稱與商標屬於各自的擁有者。
- **使用 mod 可能違反遊戲的服務條款，帳號可能因此被停權。** 使用 mod 與本程式的風險請自行承擔。
- 本程式不會修改遊戲檔案，只會重新命名與移動 mod 資料夾、在你要求時修改 mod 的 ini 檔，以及送出 F10 按鍵。
- mod 屬於各自的作者，請遵守作者的規定與授權，並從可信任的來源下載。
- 本軟體依「現況」提供，不提供任何保證（見 [LICENSE](LICENSE)）。

## 致謝

- [JASM](https://github.com/Jorixon/JASM)（作者 Jorixon）：本專案參考的原始專案，包含功能設計、操作方式與檔案格式。本專案為獨立重寫，沒有包含 JASM 的原始碼；角色資料是在使用者匯入時，才從 JASM 的公開倉庫下載。
- [XXMI Launcher](https://github.com/SpectrumQT/XXMI-Launcher)（作者 SpectrumQT）：用來啟動遊戲（沒有包含在本程式中）。
- [SharpCompress](https://github.com/adamhathcock/sharpcompress)：解壓縮 zip / rar / 7z。
- [GameBanana](https://gamebanana.com)：mod 資訊與下載。

第三方元件的授權列在 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

## 授權

[PolyForm Noncommercial License 1.0.0](LICENSE)：原始碼公開，**只允許非商業用途**。

- 可以：個人使用、學習研究、修改、分享給別人（需附上授權條款與原作者的版權聲明）。
- 不可以：販售本程式或修改版、放進付費產品或服務，或其他商業用途。
- 如果想要商業使用，請先聯絡作者。
