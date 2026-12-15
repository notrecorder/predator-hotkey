# Research — Predator / Turbo 신호와 개입 지점

모든 수치는 같은 장비(PHN16-73, BIOS 1.28, EC 1.08, Windows 11 26300)에서 실측.

## 1. Predator 버튼
- 컬렉션: **ACPI 키보드** `\\?\ACPI#10251749#4&1b03d6cc&0#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}`
- Raw Input: `MakeCode=0x75`, `Flags=0x02 (E0)`
- 저수준 훅(WH_KEYBOARD_LL): `scan=0x75`, `vk=0xFF`, `flags=0x01 (EXTENDED)` / keyup `0x81`
- 동작: 1회 입력 → PredatorSense 4 프로세스 기동, 부모는 **`sihost.exe`**(UWP 활성화)
- 차단 실험: 훅에서 `E0 75` swallow → **앱 기동 0건** (실측)
  - `SWALLOW 07:46:43 (0x01)`, `SWALLOW 07:46:44 (0x81)` → 07:46:54 PredatorSense 0개

## 2. Turbo 버튼
- 컬렉션: HID `col06`, **UsagePage 0x88 / Usage 0x01**, InputReportByteLength **3**
- 리포트: **`04 85 FF`**
- 에이전트 경로: `AcerQAAgent!FUN_1403A0360` → JSON 조립 → `0x1403A09C4 call FUN_1400A7E30` 로 WS 전송
- KeyEvent: `{"Command":"KeyEvent","Action":"Notify","Param1":1}` → 앱 로그 `Switch Circle Mode 1`
- 반환값(`al`): 앱 실행 중 1(동초 KeyEvent), 앱 종료 0 — 앱 실행→종료 후에도 0(구독 정리)

## 3. 개입 지점 비교
| 지점 | 실측 결과 | 비고 |
|---|---|---|
| WH_KEYBOARD_LL swallow (0x75) | Predator 기동 차단 확인 | 사용자 세션, 관리자/재부팅 불필요 |
| Raw Input (RIDEV_INPUTSINK) | 관찰만 가능 | 에이전트 전송을 막지 못함(복사본) |
| AcerQAAgent 5바이트 패치 | KeyEvent 0건 확인 | 모드 순환 차단 유일한 실측 경로 |
| app.asar 수정 | 미실시 | 업데이트 덮어쓰기 위험 |

## 4. Scancode Map 상호작용
- 과거 `E0 75 → E0 52(Insert)` 매핑이 남아 있으면 훅에는 `vk=0x2D, scan=0x52`로 보여 swallow 조건 불일치.
- 매핑 제거 후 `E0 75 / vk 0xFF`로 복귀 → 리스너 v3 정상.

## 5. 검증 타임라인 (요약)
```
04:09:50 swallow Predator E0 75 (#1)          → 앱 0
04:10:12 hit 04 85 FF → inject Predator       → 앱 4 프로세스, KeyEvent 0
04:10:56 hit 04 85 FF → inject Predator       → 포커스 유지, 프로세스 4, KeyEvent 31 유지
원본 복원 → schtasks /Run PSQAPatch           → 패치본(0c6db9d3…) 자동 복구
```

## 6. 주요 주소
- `FUN_1403A0360` (Turbo KeyEvent 발행), `0x1403A09C4` call, `FUN_1400A7E30` (전송)
- 파일 오프셋 `0x39FDC4` = VA `0x1403A09C4`
- 원본 바이트 `E8 67 74 D0 FF` → 패치 `31 C0 90 90 90`
