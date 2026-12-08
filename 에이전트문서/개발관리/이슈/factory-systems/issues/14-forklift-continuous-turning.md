# 지게차 이동·조향과 연속 회전

Category: bug
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 2026-11-15 프로토타입 기능 범위 수락 · 아래 검증 한계 유지
Priority: completed — 실제 대표 표본과 주 에이전트 검토로 수락

## 2026-11-19 생산 지게차 피벗 보정

공급/입고 FBX 인스턴스의 가시 후륜 중심이 기존 반대쪽 부모 피벗에서 각각 약 1.27m 떨어져 있었다. FactoryLiftRig에서 최적화 휠 2·3·4·6을 메시 중심의 차체축 피벗으로 연결하고 실측 반경으로 전후진 회전을 표시한다. 후륜 조향은 이동 곡률에서 계산하며 기존 전륜 경로 기준점, 렌더러 초기 자세와 원본 씬을 보존했다. 구 모델은 기존 피벗을 사용한다.

저장된 생산 씬의 격리 Edit preview에서 실제 공급·입고 모델과 입고 복제 3대의 production Move를 검증했다. 모두 피벗 4개, 직진 전륜 롤 약 17.93°, 전륜 조향 0°, 선회 후륜 조향 약 −33.64°, 회전 중 바퀴 중심 상대 오차 최대 5.62µm, 역주행 롤 복귀 오차 최대 0.00041°다. 독립 시험 씬은 기존 피벗 4개와 후륜 −30°/전륜 0° 표시를 확인했다.

실제 생산 경로/물리와 출고 구역 예약을 사용한 빈차 샘플은 (110,76) 외부 주차점에서 셔터 .003 외부 대기점 (93,61)까지 676 고정 스텝 후 위치·방향 오차 0으로 도착했다. 차체 이동은 44.44m다. 경로 그림은 저장된 공장 preview 위 실제 경로 preflight의 368개 차체 좌표를 표시한다. `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/forklift_wheel_revision/forklift_outbound_route.png`. 이 검증은 격리 Edit 샘플이며 전체 Play, 적재 운반, 다중 차량은 미검증이다. 사용자 수정 중인 ProcessAuthoringScene은 dirty 상태를 보존했다.

공장 Play 중 Hierarchy의 Warehouse_Background_Fleet를 선택하고 Scene 뷰에서 Gizmos를 켜면 활성 링크 방향을 표시한다. 청록은 전진, 주황은 후진 링크다. 표시는 경로 후보의 연결 관계이고 특정 지게차가 선택한 곡선은 위 그림의 샘플과 같이 계산된다. 공장 lane node 원본 좌표는 WarehouseNavigationSetup.BuildWarehouseDraft에 있다.


## 요청과 구현

사용자 항목3. 지게차가 이동·바퀴 조향을 따라 연속 회전하고180도 즉시 전환하지 않게 한다.

전륜축 기준 고정 기어Dubins 경로(반경1.8/3.2m), 충돌sweep와 바퀴 노면 검사를 적용했다. 빈차 복귀는R1.8 곡선으로 기존 주차점에 연결한다.

## 검증 근거

수치806경로/167pose PASS. 실제 준비된2공정차 실외 운반과 별도 준비 복귀 구간의 하역→같은 지게차 원래 주차점(76.2,-.41,31.33) 복귀·Available=true·obstruction=null을 확인했다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`. 준비된 출고·복귀 표본과 자연 생산 표본은 서로 다른 실행이다. 새SM_A를 처음부터26공정 전체 재완주한 결과로 확대하지 않는다.

## 남은 범위와 의존성

전체 행/모든 장애물 경계와 바퀴·상자 접지·가감속의 시각 품질은 미승인이며 사용자 모션/배치 튜닝은 후순위다. [17번](17-three-doors-external-delivery.md)·[18번](18-external-transfer-persistent-forklifts.md)과 같은 물류 기능 범위로 수락했다.

추가 승인 대기 없음. 커밋·푸시·Notion 게시 없음. 다음 기능 개발은 [11번 구매·업그레이드·운영UI](11-main-upgrades-and-purchase-ui.md)다.

## Comments

종료는 합의한 프로토타입 기능 범위의 수락이며 전 동선·모든 경계·개별 모션 품질 승인과 구별한다.
