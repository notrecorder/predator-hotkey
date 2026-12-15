# Patching — AcerQAAgent 5바이트 (KeyEvent 전송 생략)

## 대상
- 파일: `C:\Windows\System32\AcerQAAgent.exe`
- 버전 기준 SHA256: `bd6335047624a145d513e8720b7536f11cb416a1b2f9401ef6667836ce72518a`
- 오프셋: `0x39FDC4` (VA `0x1403A09C4`)
- 원본: `E8 67 74 D0 FF` (`call FUN_1400A7E30`)
- 패치: `31 C0 90 90 90` (`xor eax,eax; nop;nop;nop`) → WS 전송 생략

## 수동 절차
```bat
sc stop AcerQAAgentSvis
:: 프로세스 종료 대기 (실행 중 이미지 매핑 시 쓰기 거부)
takeown /f "C:\Windows\System32\AcerQAAgent.exe" /a
icacls "C:\Windows\System32\AcerQAAgent.exe" /grant *S-1-5-32-544:F
icacls "C:\Windows\System32\AcerQAAgent.exe" /grant *S-1-5-18:F
:: PatchAgent.exe 실행 (5바이트 검사 후 패치/스킵)
C:\Program Files\PredatorHotkey\PatchAgent.exe
sc start AcerQAAgentSvis
```
- 쓰기 실패 원인 2가지(실측): ① TrustedInstaller 소유 ACL, ② 서비스 프로세스가 이미지 매핑 중.
- 권한 주체 주의: 수동 실행이 관리자 계정이면 Administrators 권한이 필요하고, 태스크(SYSTEM)는 SYSTEM 권한이 필요.

## 자동 재패치
```bat
schtasks /Create /TN PSQAPatch /TR "C:\Program Files\PredatorHotkey\PatchAgent.exe" /SC ONLOGON /RU SYSTEM /RL HIGHEST /F
```
- 재부팅 시 1회 검사. 이미 패치면 즉시 종료, 원본이면 패치.
- 업데이트로 오프셋이 바뀐 빌드는 "unknown build"로 건너뜀(수동 확인 필요).

## 원복
```bat
sc stop AcerQAAgentSvis
:: 프로세스 종료 대기
copy /y "<백업>\AcerQAAgent.exe.orig" "C:\Windows\System32\AcerQAAgent.exe"
sc start AcerQAAgentSvis
```
- 백업 SHA256이 원본 해시와 일치하는지 확인 후 복사.

## 보안 메모
- SYSTEM 태스크가 실행하는 exe는 **Users 쓰기 불가 위치**에 둘 것.
  - 예: `C:\Program Files\PredatorHotkey` + `icacls /inheritance:r /grant SYSTEM:F /grant Administrators:F`
  - `C:\ProgramData` 하위는 기본 ACL상 Users에게 쓰기 권한이 상속될 수 있음(실측: `Users:(WD,AD,WEA,WA)`).
