# OpenKitchen

외식업 창업 시뮬레이션 VR. 가게 조건을 정하고, VR 안에서 가게를 직접 운영해 본 뒤 결과 보고서를 받습니다.
Unity 6 · Meta Quest · 캡스톤 디자인 팀 프로젝트.

## 화면 흐름

메인메뉴 → 위저드(가게 설정) → VR 시뮬레이션 → 결과 보고서

## 기술

Unity 6 · C# · Meta XR SDK (Interaction SDK) · XR Interaction Toolkit · uGUI · TextMeshPro · Unity Version Control

## 코드 위치

| 폴더 | 내용 |
|---|---|
| `Assets/Scripts/UI/BlockEditor` | 위저드(가게 설정), 저장·불러오기 |
| `Assets/Scripts/UI/SimulationRunner` | 시뮬레이션 진행, HUD, 주방·키오스크 모드 |
| `Assets/Scripts/Simulation` | 손님, 주문, 서빙, 결과 계산 |
| `Assets/Scripts/Rigging` | Meta Interaction SDK 연결(레이·이동·손) |
| `Assets/Scripts/Data` | 인구·지역 데이터, 위저드 설정 → 시뮬레이션 값 변환 |

## 이 저장소에 대해

- 개발은 Unity Version Control 에서 했고, 그 기록(체인지셋 206개, 브랜치 14개)을 그대로 Git 으로 옮겼습니다.
  - 커밋 메시지 앞의 `Changeset: N` 이 원래 체인지셋 번호입니다.
  - 브랜치 이름의 `-` 는 원래 `/` 입니다. 예: `main-hud-ui` = `/main/hud-ui`
- 라이선스·보안 때문에 모든 기록에서 뺀 것이 있어, 그대로 열면 일부 모델·소리·글꼴이 비어 보입니다.
  - 에셋 스토어 에셋 (식당·캐릭터·애니메이션·발소리·효과음 팩 등)
  - 소리 파일, 일부 글꼴(재배포가 허용되지 않거나 확인되지 않은 것)
  - API 키·서버 주소 (`Assets/Resources/ApiConfig.txt` 는 빈 값)
  - 팀 내부 문서와 개인 도구 설정
