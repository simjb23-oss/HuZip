<p align="center"><img src="icon/huzip.svg" width="96" alt="HuZip"></p>

<h1 align="center">HuZip</h1>

<p align="center"><a href="README.md">한국어</a> · <b>English</b> · <a href="README.zh.md">中文</a></p>

A fast compression program (WPF) built on the 7-Zip engine. It opens 70+ formats such as zip, 7z, rar, tar and iso, and can extract several archives at once in parallel. A Hurom banner is shown at the bottom of the window.

## Download
Get **HuZip_Setup.exe** from [Releases](../../releases/latest) and run it. When setup finishes, the Windows "Default apps" window opens. No administrator rights are needed.
The files are self-signed (Hurom Internal Tools), so an "Unknown publisher" warning may appear at first.

## Language
The interface follows the Windows display language (한국어 · English · 中文). You can also choose it in Settings (gear icon).

## Build
`powershell -File build.ps1` (csc from .NET Framework 4, sources are UTF-8). Translations live in `lang.tsv`. The installer is built by compiling `setup/setup.iss` with Inno Setup 6.

## License notice
7-Zip (Igor Pavlov) — GNU LGPL + unRAR restriction. https://www.7-zip.org
