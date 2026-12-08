# 지게차 충돌 방지 경로·적재 크기와 장애물 우회

ID: factory-systems/23
Category: enhancement
Status: ready-for-agent
State: open
Progress: 축 경로 실험·대표 물류 검증 보존 / NavMesh 없는 A*·4+1 창고 물류 승인 후 24번에서 구현 진행
Priority: now — 사용자가 밝힌 충돌 방지 목적과 기존 경로의 차이 정리

## 사용자 목적과 범위

2026-11-16 사용자는 X/Z 축 이동이 목적이 아니라 충돌을 막기 위한 설명이었다고 정정했다. 빈차와 적재차의 점유 크기가 달라지고, 두 지게차가 마주칠 수 있으며, 기둥·상자를 발견하면 미리 우회할 수 있어야 한다는 목적이다. 엄격한 X 우선/Z 후순서를 확정하지 않는다. 이전 축 순서 선택 질문은 이 설명으로 대체되었다.

후속 사용자 승인으로 NavMesh 없는 A* 통로 탐색과 후륜 조향·적재 점유 크기·양보 시험을 먼저 수행하고 메인 창고 물류에 연결한다. 4대 창고 지게차와 별도 차량 납품 지게차, 북측 3문·랙 1~3층·ExteriorYard 확장은 [24번 승인 명세·계획](../24-warehouse-fleet-and-navigation.md)에서 진행한다. 앞선 미승인 상태는 이 승인으로 대체한다. 엄격한 X/Z 축 순서는 요구가 아니다.

## 현재 유지한 구현과 검증

기존 수동 시험 [22번](22-forklift-driving-test.md)에 A/B/C 목표 transform과 개별/순회 경로 시험을 추가했다. 공유 ForkliftAxisRoute는 초기 heading 정렬→X 직선→접선 원호→Z 직선을 생성하며, 이미 축에 정렬된 단일 직선도 허용한다. 수동 입력은 순회 대기 큐까지 취소하고 목표 이동 시 현재 실제 pose에서 재계획한다. 마지막 Rigidbody 이동 반영 뒤 실제 앞축 위치를 확인해 도착을 표시한다. 경로가 없거나 막히면 대각선 fallback으로 성공 처리하지 않는다.

A/B/C 개별 및 연속 순회의 실제 도착을 확인했다. 연속 표본의 최대 프레임 이동 0.0644226m, yaw 변화 1.719146°, 조향 42.54921°, 새 오류 0이었다. 이 시험은 축 경로와 후륜 기구학 검증이며 일반 장애물 우회 탐색 구현은 아니다.

메인은 공유 후륜 조향 math와 외부 복귀→창고의 X 직선·R3.2 원호·Z 직선 1구간만 유지했다. 기존의 화물/바퀴 접지·경로 표본 충돌 검사, 문 열림, 인계·정산 1회, 하역·복귀 흐름을 보존했다. 다른 일반도로 및 종단 도킹/후진은 기존 경로다. 미검증 출고 ③의 추가 두 변경은 검증된 복귀 적용 단계로 원복했고 해시 일치와 새 컴파일 오류 0을 확인했다.

8배 준비 표본에서 외부 인계 1회/100원, 동일 지게차 창고 복귀·주차, credit 12→24를 확인했다. 그 뒤 별도 QA로 credit을 5로 낮춰 receiving 실제 왕복 1회 후 17이 됐다. 사용자 수동 조립·새 차량 자연 전체 생산 완주·모든 입출고 경계 검증은 아니다.

## 남은 설계·검증

빈차/적재차의 차체·화물 점유 영역, 두 지게차 양보·재계획, 기둥·상자 사전 우회는 24번의 별도 시험→메인 fleet→짧은 통합 QA 순서로 구현·검증한다. 랙·기둥·컨베이어는 고체 장애물로 유지하고 계약·화물 활성·문·1회 정산·복귀를 보존한다. 23번의 축 경로/대표 물류 이력과 24번의 새 기능 완료 여부를 구분한다.

## 참고 자료

- [Unity AI Navigation 2.0 — About NavMesh Obstacles](https://docs.unity.cn/Packages/com.unity.ai.navigation%402.0/manual/AboutObstacles.html): 움직이는 장애물의 국소 회피와 정지 장애물 carving에 의한 경로 재계획을 구분하는 공식 참고다. 이번 승인 기능의 지게차 경로는 NavMesh를 사용하지 않는다.
- [Stanford 차량 경로 계획 자료 — Hybrid A* 참고 후보](https://ai.stanford.edu/~ddolgov/papers/dolgov_gpp_stair08.pdf): 비교 조사 링크이며 채택 결정이 아니다.

## 증거와 복원

공통 폴더: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/forklift_drive_prep/`.

`axis_individual_qa.txt`, `axis_unity_qa.txt`, `axis_test_overview.png`는 A/B/C 시험 근거다. `main_first_qa.txt`는 인계/복귀/입고 표본, `main_qa_restore.txt`는 일반 저장 2키 원문 동일·QA 원문 복원·임시 플래그 false·배속 1·Car_Factory 3 Edit/clean 근거다. 기존 사용자 dirty와 원본을 보존했다. Graphify query/update는 모두 uv trampoline canonicalize 오류로 실패했다. 빌드·커밋·푸시·Notion 없음.