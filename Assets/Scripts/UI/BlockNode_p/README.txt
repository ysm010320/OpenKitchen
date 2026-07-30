BlockNode 분할 파일 구성

1. BlockNode.cs
- 기존 MonoBehaviour 핵심 클래스
- Inspector에 노출되는 필드
- Awake 초기화
- 기존 Unity 컴포넌트 연결을 유지하기 위해 파일명을 BlockNode.cs로 유지

2. BlockNode.InputUI.cs
- 입력창 연결 및 생성
- 입력창 배치
- 입력값 조회
- 상호작용 UI 판별

3. BlockNode.BlockType.cs
- 블록 타입 설정
- 블록 제목 변경
- SetGender 전용 UI
- PopulationGuest 전용 UI
- 타입별 입력창 표시

4. BlockNode.Drag.cs
- 블록 드래그 시작
- 블록 이동
- 드래그 종료

5. BlockNode.Connections.cs
- 입력·출력 핀 연결선 위치 갱신

적용 방법

- 기존 BlockNode.cs를 백업합니다.
- 기존 BlockNode.cs를 새 BlockNode.cs 내용으로 교체합니다.
- 나머지 4개 파일을 같은 Unity 프로젝트 폴더에 넣습니다.
- 모든 파일의 namespace는 기존과 동일한 NodeSystem입니다.
- 클래스 로직, 함수명, 변수명, 기본값은 변경하지 않았습니다.
- 파일 분할을 위해 class 선언에 partial 키워드만 추가했습니다.
