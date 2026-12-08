# 초기 차량 세척 범위·속도와 물 효과 확대

Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 요청과 구현

사용자 추가 요청. 초기 물 분사가 더 넓게 퍼지고 표면을 빠르게 씻게 한다.

sprayRadius0.95→1.4m, CleanPerSecond3→5, 물방울크기0.045→0.06/초당방출160→240으로 임시 조정했다. 분사각은반경비례로 약20.17도다. 기존4.5m사거리·노즐→표면접촉/차폐·반대편세척차단·전체coverage조건·원본재질/모델은 유지했다.

## 검증 근거

직렬화FirstProductionSettings자산이 없는Bootstrap CreateInstance경로이며 실제runtime반경1.4m/자산경로없음을 확인했다. 새세척설정으로 자연SM_A가 첫3공정 체결까지 도달했다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

프로토타입 범위로 수락했다. 이전/이후 전체세척시간 비교·시각 물효과 품질·모든 차폐 경계 시험을 추가하지 않았다. 전역shader나 별도wetness시스템은 만들지 않았다.

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.

## 2026-11-24 v46 실제 자동 세척 정체

바닥 FBX의 주 슬래브 와인딩이 뒤집혀 MeshCollider가 상면 y=−0.41m 대신 아랫면 y=−0.85m에 닿았다. 씬에는 원본 정점과 개구부를 보존한 충돌 전용 메시를 지정했다. v46 자동 세척은 인피드 인접 개구부를 피하는 실측 x≈51m에서 진행하고, 정차 후 실제 발판·캡슐·분사 시야를 사용한다. 기존 세척 면과 판정은 유지했다.

실제 `Car_Factory 3` 26개 공정 고용 상태에서 일반 8× 자동 모드 첫 차체가 110.99 게임초에 100% 세척, 9공정 완료까지 진행했다. 10번 왼쪽 앞문에서 고용 작업자 인수와 자동 플레이어 슬롯 집기가 실패해 같은 차체 출고는 미확인이다. 본 게임/QA 저장 키는 동일했다. 근거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-24/Wash QA/자동 세척 검증.md`.

### 최종 재검증

창고 상자 스케줄러만 멈춘 정상 주문 한 건의 4배속 QA에서 동일 차체가 100% 세척, 26개 공정, 검사, 주유, 1,600원 정산, 열린 셔터 통과와 정상 풀 반환을 완료했다. 창고 스케줄러를 켠 별도 대표 시험은 연속 주문 두 대가 각자의 홀드에 도착한 후 모두 100% 세척되는 것을 확인했다. 일반·QA 저장 키는 각 시험 전후 동일했다. [최종 자동 세척·출고 기록](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-24/Wash QA/자동 세척 검증.md>)
