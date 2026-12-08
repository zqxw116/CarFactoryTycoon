# 창고 구조 감사 및 파생 에셋 초안 — 2026-11-18

이 문서는 오프라인 파생 제작 감사와 이후 Unity 적용 범위를 구분한 검토 기록이다. 최신 적용 상태는 아래 갱신 절을 따른다. 원본 v29 `.blend`/FBX와 기존 씬·프리팹을 수정하지 않았다. 오프라인 단계의 Unity 지형 데이터 조회는 당시 표본이며 최종 저장 상태는 갱신 절과 HANDOFF를 따른다. 저장 경로는 `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/warehouse_structure_audit_20261118/`이다.

| 대상 | 확인된 실제 구성·원인 | 파생 초안 및 안전한 적용 경계 | 상태 |
|---|---|---|---|
| `Dock_Shutter.003`, `ReceivingShutterLeaf`, `Tile_WarehouseProps_095` | 세계 x93 문이다. shutter/leaf는 `FactoryReceivingYard`에서 함께 상하 4.5m 움직이지만 095 장식은 원본에서 분리돼 있다. leaf의 collider는 `WarehouseDoorGate`가 직접 참조한다. | 같은 도어 root의 moving child로 묶고 leaf collider/기존 두 참조를 보존하는 Unity authoring 필요. renderer 중복과 원본 복원 확인. closed/open 오프라인 이미지 `DoorAssembly_closed.png`, `DoorAssembly_open.png`. | mesh 절단 초안만 준비; 작동 prefab 미구현·Unity 미검증 |
| `Tile_WarehouseProps_090` | world x85 입고문 슬랫과 world x57 남측 dispatch 복제본이 별도로 존재. `FactoryDispatchShutter.Install`도 이 mesh를 사용한다. | x93 슬랫과 합치지 않고 x85와 dispatch를 각각 독립 유지. runtime 복사본 참조 보존. | 조사 완료; 기능별 root 미적용 |
| `Tile_Walls_056`, `068` | x93 개구 내부를 관통하는 세로 strip 각각 6개가 있다. 두 타일은 개구 밖 벽도 함께 포함한다. | opening world x90.05..95.95/y−0.42..4.15/z52.2..52.9로 파생 메시만 절단. `WarehouseDoor_WallCut_Draft.blend/.fbx`, `wallcut_manifest.json`; 원본과 컷아웃 백업 유지. 기존 ReceivingWall 분할 collider는 손대지 않는다. | Blender FBX roundtrip 4 meshes·UV/재질 확인; Unity import·열림/충돌 확인 필요 |
| `Tile_Walls_015/016/017/018` | 원본은 두 창의 유리·틀과 다른 창 기둥이 혼재. 프레임은 유리보다 돌출. | 각 창을 2×2 네 면의 별도 root 아래 glass+frame으로 만들고 두께 0.12→0.04m, 전면 틈 5mm. 018의 나머지 기둥 둘은 `Remaining_018`로 보존. `WarehouseWindows_FourPane_Draft.blend/.fbx`, `Windows_FourPane_Draft.png`. | Blender 정면 검토; FBX에는 mesh만 포함되어 Unity root 생성·축/반대면/material 검증 필요 |
| rack03 `Beam_001.001`, `Beam_002.001`, `Pillar.001` | 세 렌더러는 `WarehouseRack_03 detail levels` 아래 있고 각각 collider child가 있으며 LODGroup에 속한다. | `WarehouseRack03_Structure_Draft.blend/.fbx`: 시각 메시만 결합, 1,428 triangles, 현 rack03 위치 Δ(−6.7,0,−2.35) 선반영. 원본 GO와 collider, 팔레트별 renderer/슬롯, LOD1을 유지하고 LOD0 참조만 치환. | Blender roundtrip 3개 face material group 확인; 수정 FBX의 Unity submesh 3/bounds/LOD 확인 필요 |
| `Tile_WarehouseProps_099` | 임의 쓰레기가 아닌 랙 위치 표찰 28개. 원래 rack02 16개와 rack04 12개가 한 mesh에 들어 있다. | `WarehouseRackLabels_Draft.blend/.fbx`; 기존 RackLayout과 같은 Rack02 Δ(0,0,−12.5), Rack04 Δ(−6.7,0,+0.65)를 선반영. 원본 099 renderer만 대체하고 원위치 복구 가능하게 보존한다. | 3,024 triangles 보존; Unity 위치·부모 검증 필요 |
| `Warehouse_Box_09` 등 | `WarehouseFleetBootstrap`이 `Resources/FactoryWarehouse/WarehouseCardboard.prefab`을 48+8회 instantiate하여 이름을 부여한 runtime pool. prefab은 root MeshFilter/Renderer/BoxCollider 각 1개. | 기존 prefab 재사용을 유지하고 별도 상자 재생성이나 공유 asset 덮어쓰기 금지. | 소스·prefab 확인; 실제 개별 instance identity/stock 검증은 기존 담당 QA 범위 |
| `Tile_CeilingServices_105` | 연결 성분 4개: diffuser 1개와 서로 다른 z0.5/4.5/8.5의 duct clamp 3개. | `WarehouseCeilingPieces_Draft.blend/.fbx`: 형상 변경 없이 위치별 4 assembly로 분리. 원본 renderer 보존 후 해당 설비 root에 연결. | Blender 위치/triangle 확인; Unity axis/material/parent 검증 필요 |
| `Vent_Band.015` | Play 표본 world (95.7,7.69,32.5); 105의 세 clamp와는 멀리 떨어짐. 부근 조사에서 별도 roof truss만 확인. | 먼 105와 합치지 않음. 실제 같은 duct 본체와 연결 관계가 확인된 뒤 해당 설비 root만 그룹화. | 실제 부모/연결 대상 미확정, 자동 이동 금지 |
| `Tile_Walls_051` | 051/052는 x96.7425..96.7775, 높이 −0.31..13.49의 24 strip, 간격 0.5m로 연속. 050은 6 strip과 큰 중간 공백이라 별도 패턴. | `Exterior_Walls_049_053.png`, `exterior_neighbours.json` 참고. 뒤쪽 base wall/현장 시점 결합 전 임의 메움이나 제거 금지. | 원본 FBX geometry 비교 완료; actual base wall 시각 확인 보류 |

## 공통 검증과 롤백

- 각 FBX는 Blender roundtrip으로 객체 수를 확인했다(`wallcut_roundtrip.json`, `all_assets_roundtrip.json`). Unity importer의 축·material submesh와 현 scene world bounds는 별도로 확인해야 한다. v29 manifest 원본 기준 변환은 `U=(Bx+57, Bz−0.41, By+12.5)`이나 draft FBX wrapper의 실제 Unity 변환을 가정하지 않는다.
- 원본 renderer `enabled`, 각 original mesh/material, 부모·local/world transform 및 LOD 배열을 먼저 기록한다. 실제 정합을 확인한 파생 렌더러만 생성 후 원본 renderer를 끈다. 원본 GameObject·메시·충돌체·슬롯 참조는 보존하며 rollback은 파생 제거 후 기록한 상태 복원이다.
- 열린 `.003` leaf/슬랫 동기화, leaf collider 및 door의 4.5m 개방·안전 통과, Rack03 LOD/충돌 및 prefab box pickup/deposit는 실제 Unity에서 검증해야 한다. Blender 고정 렌더는 runtime 승인을 뜻하지 않는다.
- Graphify query는 `uv trampoline failed to canonicalize script path`로 실패해 제한된 원본 경로 조회로 대체했다. 이 초안에서 프로젝트 소스/씬은 쓰지 않았다.

## 2026-11-18 Unity 적용·실제 확인 갱신

아래 표의 미적용 표기는 파생 제작 담당의 오프라인 작업 당시 범위다. 이 절은 이후 sole Unity writer fleet의 실제 적용 결과이며, 두 범위를 혼동하지 않는다.

- .003/095 moving child coupling·벽 개구 파생 cut·두 창 four-pane·099 rack02/04 표찰을 적용했다. 원본 renderer/asset·기존 참조와 충돌 경계를 보존한다.
- rack03 v2는3submesh/3materials/1428tri, bounds 동일을 확인했다. LOD0 renderer21→19, 기존3renderer disable/기존3collider child 보존이다.
- Ceiling1054parts를 적용했고 clamp3개는 가장 가까운 Ventilation_Trunk.003 부모로 연결했다. Vent_Band.015의 먼 clamp 임의 결합과 별개다.
- 실제 Play FactoryReceivingYard.Update의 개방량4.5에서 .003 y1.89→6.39/095 slats−.21→4.29/inset1.99→6.49가 동일하게 이동했다. 열린 카메라에서 외부가 보이고 dark plate 없음. 증거: Assets/Screenshots/warehouse_door_runtime_open_20261118.png. 모든 문·모든 충돌 경계 전수를 뜻하지 않는다.
- 실제 물총1회 Spray는5440cells/contact=true/clean changed217=debug eligible217 동일을 확인했다. 판정·SO튜닝 변경 없이 actual cached local cells만 정확표시하며 particle initial guide는 별도다. 사용자는 Play/Scene Gizmos에서 runtime vehicle을 선택해 실제cells를, Player loop를 선택해 particle guide를 확인한다. 최종 cleanup: Play 종료/Edit·씬 저장완료 clean/timeScale1/console errors0/temp=false, 임시 카메라 제거. QA pref만 pre-run 원문으로 복원했고 main+QA 전후 비교 true다. 적용 전 backup Assets/Scenes/CarFactory_PreStructure_20261118.unity를 보존했다. 최종 Graphify 갱신은 fleet 담당이며 결과는 별도다. 이 감사는 Bezier 경로 또는 NavMesh 구현 완료를 주장하지 않는다.
