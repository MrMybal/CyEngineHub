# Third-party notices

The Hub's own license is GPL-3.0-only, with separate MIT licenses for our two
native Unreal plugins. See [LICENSING.md](LICENSING.md) for exact scope. The notices
below concern third parties and do not relicense their code under the Hub license.

## Dear ImGui user interface

- CyUI 1.3.0, revision `1e9ed1f5fb6981fb54644184766c44a3cb93691e` — MIT. https://github.com/MrMybal/CyUI
- JetBrains Mono Regular 2.304, embedded in CyUI Core — SIL OFL 1.1. Notice: `LICENCES/CyUI/JetBrains-Mono-OFL.txt`.
- MD4C, used by CyUI DocumentViews — MIT. Notice: `LICENCES/CyUI/MD4C-LICENSE.md`.
- Dear ImGui 1.92.1 and cimgui — MIT. https://github.com/ocornut/imgui and https://github.com/JunaMeinhold/cimgui
- Hexa.NET.ImGui 2.2.8.5 — MIT. https://github.com/HexaEngine/Hexa.NET.ImGui
- Lexilla, Scintilla interface headers and SciTE language data, brought in by CyUI DocumentViews/Code — permissive Neil Hodgson licenses. No Scintilla editor is linked.
- Silk.NET.OpenGLES 2.23.0 — MIT License. https://github.com/dotnet/Silk.NET
- SDL3 — zlib license. See `LICENCES/SDL3/LICENSE.txt`.
- SDL3-CS 3.4.20 — zlib license. See `LICENCES/SDL3-CS/LICENSE.txt`.

The application uses CyUI and Dear ImGui for controls. SDL3 manages windows,
graphics contexts, input and dialogs. WebView2 displays web pages in a child
window on Windows. The Windows build includes package notices in `Licenses`.
Native dependency notices are also retained under `LICENCES/CyUI`,
`LICENCES/DearImGui`, `LICENCES/cimgui` and `LICENCES/Hexa.NET.ImGui`.
The exact source/ABI revisions and selected modules are recorded in
`native/CyEngineHub.CyUI/dependencies.lock.json`. ImGui.NET is no longer used.

## CyMCPSDK

CyMCPSDK 0.8.0 (MIT), revision `721df76c33e49d7d7b05bb55dc388e2b2207184b`, is built from source.
The Windows archive includes the SDK revision, license and the nlohmann/json, cpp-httplib, PicoSHA2 and libcurl notices in `LICENCES/CyMCPSDK`.

QuickJS-NG 0.18.0 (MIT), commit `d7215b0ad3fc2c562e8317fd9bca058fd4863804`, is statically linked when Code Mode is built. CyInsightLib 0.1.1 (MIT), commit `bc844721f2c1be0d037cc506be4f7d0d921329a4`, is a shared optional runtime. Their notices are included in `LICENCES/CyMCPSDK` when enabled.

## Microsoft Edge WebView2

The same already referenced Core SDK also hosts the offline CyDoc help window.
It opens local files only and has no access to marketplace authentication profiles.

The Windows embedded sign-in window uses the Microsoft.Web.WebView2 SDK.
Copyright Microsoft Corporation. The SDK and the separately installed WebView2
Runtime are subject to Microsoft's respective license terms, not the egs-api-rs
MIT license below. SDK license metadata/text is included in packaged build notices.

- SDK: https://www.nuget.org/packages/Microsoft.Web.WebView2
- Runtime and distribution: https://learn.microsoft.com/microsoft-edge/webview2/concepts/distribution

## CyDoc offline documentation reader

- CyDoc 0.2.0, revision `9837f815cdaa67e3206f68e15d04f4700f040dbf` — MIT.
  https://github.com/MrMybal/CyDoc
- The complete MIT license is distributed in `Documentation/DocData/CYDOC-LICENSE.txt`.
- Host documentation retains GPL-3.0-only (`Documentation/DocData/CYENGINEHUB-LICENSE.txt`).
- Only image and gallery modules are bundled. No Three.js, mesh, graph, GIF or
  video runtime is distributed with this reader. CyDoc's compiler dependencies
  are build tools, not part of the installed reader.

## egs-api-rs

Parts of the Epic manifest/chunk format support and the Fab compatibility flow were
adapted from `AchetaGames/egs-api-rs`.

MIT License

Copyright (c) 2021 acheta-games

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

## CyInstaller

CyInstaller 0.1.0 (MIT), engine source revision `410d520f2f7298f61f8046b27d1e7ce0f338a37a`, provides installation, GitHub/HTTPS/SHA-256 update verification, autonomous portable updates, replacement and rollback. Its notices and those of its static dependencies are distributed under `LICENCES/CyInstaller`. The audited Windows CLI/UI hashes are recorded in `.cyinstaller/engine.lock.json`.
