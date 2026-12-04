# Third-Party Notices / 第三方授權聲明

XXMI Skin Manager is licensed under the PolyForm Noncommercial License 1.0.0 (see [LICENSE](LICENSE)).
Release builds include the third-party components listed below. Each one is used under its own license.

XXMI Skin Manager 以 PolyForm Noncommercial License 1.0.0 授權釋出（只允許非商業用途）。發布版本內含下列第三方元件，各自依其授權條款使用。

---

## Included in release builds / 發布版本內含

### SharpCompress

- Project: https://github.com/adamhathcock/sharpcompress
- Use: extracting zip / rar / 7z archives（解壓縮）
- License: MIT

```
The MIT License (MIT)

Copyright (c) 2014  Adam Hathcock

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

### .NET Runtime

- Project: https://github.com/dotnet/runtime
- Use: the self-contained app includes the .NET 8 runtime（程式內含 .NET 8 執行環境）
- License: MIT — Copyright (c) .NET Foundation and Contributors
- https://github.com/dotnet/runtime/blob/main/LICENSE.TXT

### Windows App SDK (WinUI 3)

- Project: https://github.com/microsoft/WindowsAppSDK
- Use: user interface framework, included as a self-contained deployment（介面框架，以自包含方式隨附）
- License: Microsoft Software License Terms for the Windows App SDK runtime. The files that the Windows App SDK NuGet package places with an application may be redistributed with that application.
- See the license on the NuGet package page: https://www.nuget.org/packages/Microsoft.WindowsAppSDK

### C#/WinRT projection (Microsoft.Windows.SDK.NET)

- Project: https://github.com/microsoft/CsWinRT
- Use: Windows API access from .NET（從 .NET 呼叫 Windows API）
- License: MIT — Copyright (c) Microsoft Corporation

---

## Not included — compatibility only / 未包含，僅相容

These projects are **not** part of this repository or its releases. XXMI Skin Manager only works with their files or starts them as separate programs.

以下專案**沒有**包含在本專案或其發布版本中。本程式只讀寫與其相容的檔案，或以獨立程式的方式啟動它們。

| Project | License | How XXMI Skin Manager relates to it |
|---|---|---|
| [JASM](https://github.com/Jorixon/JASM) | GPL-3.0 | The feature design, workflow and file formats are based on JASM. No JASM source code is included. When the user chooses to import character data, JASM's public character data files and images are downloaded from the JASM GitHub repository to the user's computer; they are not part of this repository or its releases. 功能設計、操作方式與檔案格式參考 JASM，未包含 JASM 原始碼。使用者選擇匯入角色資料時，才從 JASM 的 GitHub 倉庫下載其公開的角色資料與圖片到使用者電腦，這些檔案不包含在本專案或發布版本中。 |
| [XXMI Launcher](https://github.com/SpectrumQT/XXMI-Launcher) | GPL-3.0 | Started as a separate program with command-line options; its settings file is read to find folders. 以命令列參數啟動的獨立程式；讀取其設定檔以找到資料夾。 |
| [GameBanana](https://gamebanana.com) | Online service | Public mod information and file downloads are requested on the user's behalf. 代替使用者讀取公開的 mod 資訊並下載檔案。 |
