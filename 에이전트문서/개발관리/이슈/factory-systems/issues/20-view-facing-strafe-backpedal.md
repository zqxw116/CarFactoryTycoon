# 시점 방향 유지 옆걸음·뒷걸음

Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 요청과 구현

사용자 항목9. 수동 플레이어는 시점yaw를 향한 채A/D 옆걸음·S 뒷걸음을 한다. 몸·운반 기준도 같은yaw를 유지하며 마우스는 자유 상태다.

수동 몸 방향을ViewYaw로 맞추고1/3인칭 모두 signed입력을 기존 방향별Animator에 전달한다. 기존 이동방향회전·전진 애니메이션 분기는AutoDriving에서 유지했다. 기존 검사 기대값을 갱신했다. 신규 클립/원본 차량/평균 수직속도 점프는 변경하지 않았다.

## 검증 근거

실제1/3인칭 각각A MoveX=-3.4/D +3.4/S MoveZ=-3.4, 몸/시점forward 내적1.0을 확인했다(6표본).

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

대각선/달리기/정지 시점 회전/앵커·상체·도구의 시각 품질 전체를 검사한 결과는 아니다. 자동 조작 관련 성공은 [19번](19-auto-dashboard-and-continuity.md) 표본 범위를 따르며 개별 모션 튜닝은 후순위다.

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.
