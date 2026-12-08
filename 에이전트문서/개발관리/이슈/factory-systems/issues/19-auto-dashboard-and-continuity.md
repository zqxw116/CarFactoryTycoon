# 자동 시작 대시보드 정체와 일과 연속 진행

Category: bug
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 요청과 구현

사용자 항목8. 초기 대시보드 정체를 해소하고 자동 관전은 일과 팝업에 끊기지 않게 한다. 일반 플레이 하루 정산은 유지한다.

차체 밖6cm에 있던 defaultWorkStand만 실제hull+workerRadius+0.035m로 보정했다(hasWorkPose=false/차량override 없음). 안전한 외부 접근점 후 차체 내부로 재진입하던 자동 경로도 보완했다. Opened26/Visible2에서 숨겨진3공정을 선택하지 않도록index>=VisibleProcesses이면 대기한다. 실패Blocked에서도Running/ContinuousSimulation을 유지한다.

## 검증 근거

자연SM_A의crew0/1/2가 각각부품1개·3타·실패없음으로 체결했다. 가드 수정 뒤Running=true/Blocked=false로 엔진커버 집기 실패가 재발하지 않았다. 실패Blocked 표본에서도Running=true/ContinuousSimulation=true/IsSettlement=false를 확인했다. 최종Edit/배속1/씬clean/일반·QA저장 및 플래그 복원을 확인했다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

새SM_A로 초기0원부터26공정 전체 생산·최종 완성차 출고를 다시 완주한 결과는 아니다. JSON auto_before_fix.after_fix의 not yet tested 및F8명시시험 잔여는 개별 계측 범위이며 자연 고용crew 체결 표본과 구별한다. 과거 [10번 전체 생산](10-full-automatic-run.md) 검증은 당시 차량/범위로 유지한다.

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.
