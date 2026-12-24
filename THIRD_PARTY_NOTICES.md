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
| [CMU Pronouncing Dictionary](https://github.com/cmusphinx/cmudict) | BSD 2-Clause | Phoneme notation and possibly pronunciations in `tools/Speech/words.txt`, from which Circuit's speech clips are made (see below). |
| [Facepunch Sandbox](https://sbox.game/facepunch/sandbox) | MIT | Copyright (c) 2026 Facepunch, [licence](extender/LICENSE.sandbox). The base of Sandbox Extender (`extender/`), which changes some of its files through `extender/Patches/`. The licence covers the Sandbox lines quoted there, `extender/sandbox_extender.sbproj` and `extender/Code/Extender/ExtenderWorkshopPager.cs` (modelled on Sandbox's pager). The addons themselves do not change Sandbox. Sandbox is not stored here; its Envato Elements audio is licensed to Facepunch only and may not be redistributed. |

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

## CMU Pronouncing Dictionary (BSD 2-Clause)

`tools/Speech/words.txt` lists 538 words with pronunciations in the notation the CMU Pronouncing Dictionary uses, without
its `0` stress marks. It was typed by the AI model that wrote the speech tool (commit `26a9146`); no dictionary file was
downloaded or copied in that work. The model may have reproduced dictionary entries from its training, and the list was
not compared with the dictionary, so the notice is included. The clips in `circuit/Assets/circuit/speech` are rendered
from the list by Buildkit's own synthesizer. No shipped script contains the list's pronunciations.

```
Copyright (C) 1993-2015 Carnegie Mellon University. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

1. Redistributions of source code must retain the above copyright
   notice, this list of conditions and the following disclaimer.
   The contents of this file are deemed to be source code.

2. Redistributions in binary form must reproduce the above copyright
   notice, this list of conditions and the following disclaimer in
   the documentation and/or other materials provided with the
   distribution.

This work was supported in part by funding from the Defense Advanced
Research Projects Agency, the Office of Naval Research and the National
Science Foundation of the United States of America, and by member
companies of the Carnegie Mellon Sphinx Speech Consortium. We acknowledge
the contributions of many volunteers to the expansion and improvement of
this dictionary.

THIS SOFTWARE IS PROVIDED BY CARNEGIE MELLON UNIVERSITY ``AS IS'' AND
ANY EXPRESSED OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO,
THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR
PURPOSE ARE DISCLAIMED.  IN NO EVENT SHALL CARNEGIE MELLON UNIVERSITY
NOR ITS EMPLOYEES BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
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
