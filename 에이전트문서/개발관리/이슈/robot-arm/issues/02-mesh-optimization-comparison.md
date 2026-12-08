# 신형 로봇·지게차 메시 경량화 비교

ID: robot-arm/02
Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Priority: completed — 별도 비교본과 대표 변환 표본 확인

## 요청과 현재 결과

사용자가 원본을 보존한 채 UnityMeshSimplifier quality 0.8 메시와 원본을 별도 씬에서 비교하도록 요청했다. 원본 경계와 UV seam/foldover, 곡률 보호를 켰다. 기준은 기존 Mesh Compression Low 임포트다. 모든 메시와 서브메시 인덱스 합으로 측정했다.

| 대상 | 정점 원본 → 파생 | 삼각형 원본 → 파생 | 삼각형 감소 |
| --- | --- | --- | --- |
| 로봇 | 14,688 → 14,276 | 11,685 → 10,861 | 7.05% |
| 지게차 | 19,912 → 19,253 | 15,791 → 14,481 | 8.30% |

quality 0.8은 목표이며 보호 제약으로 요청한 20% 감소에 미달했다. 곡률만 끈 메모리 표본은 로봇 동일, 지게차 19,252 정점/14,479 삼각형이었다. 개선이 미미하여 보수 설정을 유지했다. 하드 노멀·재질 경계의 완전 보존은 보장하지 않는다.

## 산출물과 근거

- 원본 로봇: Assets/@Resource/Models/Robots/Robot_NewTripo/RobotArm_NewTripo_3_15.prefab; 파생: Assets/@Resource/Models/MeshOptimizationTest/Robot_Q80.prefab.
- 원본 지게차: Assets/@Resource/Prefabs/Vehicles/Forklift_Optimized.prefab; 파생: Assets/@Resource/Models/MeshOptimizationTest/Forklift_Q80.prefab. 파생 mesh 22개는 같은 폴더.
- 비교 씬: Assets/Scenes/MeshOptimizationTest.unity. 2×2 원본/경량본과 실제 실측 라벨, layer 31 카메라 격리. 격리 렌더 workspace mesh_optimization_isolated.png는 root가 확인했다.
- MIT UnityMeshSimplifier 커밋 53fdb3122645bcd3ad2c258235200dff3dfbaa9b의 Runtime 소스는 Assets/Editor/MeshOptimization/UnityMeshSimplifier/에 Editor 전용 보관했다. LICENSE.txt와 SOURCE.txt 포함.
- workspace mesh_optimization_stats.json은 메시별 정점·모든 서브메시 삼각형 및 transform/컴포넌트 타입/재질 비교 결과다. 독립 검토자가 파생 asset 개별 카운트를 대조했다. 전체 직렬화값과 실제 동작 검증은 아니다.
- workspace mesh_optimization_generation_code.txt는 실행한 메모리 생성 명령의 복원본, mesh_optimization_scene_code.txt는 씬 생성 명령. mesh_optimization_comparison.png는 예전 씬 혼입본이며 최종 증거가 아니다.
- 원본 FBX 두 파일은 이전 백업 바이트와 동일하다. 원본 prefab/meta 전체의 작업 전후 바이트 동일은 사전 해시 부재로 주장하지 않는다.

## 대표 검증과 한계

격리 PreviewScene의 원본/파생 로봇에 같은 목표로 SolveStep 180회를 적용하자 각각 오차 0.933mm, 팔끝 위치 및 4개 관절 각도 차이 0이었다. 기존 Supply 지게차 리그 복제에 파생 메시 10개를 연결한 뒤 앞바퀴 부모를 30도 회전하고 포크 캐리지를 0.1m 움직였을 때 원본/파생 자식 변환이 일치했다. workspace mesh_optimization_motion.json. 직접 solver/transform 표본이며 실제 전체 픽업·물류 Play나 사용자 시각 승인은 아니다. 메인 자동 교체, 장시간 QA, 빌드, 커밋, 푸시, Notion은 하지 않았다. 직접 quality를 조정하는 사용자용 안전 메뉴는 제공하지 않았다.

Graphify query/update 각 1회는 uv trampoline canonicalize 오류로 실패했다.

