# Third-party notices

Buildkit's code is original. These projects inspired it or supply assets, and each is credited here.

| Project | License | How Buildkit uses it |
|---|---|---|
| [wiremod/wire](https://github.com/wiremod/wire) (Garry's Mod) | Apache-2.0 | Behaviour reference for Circuit and Chip (component set, Expression 2 syntax and semantics). No code copied. |
| [wiremod/advdupe2](https://github.com/wiremod/advdupe2) (Garry's Mod) | Apache-2.0 | Behaviour reference for Blueprint. No code copied. |
| [wiremod/wirebox](https://github.com/wiremod/wirebox) (s&box) | MIT | Code reference for Circuit components. No wirebox models, materials or particles are in this repository. |
| [ACF-Team/precision-alignment](https://github.com/ACF-Team/precision-alignment) (Garry's Mod) | MIT | Code and behaviour reference for Align. |
| Improved Stacker (Garry's Mod) | None published | Stack was written clean room from the tool's public feature list. No code read or copied. |
| [Cherry/3D2D-Textscreens](https://github.com/Cherry/3D2D-Textscreens) (Garry's Mod) | MIT, Copyright (c) 2019 James Ross | Behaviour reference for Sign. No code, assets or text copied. |
| [CFC-Servers/material-editor-tool](https://github.com/CFC-Servers/material-editor-tool) (Garry's Mod) | No license file | Surface was written clean room from the tool's feature list. No code read or copied. |
| [Facepunch Sandbox](https://sbox.game/facepunch/sandbox) | MIT | The parent game. Buildkit extends it through what it offers to addons and never changes its files. |

## wirebox (MIT)

```
MIT License

Copyright (c) 2021 Wireteam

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
```

## precision-alignment (MIT)

```
MIT License

Copyright (c) 2025 ACF Team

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
```

## Notices in published packages

A Workshop package holds only the addon's `Assets`, so this file is not part of any of them and none carries a notice
today. The wirebox and precision-alignment entries are code references; whether any code was copied substantially enough
to require the notice was not established, so including it is the safe choice.

| Addon | Should carry |
|---|---|
| Circuit | wirebox (MIT) and CMU Pronouncing Dictionary (BSD) |
| Align | precision-alignment (MIT) |
| Access, Blueprint, Safeguard, Sign, Stack, Surface | None from the table above |

A compiled game that includes copies of the addons' assets should carry all three notices in its package.
