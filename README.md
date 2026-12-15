# Predator Hotkey (Acer Predator Helios Neo 16)

Turbo 버튼을 **Predator 버튼과 동일하게**(앱 열기) 동작시키고, **Predator 버튼은 비활성화**하며,
AcerQAAgent의 KeyEvent 전송을 막아 **모드 순환을 차단**하는 사용자 세션 도구입니다.

- 대상(검증됨): Acer Predator Helios Neo 16 (PHN16-73), BIOS 1.28 / EC 1.08, Windows 11 26300
- AcerQAAgent.exe 원본 SHA256: `bd6335047624a145d513e8720b7536f11cb416a1b2f9401ef6667836ce72518a` (6,223,992 B)
- 패치 후 SHA256: `0c6db9d34d2d5123a9b51d3b6f4fac512143243d2973d0a1ab9d38c92a858d7b`

## 구성
| 파일 | 역할 |
|---|---|
| `src/PSListener.cs` | 사용자 세션 리스너: Predator `E0 75` swallow + Turbo `04 85 FF` → `E0 75` 주입 |
| `src/PatchAgent.cs` | AcerQAAgent 5바이트 패치(전송 생략) + 재패치 검사 |
| `install/install.cmd` | 빌드 산출물 배치, 시작프로그램, ONLOGON 태스크 등록, 최초 패치 |
| `install/uninstall.cmd` | 태스크/바로가기/프로세스 제거, 에이전트 원복(백업 필요) |
| `docs/RESEARCH.md` | 실측 근거: 버튼별 신호, 주소, 로그, 차단 실험 |
| `docs/PATCHING.md` | 패치 바이트/오프셋, 권한 함정, 자동 재패치 절차 |

## 빌드 (직접 빌드)
```bat
build\build.cmd
```
- .NET Framework 4 `csc.exe` 사용 (Windows 기본 포함)
- 산출물: `build\PSListener.exe` (winexe), `build\PatchAgent.exe` (console)

## 설치
관리자 권한 cmd에서:
```bat
install\install.cmd
```
- PatchAgent → `C:\Program Files\PredatorHotkey` (Users 쓰기 불가 ACL)
- PSListener → `%LOCALAPPDATA%\PSListener`
- 시작프로그램 바로가기 + `PSQAPatch`(ONLOGON, SYSTEM) 태스크
- 최초 1회 5바이트 패치 수행

## 동작 원리 (요약)
```
Predator 물리 입력  → ACPI 키보드 \\?\ACPI#10251749... → scancode E0 0x75 (vk 0xFF)
                       └─ 리스너 LL 훅이 swallow(비주입만) → 앱 기동 차단
Turbo 물리 입력     → HID col06 (UsagePage 0x88, Usage 0x01) report 04 85 FF
                       └─ 리스너가 1.5s 디바운스 후 E0 0x75 주입 → Predator와 동일 경로로 앱 열기
                       └─ AcerQAAgent는 패치로 KeyEvent 전송 생략 → 모드 순환 없음
```

## 제한/위험
- 오프셋(`0x39FDC4`)·바이트는 **특정 빌드 전용**. 에이전트 업데이트 시 PatchAgent가 "unknown build"로 건너뜀 → 수동 확인 필요.
- System32 파일 수정으로 **Authenticode 서명 무효화**. 서비스 재시작 시 수 초간 팬/RGB 제어 중단.
- 재부팅 1회 검사(ONLOGON)만 수행. 업데이트 직후 즉시 반영하려면 `schtasks /Run /TN PSQAPatch`.
- 다른 모델/BIOS에서는 HID usage·scancode가 다를 수 있음(상수 수정 필요).
- 벤더 보증/지원 정책과 무관하게 사용 책임.

## 복구
- 에이전트 원복: 서비스 정지 → 원본 백업 복사 → 서비스 시작 (`docs/PATCHING.md`)
- 전체 제거: 관리자 cmd에서 `install\uninstall.cmd`

## 라이선스
MIT (Acer 바이너리는 재배포하지 않음 — 사용자 자신의 파일만 패치)
