# 차량원본 Blender 부품 분리 시험
- ID: vehicle-blender/01
- Category: prototype
- Status: ready-for-agent
- State: closed
- Resolution: completed-prototype
- 요청: Tripo 웹 ‘차량원본’을 DCC Bridge로 가져와 Blender MCP에서 시험. 진행2026-11-10~11.
- 에셋: b191f2b4-c454-4e05-b81e-feaca412506b, 웹 Pro에 이미 생성된 P2.0 Quad 모델. 유료 생성/분할 API 호출 없음.
- 연결: 사용자 Downloads/Tripo3d_Blender_Bridge-latest/Tripo3d_Blender_Bridge(v1.1.0)를 현재 Blender5.2에 등록·활성/저장. 웹 재연결 뒤 connected=true 확인. 브라우저제어가URL확인불가로중단되어 전송은사용자수행. 이후Blender에서동일모델2개확인.
- 원본:10405verts/10302faces(quad8134+tri2168)/18436triangles,96연결요소. 기본크기 약(.609,1.000,.574)m, 아직실제차량스케일결정안함. boundary2516/non-manifold2736는입력메시상태이며 폐곡면·collider완료가아님.
- 원본blend+packedtexture를별도저장. 별도Study씬에서원본복사본과15개그룹 부품복사본 비교. 기존떨어진연결요소를공간영역으로그룹화했으며 source기하수정없음.
- 15그룹:Body_Remainder,Wheel_FL/FR/RL/RR,Bumper_Front/Rear,Grille_Front,Headlight_L/R,Taillight_L/R,Mirror_L/R,Plate_Front.
- 검사:source기하fingerprint변경없음, 모든분리face의원래좌표+UV corner집합 정확동일. 전체10302faces/18436triangles 유지. FBX별도씬재import15meshes/동일면·tri수/UV존재/4K텍스처packed PASS.
- 애니메이션프리뷰:1=assembled,40=exploded,80=reassembled. Source import씬/Study/FBX검사씬을blender파일에보존,현재Study40프레임.
- 산출물은 저장소 ArtSource/Models/Vehicles/Car_Original/BlenderStudy_2026-11-10/에 있음:Car_Original_Imported.blend,Car_Original_Parts_Study.blend,Car_Original_Parts_Trial.fbx,parts-study-preview.png,source-inspection.json,parts-study-report.json,roundtrip-validation.json. 사용자실험용이며Unity Assets/메인씬/원본프리팹에는적용안함.
- 제한:96islands는96개게임부품을의미하지않음. 공간규칙분류는시험초기값,미세부속품소속은수작업검토필요. 문/후드/지붕/실내는아직연결된Body_Remainder라 별도경계분리·차체빈껍데기구성미완료. 전체23공정/차량game integration완료로표시하지않음.
- 다음:사용자우선작업판단에따라문·후드경계선분리/내부형상검토/실제스케일·피벗/Unity별도검증. 원본메쉬손수보완은Blender복사본에서,자동생성원본·기존메인차량은보존.

- 2026-11-11 후속: 작업 폴더를 저장소로 이동하고 다시 열었다. 본 시험은 Unity 부품 목록 대조 전 결과였다. 사용자 수정 요구와 Unity 조회 결과는 [후속 이슈](02-unity-reference-full-split.md)에 기록했으며 실제 추가 모델링은 보류한다.
