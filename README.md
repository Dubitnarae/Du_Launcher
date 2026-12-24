# Du 런처

Du_App 프로그램들을 한 창에서 실행·설치·업데이트하는 Windows 프로그램. 개발자 KIM YEONGDO.

## 사용법

1. [릴리스](https://github.com/Dubitnarae/Du_Launcher/releases/latest)에서 `Du_Launcher.exe` 를 받아 아무 폴더에 두고 실행합니다.
2. 목록에서 프로그램을 두 번 클릭하면 실행됩니다.
3. 새 PC에서는 [모두 설치·업데이트] 한 번으로 나머지 프로그램을 받습니다.

설치 위치: 빛알 PSA·빛길·소리지기·이음길·원소 함량 계산기는 각자 설치 프로그램이 정한 곳,
나머지는 `%LOCALAPPDATA%\Programs\Du\<프로그램>`.

## 개발

- 빌드: `powershell -ExecutionPolicy Bypass -File build.ps1` (Windows 내장 csc, C# 5 문법까지) → `dist\Du_Launcher.exe`, 자체 시험(`--selftest`) 통과해야 함
- 게시: `src\Program.cs` 버전 올리기 → CHANGELOG → 커밋·push → `publish.ps1`
- 앱 추가: `src\Catalog.cs` 의 `Catalog.All` 에 한 줄

## 글꼴

제목 글꼴은 [Pretendard](https://github.com/orioncactus/pretendard) SemiBold 의 일부 글자를 이름을 바꿔 넣은 것입니다 (SIL Open Font License 1.1, `assets/OFL.txt`).
