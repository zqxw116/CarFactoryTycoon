# Matt Pocock 스킬 설정 재검토안 v2 (2026-11-03)

상태: 2026-11-03 사용자 승인 후 적용 완료. 설정3개와 초기이슈4개/INDEX 및 AGENTS·HANDOFF·개발이력을 반영했다. 아래는 승인 당시 설계안이며 실제 운영 문서는 개발관리/설정과 개별 이슈를 따른다. v1을 대체한다.
대상 저장소: C:/Users/sky/Desktop/GitClone/CarFactoryTycoon.
확정된 사용자 선택: 작업·이슈 원본은 로컬, Notion은 개발 완료 정리, 기본 triage 상태 5개 유지. 이 선택은 다시 묻지 않는다.

## 읽은 문서와 판단 근거

- AGENTS.md / CLAUDE.md: 규칙은 AGENTS 단일 원본, CLAUDE는 @AGENTS.md 참조. 여섯 상시 문서 역할과 신규 MD의 임시 시작·사용자 확인 후 승격 규칙.
- HANDOFF.md: 최신 플레이 피드백/작업자 실험, 아트 진행, 구 마일스톤 인계가 함께 들어 있다. 다음 세션의 짧은 진입점이면서 개별 작업의 상태 원본까지 맡으면 중복된다.
- GAME_DESIGN.md: 확정 규칙·결정 이력·미결 안건을 이미 담고 있다. 상단 최신 개정이 예전 본문을 대체한다고 명시한다. 8장 12개 안건은 사용자 플레이 후 결정할 의제이지 승인된 구현 티켓이 아니다.
- DEV_HISTORY_LOG.md: 과거 설계/구현과 날짜별 검증 이력. 끝의 최신 기록과 앞의 당시 미완료 표현은 구분해야 한다. 과거 내용을 현재 상태처럼 고치거나 모든 TODO를 이슈로 옮기지 않는다.
- IDEA_MEMO.md: 미채택 도시/공장 확장·다차종·랙 배치 아이디어. 자동으로 구현 대기열에 넣으면 사용자 결정 전 개발을 시작하게 된다.
- ART_DIRECTION.md / ASSET_GENERATION_PROMPTS.md: 아트 규칙과 제작 입력 자료. 에셋 목록/미결 표현만으로 미완료 티켓을 만들지 않고 이후 HANDOFF/제작 기록과 대조한다.
- 임시/README.md: 이 폴더는 오래 두지 않는 초안/분석 위치다. v1처럼 영구 설정·지속 작업관리 전부를 여기에 두는 것은 의도와 어긋난다.
- 과거논의사항/README.md: 폐기된 방향은 참고 자료이며 최신 GAME_DESIGN이 대체한다.
- 최근 PLAY_FEEDBACK/PICKUP_COLLISION 계획과 WORKER_INTERACTION 실험 기록: 완료 구현과 미채택 실험을 구분할 근거.

구체적 불일치 예: HANDOFF 차량 트랙 상단에는 대응표가 다음 작업이지만 뒤에는 11-03 완료로 적혀 있다. GAME_DESIGN 상단은 망치1초·접촉 레버/투입인데 예전 본문에는 이전 간격·클릭 투입이 남아 있다. 단순 TODO 수집이나 마지막으로 읽은 문장 우선 방식은 금지한다.

## 권장 구조

기존 여섯 상시 문서는 역할·이름을 유지한다. 새 폴더는 실행할 작업과 스킬 설정만 담당한다.

에이전트문서/
  HANDOFF.md                  현재 세션 진입점·진행 작업·중요 이슈 링크
  GAME_DESIGN.md              확정 게임 설계
  ART_DIRECTION.md            확정 아트 규칙
  ASSET_GENERATION_PROMPTS.md  제작 입력 자료
  IDEA_MEMO.md                미채택 아이디어
  DEV_HISTORY_LOG.md          날짜별 개발 이력
  개발관리/
    설정/issue-tracker.md
    설정/triage-labels.md
    설정/domain.md
    이슈/INDEX.md             ID·제목·링크·분류. 상세 상태를 따로 복제하지 않음
    이슈/<feature>/spec.md    기능이 커서 명세가 필요할 때만
    이슈/<feature>/issues/01-<slug>.md
  임시/                      조사·비교·실험·초안. 기존 규칙 유지
  과거논의사항/              폐기된 기획·종료한 논의 참고

승인 시 AGENTS.md의 새 MD 규칙에 좁은 예외를 추가한다: 개발관리의 설정/이슈/인덱스는 정식 관리 위치에 직접 작성할 수 있다. 일반 분석/비교/메모는 계속 임시에서 시작한다. 이 변경은 모든 MD를 자유롭게 흩어 놓는 허용이 아니다.

지금 GLOSSARY.md·ADR 폴더를 추가하거나 기존 설계/결정 이력을 복사하지 않는다. 향후 실제 용어 혼동·독립 기술 결정 기록 필요가 생길 때 기존 원본의 부족분만 제안한다.

## 실제 적용할 설정 내용

### AGENTS.md — Agent skills 블록

```markdown
## Agent skills

이 저장소에서는 Matt Pocock 스킬의 기본 `.scratch/`, `docs/agents/`, 루트 용어집 경로 대신 아래 프로젝트 설정을 따른다. 공통 규칙은 이 AGENTS.md에서 관리하며 CLAUDE.md는 기존 참조를 유지한다.

### Issue tracker

개발 요청·버그·진행 상태의 원본은 로컬 Markdown이다. `에이전트문서/개발관리/설정/issue-tracker.md`를 따른다. Notion은 개발 완료 내역 요약용이다.

### Triage labels

기본 needs-triage / needs-info / ready-for-agent / ready-for-human / wontfix를 사용한다. 상세는 `에이전트문서/개발관리/설정/triage-labels.md`.

### Domain docs

Single-context. HANDOFF → GAME_DESIGN을 먼저 읽고 작업 종류에 따라 아트·제작·이슈 문서를 읽는다. `에이전트문서/개발관리/설정/domain.md`를 따른다. 기존 결정의 복제본을 만들지 않는다.
```

### 개발관리/설정/issue-tracker.md

```markdown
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
```

### 개발관리/설정/triage-labels.md

```markdown
# Triage labels

| 스킬 역할 | 로컬 Status | 의미 |
| --- | --- | --- |
| needs-triage | needs-triage | 검토·재현·중복 확인 필요 |
| needs-info | needs-info | 필요한 정보가 부족함 |
| ready-for-agent | ready-for-agent | 범위와 완료 조건이 충분해 에이전트가 작업 가능 |
| ready-for-human | ready-for-human | 사람의 판단·직접 작업 필요 |
| wontfix | wontfix | 채택하지 않음 |

하나의 구현 이슈에는 하나의 Category(bug/enhancement)와 하나의 triage Status를 사용한다. 완료/종료는 issue-tracker의 State/Resolution으로 기록한다. Wayfinder 탐색 티켓의 claimed/resolved는 별도 워크플로 상태다. 로컬 트래커이므로 외부 서비스 라벨을 만들지 않는다.
```

### 개발관리/설정/domain.md

```markdown
# Domain docs

단일 게임 프로젝트이므로 single-context다. 용어·결정의 별도 복제본을 설정 단계에서 만들지 않는다.

## 읽기 순서

1. AGENTS.md: 공통 작업 규칙·승인·Unity 작업 제약.
2. 에이전트문서/HANDOFF.md: 최신 진행 위치와 관련 이슈 링크.
3. 에이전트문서/GAME_DESIGN.md: 확정 게임 설계. 상단 개정이 옛 본문을 대체하는 범위를 확인한다.
4. 해당 로컬 이슈와 연결된 조사·검증 기록.
5. 아트 작업은 ART_DIRECTION, 생성 작업은 ASSET_GENERATION_PROMPTS, 결정 경위가 필요할 때 DEV_HISTORY_LOG의 관련 날짜 기록.

IDEA_MEMO는 미채택 아이디어, 과거논의사항은 참고 자료다. 둘을 현재 구현 지시로 읽지 않는다. 문서에 '예전/폐기/보류/프로토타입 후 결정'이라고 적힌 내용은 실행 가능한 확정 요구사항과 구분한다.

GAME_DESIGN의 기존 개념과 이름을 사용한다. 부착과 체결, 재고 더미와 대기 슬롯처럼 의미가 다른 개념을 섞지 않는다. 확정 설계나 결정과 충돌하면 원문 위치·차이·현재 구현 증거를 제시하고 판단이 필요한 부분만 사용자에게 묻는다. 최신 날짜만으로 서로 다른 대상(기존 차량/새 아트 차량, 실험/실제 적용)의 규칙을 덮어쓰지 않는다.

용어집/ADR이 없으면 작업을 계속한다. 독립 문서가 실제 필요한 시점에 기존 원본과 중복되지 않는 범위·위치를 제안한다. GAME_DESIGN과 DEV_HISTORY_LOG를 분할·이동하는 작업은 별도 범위다.
```

## 초기 이관 후보 — 현재 재검증 전의 제안

1. Worker_Helmet 원본 Avatar 스케일 재검증: 기록상 실험용만 보정. bug / needs-triage, 우선 확인 권장. 현재 에셋이 이후 수정됐을 수 있으므로 과거 측정치를 현 상태로 단정하지 않는다.
2. 작업자 집기·운반 전환의 실제 게임 채택 판단: A/B 실험은 완료, 실제 채택은 미확정. enhancement / ready-for-human. 실험 재실행·시각 평가 후 범위를 정하며 패키지 전면교체를 자동 착수하지 않는다.
3. 대시보드 Y90도·트렁크 등 재고 배치: bug / needs-triage, 사용자 지정 저우선순위. 고정 슬롯과 자기 뒤 더미 분리는 이미 구현됐으므로 그 부분을 다시 개발하지 않는다.
4. 새 세단 부품의 Unity 검증·통합 준비: enhancement / needs-triage. 대응표는 완료 기록과 연결하고 남은 검증만 확인한다. 비용 발생이나 메인씬 교체 승인을 포함하지 않는다.

위 후보는 소프트웨어 수정 착수 명령이 아니다. 선택한 정리 범위에 따라 문서/현행 코드의 중복 확인 후 필요한 티켓만 만든다.

다음은 이관하지 않는다: 완료한 망치1초/슬롯/숫자깊이 등, 구 방향 할 일, 미채택 도시·차종 아이디어, GAME_DESIGN8장 전체의 자동 구현 티켓화.

## 사용자에게 확인할 적용 범위

권장: 설정3개+AGENTS의 좁은 경로예외를 적용하고, 위 현행 미해결 후보만 중복 확인 후 초기 이슈로 정리한다. HANDOFF에는 링크/다음 진행만 반영하며 전체 과거 이력을 일괄 재작성하거나 이동하지 않는다.

더 작게 진행: 설정만 적용하고 기존 작업의 이슈 이관은 하지 않는다.

승인 결과: 사용자가 정식 개발관리 폴더 예외와 설정+실제 남은 작업 선별·등록을 선택했다. GitHub CLI 설치·Notion 게시·커밋·푸시는 승인 범위에 포함하지 않았고 수행하지 않았다.
