# Worker_Helmet 원본 Avatar 스케일 정합 재검증

ID: worker-avatar/01
Category: bug
Status: needs-triage
State: open
Priority: P1
Created: 2026-11-03

## 출처와 우선순위

[작업자 실험 기록](../../../../임시/WORKER_INTERACTION_SPIKE_2026-11-03.md), [현재 인계](../../../../HANDOFF.md)의 원본 Avatar 문제. NPC 전반의 리타겟과 모션 판단에 영향을 줄 수 있어 다른 모션 변경 전에 확인한다.

## 현재 확인한 사실

2026-11-03 Unity MCP에서 원본 프리팹을 읽기 전용으로 조회했다. Worker_Base는 valid=True/isHuman=True/humanScale=0.9779493, Worker_Helmet은 valid=True/isHuman=True/humanScale=97.80041이다. 각 프리팹은 이름이 같은 원본 FBX의 Avatar를 참조한다. 실험용 TestWorkerAvatar.asset은 존재한다.

실험 당시에는 손 높이가 약89m로 나타났고 별도 실험 Avatar로 보정했다는 기록이 있다. 이번 등록에서는 현재 메인 씬의 애니메이션을 재생하거나 손 높이를 다시 측정하지 않았다. 현재 확인 사실은 에셋 스케일 차이이며, 과거 재현 수치를 오늘의 새 런타임 측정으로 취급하지 않는다.

## 원하는 결과

실제 NPC 메시·뼈·Avatar의 스케일이 일치하고 걷기·망치·양손 운반에서 정상 크기와 자세로 리타겟되는지 판정한다. isValid/isHuman만으로 통과시키지 않는다.

## 범위와 제약

- 우선 read-only 재현과 원인 구분. 원본 importer/Avatar와 실험용 복사본의 skeleton 기준을 대조한다.
- 수정이 필요하면 별도 복사본에서 검증한 뒤 변경 범위를 명시한다. 다른 진행 중 아트 변경을 덮어쓰지 않는다.
- 관련 위치: `CarFactoryTycoon/Assets/@Resource/Models/Characters/Worker/Worker_Helmet.fbx(.meta)`, 같은 분류의 Worker_Helmet.prefab, `Assets/Experiments/WorkerInteraction/TestWorkerAvatar.asset`.
- 플레이 중 .cs 수정 금지. 이 티켓 등록은 원본 에셋 수정 착수 승인이 아니다.

## 완료 조건

- [ ] 현재 NPC에서 idle/걷기/망치/양손 운반을 재생하고 키·손 위치·Avatar 스케일을 측정해 재현 여부를 기록한다.
- [ ] 스케일 차이의 원인과 원본/실험 모델 차이를 설명한다.
- [ ] 수정할 경우 정상 크기·본/그립·애니메이션 회귀와 누락 참조가 없는 것을 확인한다.
- [ ] 수정이 불필요하거나 이미 해결됐으면 현재 근거를 남기고 종료한다.

## 의존성과 승인

실제 NPC에 모션 개선을 적용하기 전 확인할 선행 사항이다. 사용자 시각 평가는 기술 측정과 구분한다. 수정·외부 기록·Git 작업은 해당 작업 요청과 AGENTS의 승인 범위를 따른다.

## Comments

- 2026-11-03: 스킬 설정과 기존 작업 선별·등록 승인에 따라 생성. 원본 프리팹 조회만 수행했으며 수정/Play 재현은 하지 않았다.
