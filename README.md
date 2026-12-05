# OpenKitchen

외식업 창업 시뮬레이션 VR. 가게 조건을 정하고, VR 안에서 가게를 직접 운영해 본 뒤 결과 보고서를 받습니다.
Unity 6 · Meta Quest · 캡스톤 디자인 팀 프로젝트.

## 시연

<table>
<tr>
<td width="50%"><img src="docs/media/final-demo.gif"><br><sub>최종 시연 (아래 영상)</sub></td>
<td width="50%"><img src="docs/media/prototype.gif"><br><sub>프로토타입 (아래 영상)</sub></td>
</tr>
<tr>
<td><img src="docs/media/settings-scene.gif"><br><sub>설정 화면 시연 (아래 영상)</sub></td>
<td><img src="docs/media/cost-rate.jpg"><br><sub>원가율 · 메뉴 가격 추천</sub></td>
</tr>
<tr>
<td><img src="docs/media/main-menu.jpg"><br><sub>메인 메뉴</sub></td>
<td><img src="docs/media/settings.jpg"><br><sub>시뮬레이션 설정 · 업종 세부 내용 (성별·연령대, 방문 시간, 비용)</sub></td>
</tr>
<tr>
<td><img src="docs/media/loading.jpg"><br><sub>로딩 화면</sub></td>
<td><img src="docs/media/vr-hud.jpg"><br><sub>VR 운영 현황 · 설정 창</sub></td>
</tr>
<tr>
<td><img src="docs/media/passthrough.jpg"><br><sub>패스스루 (실제 조리 공간)</sub></td>
<td><img src="docs/media/result-report.jpg"><br><sub>결과 보고서</sub></td>
</tr>
<tr>
<td colspan="2"><img src="docs/media/flow.jpg"><br><sub>시스템 흐름</sub></td>
</tr>
</table>

### 영상

**최종 시연**

https://github.com/user-attachments/assets/275f6c29-3c49-4638-b4f1-2f1938e629b9

**설정 화면 시연**

https://github.com/user-attachments/assets/01cf54d7-aea9-4535-9738-e19ccbe30afa

**프로토타입**

https://github.com/user-attachments/assets/a0788bfd-a9b6-4131-aa74-70e49fc3ce00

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
