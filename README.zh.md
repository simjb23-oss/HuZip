<p align="center"><img src="icon/huzip.svg" width="96" alt="HuZip"></p>

<h1 align="center">休压缩 (HuZip)</h1>

<p align="center"><a href="README.md">한국어</a> · <a href="README.en.md">English</a> · <b>中文</b></p>

基于 7-Zip 引擎的快速压缩程序（WPF）。可打开 zip、7z、rar、tar、iso 等 70 多种格式，并能同时并行解压多个压缩文件。窗口底部有 Hurom 广告条。

## 下载
在 [Releases](../../releases/latest) 下载 **HuZip_Setup.exe** 并运行。安装结束后会弹出 Windows“默认应用”设置窗口。无需管理员权限。
文件使用自签名（Hurom Internal Tools），首次运行时可能会出现“未知发布者”警告。

## 语言
界面会跟随 Windows 显示语言（한국어 · English · 中文）。也可以在设置（齿轮图标）中手动选择。

## 构建
`powershell -File build.ps1`（使用 .NET Framework 4 的 csc，源码为 UTF-8）。翻译表为 `lang.tsv`。安装程序用 Inno Setup 6 编译 `setup/setup.iss` 生成。

## 许可说明
7-Zip (Igor Pavlov) — GNU LGPL + unRAR 限制。https://www.7-zip.org
