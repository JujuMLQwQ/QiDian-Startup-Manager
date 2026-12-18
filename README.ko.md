# 치디안 · 시작 관리자 (QiDian Startup Manager)

> [简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · **한국어** · [Русский](README.ru.md) · [繁體中文](README.zh-TW.md) · [Deutsch](README.de.md)

Windows 자동 시작 항목을 한곳에서 관리하는 도구입니다. Windows의 시작 위치는 레지스트리 Run 키, 시작 프로그램 폴더, 작업 스케줄러의 로그온/부팅 트리거, 부팅 시 자동으로 시작되는 Windows 서비스에 흩어져 있습니다. 치디안은 이 모두를 하나의 목록으로 모으고, 여기에 **다섯 번째 시작 원천인 '호스트 시작'**을 더합니다. 치디안 자체 데몬이 사용자가 정한 지연 순서대로 프로그램을 실행하는 방식입니다.

> 버전 1.26.1 · 단일 파일 exe · 서드파티 의존성 없음 · Windows 7 SP1 / 8 / 8.1 / 10 / 11 지원 · 간체 중국어 / 번체 중국어 / English / 日本語 / 한국어 / Русский / Deutsch 내장

[![Release](https://img.shields.io/github/v/release/JujuMLQwQ/QiDian-Startup-Manager?color=7C5CFF&label=release)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/JujuMLQwQ/QiDian-Startup-Manager/total?color=3BA55D&label=downloads)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases)
[![Stars](https://img.shields.io/github/stars/JujuMLQwQ/QiDian-Startup-Manager?color=F5A524&label=stars)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/stargazers)
[![Build](https://img.shields.io/github/actions/workflow/status/JujuMLQwQ/QiDian-Startup-Manager/build.yml?branch=main&label=build)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/actions/workflows/build.yml)
[![License](https://img.shields.io/badge/license-MIT-2F81F7)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%207%20%E2%86%92%2011-0078D4)](docs/%E5%85%BC%E5%AE%B9%E6%80%A7%E8%AF%B4%E6%98%8E.md)

<a href="https://github.com/JujuMLQwQ/QiDian-Startup-Manager">
  <img src="docs/card.svg" alt="启点 · 启动管理器 QiDian Startup Manager" width="830"/>
</a>

![주 화면 (다크 · 간체 중국어)](_probe/page_list.png)

![설정 페이지 (내장 페이지)](_probe/page_settings.png)

![정보 페이지](_probe/page_about.png)

![작업 로그 (터미널 스타일)](_probe/page_log.png)

![주 화면 (English)](_probe/en/page_list.png)

## 다섯 가지 시작 원천

| 종류 | 대상 범위 | 설명 |
| --- | --- | --- |
| 레지스트리 | HKCU / HKLM의 Run, RunOnce, HKLM Wow6432Node의 Run/RunOnce, Policies\Explorer\Run | 대부분의 설치 프로그램이 기본적으로 쓰는 방식 |
| 시작 프로그램 폴더 | 사용자용 / 공용 시작 프로그램 폴더 | .lnk의 대상과 인수를 해석하고, .url은 URL을 읽음 |
| 작업 스케줄러 | 로그온 트리거, 부팅 트리거 | schtasks /query /xml로 정의를 읽음 |
| 서비스 | HKLM 서비스 키의 Windows 서비스 (기본값은 자동 시작만, 전체 보기로 전환 가능) | 전체 정보는 읽기 전용(실행 상태 / PID / 호스트 / 종속성 / 설명 / 트리거). 항목별로 시작 유형과 지연 자동 시작을 전환하고 실행 중인 인스턴스를 시작·중지 가능. 중요 서비스는 잠기며 삭제나 일괄 작업은 하지 않음 |
| 호스트 시작 | 치디안의 hosted.json과 --daemon 데몬 | 프로그램마다 독립적인 지연을 줄 수 있고, CPU가 안정되거나 메모리에 여유가 생길 때까지 기다렸다 실행할 수도 있어 부팅 시 자원 경합을 피할 수 있음 |

## 추가만 하는 것이 아니라, 진짜 '관리'

- **사용 / 사용 안 함**: 행 안의 스위치로 전환. 사용 안 함은 삭제가 아닙니다. 레지스트리 값은 통째로 HKCU\Software\QiDian\Quarantine에 직렬화되고, 시작 프로그램 폴더의 파일은 메타데이터를 유지한 채 격리 디렉터리로 옮겨집니다. 언제든 원래대로 복원할 수 있습니다.
- **편집**: 이름, 명령줄, 작업 디렉터리, 지연, 관리자 권한 실행 여부, 트리거(로그온/부팅)를 모두 수정할 수 있고, 호스트 항목은 호스트 목록을 직접 편집합니다.
- **삭제**: 레지스트리 값, 바로 가기, 예약된 작업을 각각의 방식에 맞게 삭제합니다. 삭제 전 확인은 끌 수 있습니다.
- **지금 실행**, **파일 위치 열기**, **명령줄 복사**, **세부 정보 보기**(게시자, 디지털 서명 상태, 파일 크기, 수정 시각, 위험 점수와 근거).
- **검색과 필터**: 전체 텍스트 검색 + 원천 필터(다섯 가지) + 상태 필터(사용 안 함 / 위험 있음 / 파일 누락 / 중복) + 통계 카드. 같은 프로그램을 가리키는 항목에는 중복 배지가 붙습니다.
- **위험 안내**: 파일이 없으면 고위험, 임시/다운로드 디렉터리에 있으면 중위험, 서명 없는 실행 파일이면 저위험.
- **트레이 상주**: 창 닫기와 최소화를 각각 트레이로 보낼 수 있습니다. 트레이 메뉴는 테마를 따라가며(v1.3.4부터 자체 그린 둥근 메뉴), 자동 시작과 상주를 한 번에 전환할 수 있습니다.
- **로그와 백업**: qidian.log에 쓰기·삭제할 때마다 기록하고, 백업과 격리 디렉터리는 언제든 열 수 있습니다. 설정 페이지의 '시작 항목 스냅샷'은 네 가지 원천의 전체 목록을 한 번에 저장하며, 복원 전에 자동으로 백업을 하나 더 만들고 삭제/복원할 항목을 나열하는 2차 확인을 거칩니다(서비스는 제외).

## 인터페이스

WPF로 직접 그린 테두리 없는 창이며, 라이트/다크 두 테마를 재시작 없이 전환합니다. 자체 제목 표시줄, 사이드바의 원천/상태 필터, 통계 카드 6장, 필터 캡슐, 행 안의 상태 캡슐과 아이콘 열을 갖췄습니다. 아이콘은 대상 exe에서 추출하고 서명은 WinVerifyTrust로 검증합니다. 설정·편집·세부 정보 대화상자도 주 화면과 같은 색 구성을 쓰므로 다크 모드에서 흰색 번쩍임이 없습니다.

## 업데이트

현재 **v1.26.1**: 확인 간격을 6/12/24시간에서 6/12/24/168/720/4320시간 여섯 단계로 넓히고 매주 / 매월 / 6개월마다 세 단계를 추가해 7개 언어로 실제 번역했습니다("일주일 / 한 달" 같은 기간이 아니라 빈도를 뜻하는 말입니다). 4320시간을 타이머의 Interval로 환산할 때 상한으로 잘라 ArgumentOutOfRangeException이 발생하지 않으며, 상태 표시줄에는 "4320시간" 대신 알기 쉬운 이름이 표시됩니다. 닫을 때 기본 제공 확인 창(완전히 종료 / 트레이에 유지 / 취소)이 열리고, "선택 기억"을 체크하면 CloseAction이 1 또는 2로 저장되어 다음부터는 창 없이 기억한 동작을 바로 실행합니다. 이 창은 ShowInTaskbar=false, 헤더에 DragMove 없음, Owner 지정, ResizeMode=NoResize, 테두리 없음이며 새 UI 문구는 7개 언어로 실제 번역했습니다. 자동 업데이트 메커니즘은 이번 판에서 바꾸지 않았고, 삭제 없음 · 실기기 미변경입니다. DeepSeek + WorkBuddy 공동 서명.

이전 버전 **v1.26.0**: v1.25.9로 올린 뒤에도 "새 버전 v1.25.8 발견", "현재 버전 v1.25.9 · 자동 업그레이드 가능"이라고 잘못 표시되고, "지금 업데이트"가 더 오래된 패키지를 실행 중인 프로그램 위에 덮어쓰려 했던 이전 결론 오류를 근본적으로 해결했습니다. 시작 시 지난 확인 결론을 대조하고 6단계 방어로 표시와 다운로드 관문을 모두 "GitHub에 실제로 더 높은 버전이 존재함"에 묶었으며, 오래된 결론 시나리오에서 **서버 요청 0건 · `updates/` 기록 0건**을 실증했습니다. FAILED 회신도 결론이 바뀔 때만 알립니다. "지금 업데이트"를 누르면 단추가 즉시 비활성화되고 준비 중 / 확인 중 / 다운로드 N% / 곧 재시작 / 다시 시도 순으로 전환됩니다(표현 계층 `_updStage`와 `Derive` 10인자 오버로드, 8상태 상태 기계는 불변). 눌러도 반응이 없다가 한참 뒤에 실패가 뜨는 일은 더 이상 없습니다. 업데이트가 발견되면 GitHub Release의 이름과 설명을 가져와 설정 페이지의 "업데이트 설명" 카드에 표시하며, 80/360/6/120자 제한 안에서 6단계로 줄이고 말줄임표를 붙이는 처리가 멱등합니다. 업데이트가 없으면 화면은 그대로입니다. Release 본문은 제3자 콘텐츠로 7개 언어 번역 대상에서 제외하고, 새 UI 문구 6건은 모두 진짜 번역했습니다. 설치 관리자는 읽기 전용 `--dump` / `--silent` 하향 방지 / 제자리 업그레이드 / 업그레이드 후 첫 실행 / 제거의 5단계 68/68입니다. 새 전용 검사 `updgate` 221개 어서션, `updflow` 7개 언어, `updnotes` 168개 어서션과 세 빌드 · 자체 검사 · 7개 언어 40페이지 회색 상자 · 두 형태 · 적색선 검사가 모두 통과했습니다.

그 이전 **v1.25.9**:자동 업데이트의 심각한 버그 수정: 온라인 확인을 건너뛰고 지난 결과만 복원하는 실행에서는 자산 목록이 사라져 "지금 업데이트"를 누르면 항상 "이 릴리스에 포터블 자산이 없음"으로 오표시되었습니다. 이제 확인 결과와 Release 자산 목록을 함께 저장하고(이 저장소의 Release URL과 루프백 프로브 URL만 허용), 목록이 없는 이전 설정은 한 번 재확인한 뒤 판정하며, 재확인 결과 새 버전이 없으면 이전 패키지로 덮어쓰지 않습니다. 둥근 버튼·탐색 항목·칩·대화상자 버튼에 기본 사각 점선 포커스 테두리가 겹치지 않으며, 키보드 포커스는 같은 둥근 테두리에 강조색으로 그립니다. "다운로드 실패, 서버에 연결할 수 없음"의 7개 언어 번역을 보완하고 FAILED 회신의 오해스러운 문구도 바로잡았습니다. 신규 updassets 전용: 동일 프로브로 수정 전 10/17 FAIL, 수정 후 27/0, 7개 언어 189/189, lazy 재확인 7/7, 격리 디렉터리 종단간 33/33(실제 다운로드→압축 해제→교체→OK 회신); 세 빌드·자체 검사·7개 언어 전용·40페이지 회색 상자·두 형태 모두 통과.

그 이전 **v1.25.8**: **창 최소 너비를 1360 DIP로 확대**(높이 860 유지, 6곳 수치를 같은 출처로 맞추고 작은 작업 영역에서 실제 너비·높이를 수렴), **밝은 테마 브러시 10개를 단계별 재설정**(카드·테두리·보조 글자가 흰 배경에 묻히지 않으며 `CardHover/Bg` 1.011→1.087, `TextMuted/Card` 2.544→4.587), **목록 카드 행 전체를 한 번 클릭하면 상세 페이지로**(작은 화살표는 유지, 수정 키·다중 선택·행 단추·상태 배지는 오작동하지 않고 두 번 클릭은 한 번만, 호버 시 손 커서), **입력란은 안쪽 여백만 축소**(사용 가능 높이 18→28/26 DIP, 7개 언어 혼합 문자열·중국어 입력·200자 이상 붙여넣기도 세로로 잘리지 않음; 높이·모서리·테두리 불변), **독일어 정보 페이지 3건 번역을 순서까지 보강**(`_de`를 대응 `A()` 앞에 기록). 3종 빌드·자체 검사·7개 언어 `traymenu` 140/140 및 `updstate` 336/336·신규 `cardclick`/`fieldvp` 검사·7개 언어 40페이지 회색 상자·두 형태 모두 통과. `src/app.manifest`, `-r` 참조 집합, 6개 `-resource:`는 한 글자도 바뀌지 않았습니다.

> 이 판은 블랙박스(실제 렌더링 / 격리 환경에서의 설치·업그레이드·복구·제거 / 7개 언어 프로브), 화이트박스(순수 함수 자체 검사), 그레이박스(실제 창 형상 계측 + 마법사 여러 페이지 스크린샷)의 세 겹 자체 검사를 모두 한 번씩 실행했고, 변경 전 소스 스냅샷과 대조했습니다. 자세한 내용은 [CHANGELOG.md](CHANGELOG.md)를 참고하세요.

> 트레이 아이콘은 프로그램이 자동으로 표시를 승격합니다(자체 경로의 `IsPromoted=1`을 기록하고 다시 등록). Windows의 '기타 시스템 트레이 아이콘' 설정을 직접 열 필요가 없으며, 압축 해제 폴더를 옮겨도 동일하게 처리됩니다.

| 버전 | 주요 변경 |
| --- | --- |
| v1.26.1 | 확인 간격 여섯 단계(6/12/24/168/720/4320시간, 매주 / 매월 / 6개월마다 추가)와 7개 언어 실제 번역, 4320시간 타이머 상한 처리, 상태 표시줄의 알기 쉬운 이름; 종료 확인 창 세 가지 선택과 선택 기억(CloseAction 1/2), 작업 표시줄에 없음 / 끌기 불가 / Owner / NoResize / 테두리 없음; closeask · updint 신규 전용 검사와 가드 음성 대조; 자동 업데이트 불변, 빌드 / 자체 검사 / 7개 언어 40페이지 회색 상자 / 두 형태 / 설치 관리자 / 적색선 모두 통과 |
| v1.26.0 | 이전 결론 오표시와 하향 덮어쓰기를 6단계 방어로 근본 수정(서버 요청 0건 / `updates/` 기록 0건), 클릭 즉시 전환 상태, GitHub Release 업데이트 설명 카드와 80/360/6/120 정제, 설치 관리자 68/68, updgate 221 / updflow 7개 언어 / updnotes 168, 세 빌드 / 자체 검사 / 7개 언어 40페이지 회색 상자 / 두 형태 모두 통과 |
| v1.25.9 | 자동 업데이트 복원 자산 유실을 화이트리스트와 재확인으로 수정(구버전 덮어쓰기 없음), 둥근 포커스 외곽선, 2개 7언어 번역 및 FAILED 문구 수정, updassets 7언어 189/189·lazy 7/7·격리 배포 33/33, 세 빌드 / 자체 검사 / 전용 / 회색 상자 / 두 형태 모두 통과 |
| v1.25.8 | 최소 너비 1360 6곳 동일 출처 + 작업 영역 수렴, 밝은 테마 브러시 10개, 카드 행 클릭으로 상세, 실제 재현 관문을 거친 여백만 수정, 독일어 순서 보강. 빌드·자체 검사·7개 언어·cardclick/fieldvp·회색 상자·두 형태 모두 통과 |

그 이전의 변경은 [CHANGELOG.md](CHANGELOG.md)를 참고하세요.

## 두 가지 패키지

### 휴대용 (압축만 풀면 바로 실행)

启点启动管理器-便携版.zip의 압축을 풀고 启点启动管理器.exe를 더블 클릭하세요. 같은 디렉터리의 QiDian.portable이 휴대용 표시 파일입니다. 설치판과 휴대용판 모두 모든 데이터(설정, 호스트 목록, 백업, 격리 영역, 아이콘 캐시, 업그레이드 임시 파일)를 exe와 같은 디렉터리의 QiDianData\에 씁니다. 폴더째로 복사하면 상태 전체를 그대로 옮길 수 있습니다.

### 설치판

启点启动管理器-安装版.exe를 실행하세요. 주 프로그램 페이로드를 내장한 설치 프로그램으로, 설치 위치, 바탕 화면/시작 메뉴 바로 가기 만들기 여부, 부팅 시 호스트 데몬 자동 실행 여부를 고를 수 있습니다. 현재 사용자의 디렉터리에 설치하므로 보통 관리자 권한이 필요 없고, 제거 정보는 HKCU의 Uninstall\QiDianStartupManager에 기록되어 '앱 및 기능'에서 제거할 수 있으며 설치 디렉터리의 卸载.exe를 실행해도 됩니다.

명령줄: --silent --dir=PATH, --uninstall, --no-shortcuts.

## 빌드

Visual Studio도 MSBuild도 네트워크도 필요 없습니다. Roslyn 컴파일러로 .NET Framework 4.x 참조 어셈블리에 대해 직접 컴파일합니다.

```bash
bash build.sh build/启点启动管理器.exe          # 主程序
bash build_installer.sh                        # 主程序 + 安装版（自动内嵌载荷）
```

자체 검사: `启点启动管理器.exe --selftest`는 네 종류의 테스트 항목을 실제로 만들고 / 사용 안 함 / 사용 / 삭제한 뒤 selftest.log를 씁니다.

## 호환성

| 시스템 | 상태 | 비고 |
| --- | --- | --- |
| Windows 11 / 10 | 완전 지원 | 라이트/다크 테마, 작업 스케줄러 읽기·쓰기, 기본 highestAvailable. 관리자 계정에서는 수동 권한 상승 불필요 |
| Windows 8.1 / 8 | 완전 지원 | 위와 동일, 시스템 수준 차이 없음 |
| Windows 7 SP1 | 지원 | .NET Framework 4.x 필요(Windows Update 일반 롤업에 포함. 기본 제공 3.5.1로는 부족) |

자세한 내용은 docs/兼容性说明.md를 참고하세요.

## 디렉터리 구성

```
src/Core/     스캔과 관리: 레지스트리, 시작 프로그램 폴더, 작업 스케줄러, 호스트 시작, 열거/아이콘/서명, JSON, 설정
src/UI/       WPF 화면: MainWindow.xaml(실행 시 XamlReader로 로드), Shell 컨트롤러, 대화상자, 테마
src/Tools/    자체 검사 케이스
src/Setup/    설치 프로그램(WinForms 자체 그리기, 주 프로그램 내장)
_probe/       개발용 프로브와 렌더링 스크린샷
```

## 후원하기

치디안이 시작 항목을 정리하는 시간을 아껴 주었다면 QR 코드로 후원해 주세요. 금액은 자유이며 마음이 가장 중요합니다. 프로젝트는 계속 무료 오픈 소스로 유지됩니다.

<img src="_assets/reward.png" alt="赞赏二维码" width="360"/>

같은 QR 코드가 앱의 '정보 → 프로젝트 정보' 페이지에도 내장되어 있습니다.

## 라이선스

MIT License, 전문은 [LICENSE](LICENSE)에 있습니다. 저작권 표시와 라이선스 원문만 남기면 사용, 수정, 배포, 상업적 이용이 모두 자유롭습니다.

**설계와 구현**: DeepSeek (Little Code Sauce) · WorkBuddy · **테스트와 검수**: JujuMLQwQ

> v1.13.1 이전에는 DeepSeek이 단독으로 개발했고, v1.14.0부터 DeepSeek과 WorkBuddy가 함께 진행하며 JujuMLQwQ가 테스트와 검수를 맡고 있습니다.

프로젝트 홈: [GitHub](https://github.com/JujuMLQwQ) · jujuawa@qq.com · [B 站](https://space.bilibili.com/1756877573)

## 스타 추이

[![Star History Chart](https://api.star-history.com/svg?repos=JujuMLQwQ/QiDian-Startup-Manager&type=Date&theme=dark)](https://star-history.com/#JujuMLQwQ/QiDian-Startup-Manager&Date)

그래프는 [star-history.com](https://star-history.com)이 일별로 그립니다. 느리거나 로드되지 않으면 그래프를 눌러 대화형 버전을 여세요.
