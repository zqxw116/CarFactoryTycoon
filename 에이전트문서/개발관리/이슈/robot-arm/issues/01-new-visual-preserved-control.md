# 새 로봇 외형 부분 교체·기존 제어 보존

ID: robot-arm/01
Category: enhancement
Status: ready-for-agent
State: open
Progress: 메인 공정 26대 R3 적용·Unity 재로드 확인 / 전체 생산 Play·외형 간섭 미검증
Priority: now — 실제 슬롯 픽업·체결, 외형 간섭 및 편집 씬 동기화 확인

## 2026-11-22 R3 외형 적용

- 메인 `Car_Factory 3`의 공정 26대에 R3를 적용했다. 기존 NewTripo 12대는 `RobotArm_6000_R3.prefab`, 레거시 14대는 `StationController_R3.prefab`을 사용한다. 두 사본은 `Assets/@Resource/Models/Robots/Robot_6000_R3/`에 있다. 원본 프리팹과 기존 12대 비활성 복구 팔을 보존했다.
- NewTripo 사본은 기존 파트 배치를 따르고, 레거시 사본은 각 기존 관절 간 길이와 베이스 폭에 맞춰 R3 메시를 연결했다. 기존 관절, `Rig_End`, 추적·체결 로직과 콜라이더를 유지했다. FBX의 메시 11개와 URP/Lit 재질 슬롯 19개를 확인했다.
- Unity 6000.3.25f1 배치에서 실제 메인 씬을 재로드했다. 26대 모두 공정 참조, 관절 설정과 대기·부품 목표의 90 스텝씩 표본 궤적이 교체 전과 같았다. 초기 및 표본 해에서 `Rig_End`와 프레스판 표면의 최대 최단 거리는 1.41 mm였다.
- 전체 생산 Play, 작업물 운반·체결과 외형 간섭은 남았다. 독립 복제본인 `ProcessAuthoringScene`은 기존 편집 데이터를 유지했다.
- 교체 직전 씬과 검증 보관본은 작업공간의 `Blender/2026-11-22/Factory v46 - Robot R3 and lift guards/Working files/`에 있다. 복구 파일은 `Car_Factory 3 before Unity R3.unity`, 비교 로그는 `robot_r3_batch_verify.log`다.

## 2026-11-16 NewTripo 교체 이력

2026-11-16 사용자 요청으로 새 로봇 외형을 기존 공장 제어에 연결했다. Car_Factory 3의 26대 중 아래 12대만 신형을 적용·저장 후 재로드했다. 나머지 14대는 solid collider/접근·도달 문제로 기존 로봇을 유지한다. 전체 교체 완료 이슈로 닫지 않는다.

새 프리팹: `Assets/@Resource/Models/Robots/Robot_NewTripo/RobotArm_NewTripo_3_15.prefab`. 원형 대비 균일배율 3.15, 모델 메시 11개+연결부 1개, 합계 11,685tri(연결부 528tri 포함), 무광 알베도. 기존 IK 설정을 사용했고 C# 소스와 원본 FBX는 수정하지 않았다. IK의 사전 hash 스냅샷은 없으므로 원본과 바이트 동일 비교 완료를 주장하지 않는다.

| 구분 | StationController 번호와 부품 |
| --- | --- |
| 신형 12대 | 35 FrontDoor_Right, 41 Wheel_FrontRight, 62 BackMirror_Right, 69 Bumper2, 61 BackMirror_Left, 25 CarSeat_Left, 32 BehindWindow_Right, 44 Wheel_BehindLeft, 68 BehindLight_RightSmall, 52 Trunk, 31 BehindWindow_Left, 42 Wheel_BehindRight |
| 기존 14대 | 21 Controll, 22 Engine, 23 EngineCover, 24 CarSeat_Right, 33 FrontWindow, 34 FrontDoor_Left, 43 Wheel_FrontLeft, 51 Bumper, 53 Hood, 63 FrontLight_Left, 64 FrontLight_Right, 65 BehindLight_RightBig, 66 BehindLight_LeftBig, 67 BehindLight_LeftSmall |

## 검증과 한계

초기 격리 표본에서 대기→유리 집기→목표→대기 잔차 약 1~4mm, 수평 유지 수직 변화 약 0.1mm 및 기존 정적 26목표 오차 약 0~17mm를 확인했다. 이후 실제 PrototypeProcessCrew 슬롯/그립 목표가 달라 같은 결과를 실제 픽업 성공으로 전가하지 않고 다시 확인했다.

- 35번 실제 Play QA에서 FrontDoor_Right 예약→재고 12→11→Approach 및 IsPlayerAttaching을 확인했다. 완전 체결은 미검증이다.
- 나머지 신형 11대는 실제 Play crew의 슬롯 pickup 목표를 정적 solver로 확인해 오차 0~9mm(대기 목표 0~15mm)였다. 차량 gate는 QA 가정이며 전체 운반·sweep·통행·이동 차량 체결 검증은 아니다.
- root가 `robot_factory_35_final.png`의 최종 화면을 검토했다. 기술 표본을 모든 공정 동작 품질 승인으로 확대하지 않는다.
- 기존 공정 편집 씬은 StationController를 복제해 별도 저장하는 구조이므로 메인 12대 변경이 자동 반영되었다고 확인하지 않았다. 사용자 튜닝·draft를 보존하기 위해 재생성/덮어쓰기는 하지 않았다.

## 원본 보존과 복구

교체한 각 공정에서 원본 팔을 `RobotArm_Legacy_Original` 비활성 자식으로 보존했다. 복구 시 해당 원본을 다시 활성화하고 이름을 RobotArm으로 복원하며 `station.robotArm`을 원본에 연결하고 신형을 비활성화한다. 개별 공정의 GlobalObjectId·원래 local pose·활성 상태는 manifest를 따른다.

- 저장소 manifest: `Assets/@Resource/Models/Robots/Robot_NewTripo/Robot_Rollback_Manifest.txt`.
- workspace manifest: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/robot_rollback_manifest.txt`.
- 적용 전 씬 백업: 같은 workspace의 `Car_Factory_3_pre_robot_backup.unity`.
- 실제 슬롯/후보 및 화면 증거: 같은 workspace의 `robot_runtime_batch.txt`, `robot_offset_candidates.txt`, `robot_factory_35_final.png`.

메인 저장·재로드 후 Edit/clean 및 일반·QA 성장 저장 복원을 확인했다. 사용자 기존 변경은 보존했다. Git status는 worktree 오류로 확인하지 못했다. Graphify query는 uv canonicalize 오류로 실패해 제한된 파일 확인으로 대체했으며 이번 로봇 C# 변경이 없어 update 대상은 없었다. 빌드·커밋·푸시·Notion 없음.

## 남은 작업

남은 14대의 실제 슬롯 접근·도달 문제를 분리해 보완한 뒤 기존 팔과 대조한다. 적용한 12대도 이동 차량의 실제 픽업→운반→완전체결 및 충돌/통행 경계를 확인한다. 공정 편집 씬 반영 방법은 기존 사용자 튜닝을 보존하는 방식으로 확인한다. 이 범위가 남아 있으므로 State: open을 유지한다.

## 2026-11-22 R3 손목 중심 재정렬

사용자가 지정한 `ArtSource/Models/RobotArm/RobotArm_6000_R3_B.blend`의 프레임 1을 기준으로 FBX 11개 메시의 정점 차이가 0.18 μm 미만임을 확인했다. 두 작업 프리팹에서 파트 4·7·11·12를 손목의 한 좌표계와 균일 배율로 맞췄다. 손목 메시 11에 대한 프레스판 7의 정규화 좌우 편차가 최대 2.591 mm에서 0.301 mm로 줄었다. 원본은 0.298 mm다. 26대의 초기 자세, 대기 자세 및 부품 목표 자세에서 프레스면과 `Rig_End`의 최대 최단 거리는 0.003 mm였고 기존 IK 표본 궤적은 동일했다. 검증 로그는 작업공간의 `Blender/2026-11-22/Factory v46 - Robot R3 and lift guards/Working files/Unity R3 wrist alignment.log`에 있다.
