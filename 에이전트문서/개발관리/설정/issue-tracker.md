# Issue tracker: Local Markdown

작업 요청·명세·검증·진행 상태의 원본은 이 저장소 안의 로컬 Markdown이다. Notion은 개발 완료 내역 요약용이며 백로그/진행 상태 원본으로 쓰지 않는다.

## 위치

- 작업 목록: 에이전트문서/개발관리/이슈/INDEX.md. ID·제목·링크와 분류를 제공한다. 상세 상태의 원본은 각 이슈다.
- 기능별 명세(필요할 때): 에이전트문서/개발관리/이슈/<feature>/spec.md.
- 개별 작업: 에이전트문서/개발관리/이슈/<feature>/issues/<NN>-<slug>.md. 01부터 번호를 매기며 한 파일에 여러 독립 작업을 합치지 않는다. ID는 feature/NN으로 식별한다.
- publish/fetch the issue tracker는 이 경로의 로컬 파일 작성/읽기를 뜻한다. GitHub Issues나 Notion 티켓을 자동 생성하지 않는다.

## 이슈 최소 내용

제목, Category(bug/enhancement), Status(기본 triage 5개 중 하나), State(open/closed), 우선순위와 근거, 출처 문서·사용자 요청, 현재 관찰된 현상, 원하는 결과, 작업 범위, 완료 조건, 검증 근거, 의존성, 승인 대기 내용을 담는다. 추가 조사·결정은 ## Comments에 누적한다.

완료는 필요한 구현/검증을 끝내고 State: closed, Resolution: completed로 기록한다. 채택하지 않음은 Status: wontfix / State: closed와 이유를 기록한다. 미재현 버그를 바로 ready-for-agent로 표시하지 않는다. 손맛·비주얼 평가를 기술 PASS로 대체하지 않는다. 구현 완료·사용자 확인·커밋/푸시 여부는 구분해 쓴다.

## 기존 문서와 연결

- HANDOFF는 현재 진행/핵심 차단 이슈만 링크한다. 전체 상세 상태를 복제하지 않는다.
- 확정 설계는 GAME_DESIGN, 아트 규칙은 ART_DIRECTION, 제작 입력은 ASSET_GENERATION_PROMPTS에 유지한다.
- 채택 전 아이디어는 IDEA_MEMO에 유지한다. 아이디어 등록은 개발 착수 승인이 아니다.
- 과거 이력은 DEV_HISTORY_LOG에 보존한다. 이전 당시 TODO를 최신 미해결 이슈로 자동 이관하지 않는다.
- 새 이슈는 기존 구현·최신 이력·다른 이슈와 중복을 확인한 뒤 만든다. 문서에서 발견한 현상은 현재 코드/재현을 확인하기 전에는 '기록 기반 후보'라고 표시한다.
- 완료 시 이슈에 증거, HANDOFF에 현재 상태, DEV_HISTORY_LOG에 날짜별 요약을 기록한다. 설계가 바뀐 경우에만 해당 설계 원본을 갱신한다.

## Notion

개발 완료 묶음의 변경 내용·검증·한계·커밋이 있으면 실제 해시를 요약한다. 진행 중 작업 목록이나 미채택 아이디어를 완료처럼 게시하지 않는다. '실험 완료'와 '실제 게임 적용 완료'를 구분한다. 외부 기록·커밋·푸시는 기존 사용자 승인 규칙을 유지한다.

## Wayfinder

같은 feature 아래 map.md(Notes/Decisions-so-far/Fog)와 issues/NN-<slug>.md를 쓴다. 탐색 티켓은 Type: research/prototype/grilling/task, Status: open/claimed/resolved를 따른다. 구현 이슈의 triage Status와 구분한다. Blocked by: NN, NN의 모든 항목이 resolved이면 진행 가능하다. 열린·미점유·의존성 없는 가장 작은 번호를 먼저 선택하고 작업 전 claimed로 저장한다. 해결 시 ## Answer와 map의 Decisions-so-far에 답/링크를 남긴다.
