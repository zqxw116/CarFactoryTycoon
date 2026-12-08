# 기존 Blender 외부 환경 연결·문밖 가시성

Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 요청과 구현

사용자 항목5. 이미 제작한 Blender 외부 환경의 존재·Unity 연결과 문밖 공간을 재사용한다.

원본 ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v29/Factory_Warehouse_v29.blend와 Assets/@Resource/Models/Factory/Factory_V29_Art/Factory_V29_ExteriorYard.fbx 및 저장 씬 인스턴스를 확인했다. 파생 벽/노면과 외부 가림 인계점을 연결하고 원본 아트를 보존했다.

## 검증 근거

실제 중간 납품이 출고축x57/z-29를 지나 외부(70,-55) 인계점에 도달했고 입고door1/2도 외부 경계를 통과했다. 주 에이전트는 복귀bay/park 결과 캡처2장을 검토했다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

캡처는 return-bay-2026-11-15.png와 return-park-2026-11-15.png이며 실외 출고 운행 중 사진이 아니다. 모든 내부 시점의 차폐·외부 미술 품질을 전수 승인한 결과로 확대하지 않는다. 다른 세션 Blender 작업과 원본 모델은 변경하지 않았다.

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.
