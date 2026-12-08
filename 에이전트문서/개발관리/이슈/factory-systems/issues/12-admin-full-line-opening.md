# 관리자 전체 라인 개방과 실제 출고 구간 동기화

Category: bug
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 요청과 구현

사용자 항목1. 작업자 배치뿐 아니라 벨트·설비·검사·출고 구간까지 실제로 개방한다.

미인수 계약은26공정으로 승격하고 tutorial gate를 해제했다. 이미 운반 중인 계약은 유지하고 해당 정산 뒤 실제 개방을 적용한다.

## 검증 근거

관리자 열린 공정/출고/표시26·검사 존재를 확인했다. 별도2공정 운반 표본은 계약과표시2를 유지하다 실외 인계·160원1회 정산 뒤 Visible2→26으로 전환했다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

취소·닫힌 문 점유·모든 계약 전환 경계를 전수 검사하지 않았다. 실제 외부 운반 근거는 [17번](17-three-doors-external-delivery.md).

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.
