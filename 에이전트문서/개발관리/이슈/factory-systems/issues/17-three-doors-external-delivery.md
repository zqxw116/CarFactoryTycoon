# 창고 입고문3개 왕복과 외부 중간 납품

Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 요청과 구현

사용자 항목6. 북측 입고문3개 경로를 연결하고 중간 납품은 출고문 밖에서 인계한다.

문 경유점·외부 인계·복귀bay와 노면을 연결했다. 가짜 적재 충돌 원인이던 station trigger 대신 Carry 입력 시 유효·표시 중인 물리Renderer.localBounds를 합산했다. 원본 프리팹trigger는 보존했다.

## 검증 근거

door1은 같은ID의 외부Z60.4 제품3개 적재→내부 복귀→하역 trace를 확인했다. door2는x93/Z52.7외부→Z52.3내부·trips3을 확인했고 해당 표본의 적재 활성 전환은 미표본이다. door0은counter만 확인했다. 준비된2공정차는 같은 지게차로x57/z-29→(70,-55) 인계, 차량inactive, 성공1회/160원 정확히1회, Visible2→26을 확인했다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

출고와 마지막 복귀/하역은 분리 준비 표본이다. 모든 문을 같은 수준으로 전수 왕복 검사한 것은 아니다. 프로토타입 대표 경로 범위로 수락하며 실제 보급 연결은 [18번](18-external-transfer-persistent-forklifts.md) 근거를 따른다.

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.
