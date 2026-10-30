# intent/

Claude Academy [AI-native SDLC — Capture as intent.md](https://academy.claude.com/courses/ai-native-sdlc-playbook/capture-intent) 기준.

의도(proto-spec)만 둔다. **구현 방법·체크리스트·완료 로그는 넣지 않는다.**

| 단계 | 문서 |
|------|------|
| 1. Intent | 여기 `intent/*.md` |
| 2. Design / Spec | 필요 시 별도 명세 (`*_spec.md` 등) |
| 3. Plan / Build | Cursor Plan 또는 작업 세션 |
| 4. 완료 기록 | `PROJECT_INFO.md` 진행 상황 |

## 사용법

1. `_TEMPLATE.md`를 복사해 `intent/<짧은-영문-kebab>.md`로 저장한다.
2. Problem / Outcome / Affected / Constraints / Open questions만 채운다.
3. Author가 검토·수정한 뒤 Status를 `reviewed` 또는 `accepted`로 올린다.
4. 구현·스펙·플랜은 intent가 accepted된 뒤에 한다.
5. 취소하면 Status를 `closed`로 두고 이유를 Open questions 또는 문서 상단에 한 줄 적는다.

`PROJECT_INFO.md`는 프로젝트 현황·완료 로그·구조 메모다. intent와 역할을 섞지 않는다.
