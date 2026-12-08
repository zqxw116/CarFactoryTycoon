# Robot BA V5 Unity 연결 인계 — 2026-11-14

- 소스: ArtSource/Props/RobotArm/Robot_BA_V5_2026-11-14/.
- 기존 RobotArm/Rig_Arm_2/Rig_Arm_3/Rig_Arm_4/Rig_Arm_5 노드, IK target, 관절 제한/속도/rotationAxis를 보존한다. 새 FBX 루트로 기존 게임 프리팹 전체를 갈아 끼우지 않는다.
- 이름별 MeshFilter 외형만 교체한다. Arm_1→고정 베이스, Arm_2/Arm2_metal→Rig_Arm_2, Arm_3→Rig_Arm_3, Arm_4/Arm_4_metal→Rig_Arm_4, Arm_5/Arm_6→Rig_Arm_5.
- Arm_1_bolt, Arm2_bolt, Arm_6_code는 0삼각형이다. 이전 형상은 비활성화하되 노드를 삭제할 필요는 없다.
- UnityMeshData.json은 기존 메시 로컬 좌표의 미터 단위 데이터다. positions/normals/uv/submeshes/materials를 Mesh에 연결하고 재질 슬롯 순서를 유지한다. 좌표 반전 때문에 삼각형 winding을 이미 뒤집었다. 다시 뒤집지 않는다. Unity에서 실제 가져오기는 미검증이다.
- FBX 직접 사용 시 원본 Arm.fbx와 import scale/axis 옵션 및 MeshFilter 로컬 기준을 확인한다. Blender 재임포트만으로 Unity importer 동등성을 보장하지 않는다.
- URP Lit: BaseColor는 sRGB, Normal은 Normal map, MetalSmooth는 sRGB Off이며 R=metallic/A=smoothness다. BaseMap 사용 시 tint 흰색, 노멀 강도 약 0.55부터 대조한다. plain 색상/metallic/smoothness와 텍스처 이름은 UnityMeshData.json을 따른다.
- 기존 Rig_End(0.282,-0.576,-0.025)와 새 PartAttachment(0.25054545,0.000001297,0.01909115)는 다른 접점이다. endEffector를 새 판 접점에 연결한 뒤 기존 타겟/도달 범위를 확인한다. 관절 설정을 지우거나 AutoSetupBasic으로 덮어쓰지 않는다.
- V5에는 압착 애니메이션 클립이 없다. 35mm 압착 연결 시 Arm_6 및 부착 부품/접점을 함께 이동시키고 위치 리셋을 확인한다.
- 플레이 중 .cs 수정 금지. 이번 작업에서는 씬/프리팹/C#에 손대지 않았다. Unity MCP 추가 조회 실패로 실제 importer, URP 외관, 픽업/체결, 전 관절 범위 충돌은 미검증이다.

V5 외형은 새로 만들었으나 관절 호환 방식/새 접점 연결 주의는 V4와 동일하다. V4 사용자의 외형 반려를 해결하기 위한 검토본이며 Unity 채택·적용은 아직 하지 않았다. 실제 whole 렌더와 studio HDRI 조명본은 동일한 9,420tri 모델이다.
