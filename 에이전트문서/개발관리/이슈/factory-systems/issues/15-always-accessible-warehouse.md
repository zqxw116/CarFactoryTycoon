# 창고 상시 접근과 부품 운반 셔터

Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 요청과 구현

사용자 항목4. 창고는 상시 접근하고 해금 잠금은 컨베이어 생산 쪽에 적용한다. Dock_Shutter.003은 위로 열려 외부 부품 운반에 사용한다.

창고 경계와 생산 잠금을 분리하고 북측3문·파생 벽/노면·운반 셔터를 연결했다. 기존 창고 고용/보급을 유지했다.

## 검증 근거

대표 창고 경계 구성과 입고door1의 외부 제품 적재→내부 하역, door2의 외부→내부 통과를 확인했다. 창고 보급자 실제 두 차례 하역으로 재고0→6→12도 확인했다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

door0은 운행counter만 확인했다. 모든 해금 단계의 자연 보행·닫힌 문 점유·취소 경계는 전수 미검증이다. 과거 [01번](01-area-and-warehouse.md)의 당시 검증을 덮어쓰지 않는다.

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.
