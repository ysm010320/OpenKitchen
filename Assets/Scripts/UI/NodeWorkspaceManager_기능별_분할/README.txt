NodeWorkspaceManager 기능별 분할 구조

1. NodeWorkspaceManager.cs
- 싱글톤 인스턴스
- 공용 필드
- Awake 초기화

2. NodeWorkspaceManager.UI.cs
- 블록 생성 버튼 생성
- 공용 버튼 생성
- VR 실행 버튼 생성

3. NodeWorkspaceManager.Nodes.cs
- 노드 생성
- 블록 타입별 프리팹 선택

4. NodeWorkspaceManager.Connections.cs
- 핀 연결 시작
- 임시 연결선 갱신
- 연결 완료 및 취소

5. NodeWorkspaceManager.SaveLoad.cs
- 그래프 저장
- 그래프 불러오기
- PopulationGuest 전용 데이터 저장 및 복구

적용 방법
- 기존 NodeWorkspaceManager.cs는 새 NodeWorkspaceManager.cs 내용으로 덮어쓰는 것이 안전합니다.
- 나머지 .cs 파일을 같은 Unity 프로젝트 폴더에 추가합니다.
- 모든 파일의 namespace는 NodeSystem으로 동일해야 합니다.
- 모든 클래스 선언에 partial이 들어가야 합니다.
- 기존 NodeWorkspaceManager.cs의 .meta 파일은 유지하는 것이 좋습니다.

주의
- 함수 내부 로직과 변수명은 변경하지 않고 기능별 파일 이동만 했습니다.
- Unity Inspector에는 NodeWorkspaceManager 컴포넌트 하나로 표시됩니다.
