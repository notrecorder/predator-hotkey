# Predator Hotkey — v3 listener (Acer Predator Helios Neo 16)

Turbo 버튼을 **Predator 버튼과 동일하게**(앱 열기) 동작시키고, **Predator 버튼은 비활성화**하는
사용자 세션 리스너입니다. **바이너리를 수정하지 않습니다.**

모드 순환까지 끄고 싶을 때만 **선택적으로** AcerQAAgent 5바이트 패치를 추가합니다(`/patch`).

- 검증 환경: PHN16-73, BIOS 1.28 / EC 1.08, Windows 11 26300
- Predator 신호: ACPI 키보드 `E0 0x75` (vk 0xFF)
- Turbo 신호: HID col06 `UsagePage 0x88 / Usage 0x01`, report `04 85 FF`

## v3 동작
```
Predator 물리 입력 → LL 훅이 비주입 E0 0x75 swallow → 앱 기동 차단
Turbo 물리 입력    → Raw Input 04 85 FF → 1.5s 디바운스 → E0 0x75 주입
                       → 기존 Predator 경로(UWP 활성화)로 앱 열림
```
- 훅 콜백은 카운트만, 로그/주입은 ThreadPool에서 처리(최소 지연)
- 주입 키는 `LLKHF_INJECTED`로 구분해 자기 주입을 삼키지 않음
- 단일 인스턴스(Mutex)

## 설정 (`config.ini`)
`%LOCALAPPDATA%\PSListener\config.ini` 또는 exe 옆 파일.
| 키 | 기본값 | 의미 |
|---|---|---|
| `usage_page` / `usage` | 0x88 / 0x01 | Turbo 컬렉션 |
| `report` | `04 85 FF` | Turbo 리포트 바이트 |
| `predator_scan` / `predator_vk` | 0x75 / 0xFF | 주입·swallow 대상 |
| `debounce_ms` | 1500 | 중복 입력 방지 |
| `swallow` | 1 | 0이면 Predator 차단 해제 |

> Scancode Map으로 `E0 75 → E0 52(Insert)` 매핑이 남아 있으면 훅에는 `scan 0x52 / vk 0x2D`로 보입니다.
> 이 경우 `predator_scan=0x52`, `predator_vk=0x2D`로 바꾸거나 매핑을 제거하세요(단, 실제 Insert 키도 함께 삼켜짐).

## 빌드 / 설치
```bat
build\build.cmd
install\install.cmd            :: 리스너만
install\install.cmd /patch     :: 리스너 + 모드순환 차단 패치(관리자)
```
- 설치 항목: `%LOCALAPPDATA%\PSListener`(exe+config), 시작프로그램 바로가기
- `/patch`: `C:\Program Files\PredatorHotkey`(ACL 하드닝) + `PSQAPatch`(ONLOGON, SYSTEM) + 최초 패치

## 선택: 모드 순환 차단 (AcerQAAgent 패치)
- `0x39FDC4`(VA `0x1403A09C4`) `E8 67 74 D0 FF` → `31 C0 90 90 90` (KeyEvent 전송 생략)
- **특정 빌드 전용**: 원본 SHA256 `bd633504…72518a`
- 자세한 절차/함정/원복: `docs/PATCHING.md`
- 업데이트로 오프셋이 바뀌면 PatchAgent가 "unknown build"로 건너뜀 → 수동 확인 필요(리스크는 여기에만 존재)

## 제거
- 관리자 cmd: `install\uninstall.cmd`
- 에이전트 원복: `PatchAgent.exe --restore <원본백업경로>`

## 문서
- `docs/RESEARCH.md` — 실측 근거(신호, 주소, 차단 실험, 타임라인)
- `docs/PATCHING.md` — 선택 패치 절차

## 라이선스 / 고지
[MIT + NO CLAUDE License (MITNC-1.0)](LICENSE) (`LicenseRef-MITNC-1.0`). Acer 바이너리 미재배포(사용자 본인 파일만 패치). 패치 시 Authenticode 서명 무효화, 서비스 재시작 시 수 초 제어 중단.
