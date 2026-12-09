<p align="center"><img src="icon/huzip.svg" width="96" alt="HuZip"></p>

<h1 align="center">휴압축 (HuZip)</h1>

<p align="center"><b>한국어</b> · <a href="README.en.md">English</a> · <a href="README.zh.md">中文</a></p>

7-Zip 엔진을 쓰는 빠른 압축 프로그램입니다(WPF). zip · 7z · rar · tar · iso 등 70여 형식을 열고, 여러 압축 파일을 한꺼번에(병렬) 풀 수 있습니다. 창 아래에 휴롬 광고 띠가 있습니다.

## 받기
[Releases](../../releases/latest)에서 **HuZip_Setup.exe** 를 받아 실행하세요. 설치가 끝나면 윈도우 「기본 앱 선택」 창이 뜹니다. 관리자 권한은 필요 없습니다.
받은 파일은 자체 서명(Hurom Internal Tools)이라 처음에는 「알 수 없는 게시자」 경고가 뜰 수 있습니다.

## 언어
윈도우 표시 언어(한국어 · English · 中文)에 맞춰 화면이 바뀝니다. 설정(톱니바퀴)에서 직접 고를 수도 있습니다.

## 빌드
`powershell -File build.ps1` (.NET Framework 4 의 csc, 소스는 UTF-8). 번역표는 `lang.tsv` 입니다. 설치 파일은 Inno Setup 6 으로 `setup/setup.iss` 를 컴파일합니다.

## 라이선스 고지
7-Zip (Igor Pavlov) — GNU LGPL + unRAR 제한. https://www.7-zip.org
