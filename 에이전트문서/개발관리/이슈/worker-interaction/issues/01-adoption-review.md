# 작업자 집기·운반·부착 전환의 실제 게임 채택 판단

ID: worker-interaction/01
Category: enhancement
Status: ready-for-human
State: open
Priority: P2
Created: 2026-11-03

## 출처

사용자의 Animation Rigging 레퍼런스 제안과 별도 작업자 테스트 요청. [실험 결과·실행법](../../../../임시/WORKER_INTERACTION_SPIKE_2026-11-03.md).

## 완료된 부분과 남은 판단

A/B 테스트 씬은 이미 만들어졌고 기록상 양쪽3회 체결·재고4→1·재충전 검사와 기술 비교를 완료했다. 이 실험을 다시 개발하는 티켓이 아니다.

현재 코드 대조: `Assets/Experiments/WorkerInteraction/WorkerInteractionLab.cs`에 REACH/LIFT/PLACE 및 TwoBoneIK 실험이 있다. 실제 `PrototypeProcessCrew.cs`는 Fetch에서 집은 뒤 기존 PrototypeGrip/UpdateAttachmentCarryPose/AdvancePlayerAttachment 경로를 사용한다. 실험용 BuildLocalAvatar는 실험 설정 코드에만 있다.

기록상 A 손목 오차는 약0, B는 평균약5mm/최대15mm이고 일부 팔 도달 한계가 남았다. 이는 이전 실험 수치이며 이번 등록에서 다시 측정한 수치는 아니다. 새 패키지 전면 교체가 더 좋다는 결론은 없다.

## 원하는 결과

사용자가 연속 동작을 보고 현재 방식 유지/기존 IK에 사전 손 뻗기·Lift·Place 전환만 보완/새 리깅 추가 실험 중 방향을 결정한다. 판단 결과를 이 이슈에 남기고 구현이 필요하면 승인된 범위와 완료 조건을 구체화한다.

## 범위와 완료 조건

- [ ] 테스트 씬에서 Reach/Carry/Place와 연속 재생을 비교한다.
- [ ] 개선할 구간과 유지할 구간을 사용자 판단으로 기록한다.
- [ ] 채택 시 실제 게임 대상(사람 NPC/플레이어/보급·주유)과 적용 순서·검증 기준을 정한다.
- [ ] 채택하지 않을 경우 이유와 실험 완료 사실을 남기고 종료한다.

실험 완료와 실제 게임 적용 완료를 구분한다. 이 티켓은 패키지 교체나 모든 캐릭터에의 적용을 자동 승인하지 않는다.

## 의존성

실제 NPC에 적용하기 전 [원본 Avatar 점검](../../worker-avatar/issues/01-helmet-scale.md)을 확인한다. 테스트 씬의 시각 평가 자체는 독립적으로 할 수 있다. 손·상체·발·손가락 보정은 별개 범위다.

## Comments

- 2026-11-03: 사람의 시각적 채택 판단이 남아 ready-for-human으로 등록. 기존 테스트 결과와 실제 공정 코드를 대조했으며 새 구현/Play 검사는 하지 않았다.
