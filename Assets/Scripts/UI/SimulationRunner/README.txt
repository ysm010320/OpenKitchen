SimulationRunner 블록 기능별 분할 구조

[핵심]
SimulationRunner.cs
- 공용 필드
- Update
- partial 클래스의 중심 파일

SimulationRunner.Lifecycle.cs
- Start
- 저장된 명령 불러오기
- 시뮬레이션 시작

SimulationRunner.CommandRunner.cs
- ExecuteCommands
- 블록 타입별 실행 함수 호출

[블록별 기능]
SimulationRunner.Block.SpawnGuest.cs
- SpawnGuest

SimulationRunner.Block.PopulationGuest.cs
- PopulationGuest
- PopulationGuest 손님 개별 생성
- 기본 손님 색상 적용

SimulationRunner.Block.FoodOrder.cs
- ChooseFood
- OrderFood

SimulationRunner.Block.Table.cs
- MoveToTable
- Sit

SimulationRunner.Block.Cooking.cs
- MakeFood
- WaitFood

SimulationRunner.Block.WaitEat.cs
- WaitNextGuest
- EatFood

[공통 기능]
SimulationRunner.Environment.cs
- 환경 오브젝트 검색

SimulationRunner.UI.cs
- 주방장 자막
- 손님 말풍선
- 한글 폰트

SimulationRunner.Dialogue.cs
- 대화 진행 입력 및 대기

SimulationRunner.Kitchen.cs
- 주방과 조리 UI

SimulationRunner.Tables.cs
- 테이블 등록
- 음식 서빙

[트리거]
TouchAdvanceTrigger.cs
TouchBringFoodTrigger.cs
TouchTableTrigger.cs

적용 방법
1. 기존 SimulationRunner가 들어 있던 파일은 새 SimulationRunner.cs 내용으로 덮어쓰세요.
2. 나머지 파일을 같은 Unity 스크립트 폴더에 추가하세요.
3. 기존 파일의 .meta는 유지하는 것이 안전합니다.
4. 모든 SimulationRunner 파일은 namespace Simulation과 partial 선언이 동일해야 합니다.
5. Unity Inspector에는 SimulationRunner 컴포넌트 하나로 표시됩니다.

주의
- 기존 블록 동작을 기능별 전용 코루틴으로 옮겼습니다.
- 블록 명령 순서는 기존과 동일하게 순차 실행됩니다.
- MoveToTable과 Sit은 콜백이 모두 끝날 때까지 기다린 뒤 다음 블록으로 진행합니다.
