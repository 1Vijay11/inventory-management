Icons used by the app (Phase 2, plan decision P2-D3).

What: Lucide icons (https://lucide.dev), copied unchanged from the lucide-static 1.91.0 package. ISC licence: LICENSE.txt
(it must ship with the files). Only the icons the app really uses are here.

How they're shown: always through <Icon Name="file-name-without-.svg" />. The file is used as a CSS mask, so the icon takes the
colour of the text around it. An unknown name shows an empty box of the same size, never a crash.

Adding one: copy its .svg from the lucide-static package (the same version) into this folder, then use its name.
claude-notes/app-v2/minitests/p2/uicheck/iconcheck.mjs checks every name used in a .razor file has its file here.

Later: when the designer's own icon set arrives, it replaces the files in this folder (same names), and nothing else changes.
