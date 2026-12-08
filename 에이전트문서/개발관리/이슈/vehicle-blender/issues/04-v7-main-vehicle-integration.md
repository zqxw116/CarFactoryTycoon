# 차량 V7 A 메인 전환·B/C 원본 정리

ID: vehicle-blender/04
Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: A 기본 차량 전환·대표 API 연동 검증 완료 / 전체 생산·운반 재완주 제외
Priority: completed — 사용자 지정 신규 모델 적용 범위

## 요청과 구현

2026-11-16 사용자 요청으로 V7 A를 메인 차량으로 전환하고 B/C를 정리했다. 이전 [factory-systems/13 경로 확인](../../factory-systems/issues/13-blender-car-path-confirmation.md)과는 별도 요청이다.

`Assets/Car_Factory/Models/ABC_V7/` → `Assets/Car_Factory/Models/Cars/ABC_V7/` 이동에서 폴더·Car_A_V7·Car_B_Hatch_V7·Car_C_Fastback_V7·textures GUID를 유지했다. B/C는 원본 보존 및 폴더 정리만 했으며 생산 차종 등록은 하지 않았다.

기존 `Car_SM_A_10K_Production.prefab`을 보존하고 `Assets/@Resource/Prefabs/Vehicles/Car_A_V7_Production.prefab`에 27개 기존 조립 부품 아래 V7 렌더러 53개를 연결했다. 소스 대비 최대 행렬 차이 2.384186E-07. 기존 부품 제어·포즈·그립·콜라이더·대차를 유지했다. 새 트림 사본 3개는 VehiclePaintable=False, 새 유리 사본은 6개 슬롯에 적용하고 premultiply 키워드를 보정했다. 세척 exterior 참조는 새 Body__Surface다. 재질 사본은 `Assets/@Resource/Models/Vehicles/Car_A_V7_Production/`에 있다.

`ProcessAuthoringProfile.asset` 기본 ID SM_A_10K·useAssemblyStock=1은 유지하고 해당 prefab 참조 1곳만 바꿨다. 열려 있던 clean 편집 draft도 같은 참조로 동기화했다. CarPool은 기본 프로필의 prefab을 생성하고 ProcessAuthoringLayout은 같은 prefab의 AssemblyPart를 PartType별 재고 템플릿으로 지정하므로 차량·대기 재고·운반 부품이 같은 새 외형을 사용한다. 사용자 authoring 포즈/그립/재고 배치 수정은 하지 않았다.

## 검증과 완료 범위

- 자연 투입 1대 확인. Spray API 42회로 세척 5,440셀 coverage 1 / washClean=true.
- 대시보드 Controll 부착 API 및 망치 API 3회로 currentWork 50/50, gate 해제 확인. 실제 플레이어 입력 검사는 아니다.
- 중간 dispatch 지정·인수 임계점 도달·repair lock 확인. dispatchSettled=false, deliveries=0이며 지게차 실운반·정산은 이번 새 모델로 재검증하지 않았다.
- 정적 전체 형상 이미지는 격리 미리보기다. 자연 26공정 완주·모든 부품 실제 체결·성능·최종 출고 통과 증거로 사용하지 않는다.
- 독립 파일 검토에서 27개 부품 비시각 직렬화 override 차이 0, root BoxCollider/Rigidbody/MeshCollider 데이터 보존, 옛 Origin 렌더러의 비활성 부모와 대차 보존을 확인했다.

대표 적용 및 위 연동 표본 범위로 종료한다. 이전 차량의 전체 생산/물류 검증 수준을 새 V7에 그대로 전가하지 않는다. 추가 승인 대기 없음.

## 증거와 복원

공통 상위 폴더: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/`.

- `vehicle_v7_validation.json` 및 `vehicle_v7_move_evidence.txt`, `vehicle_v7_prefab_evidence.txt`, `vehicle_v7_bind_evidence.txt`, `vehicle_v7_glass_evidence.txt`.
- `vehicle_v7_allparts_static.png`: 격리 정적 전체 형상.
- `vehicle_v7_washed_runtime.png`: 실제 세척 후 공장 화면.

종료 Edit·Car_Factory 3 clean·배속 1. QA 임시 키 원문과 임시 저장 플래그 false 복원. 일반 저장은 QA 플래그로 분리했으나 사전 스냅샷이 없으므로 비트 비교를 주장하지 않는다. C# 수정·씬 저장·빌드·커밋·푸시·Notion 없음. Graphify query는 uv trampoline 오류로 실패했으며 코드 변경이 없어 update 대상은 없었다. 기존 `.meta` 무시 정책을 유지했으므로 추후 동기화 시 새 에셋과 GUID 보존을 함께 확인한다.

## Comments

원본 프리팹·V7 A/B/C 모델과 사용자 기존 dirty는 보존했다. 새 V7 운반·모든 공정 재검증은 본 적용 범위 이후 별도 작업이다.