# 저장된 씬의 전체 root 분류 및 관리 계획 — 2026-11-18

저장된 `C:\Users\sky\Desktop\GitClone\CarFactoryTycoon\CarFactoryTycoon\Assets\Car_Factory\DemoScene\Car_Factory 3.unity`의 명시 root 33개만 기준이다. 열린 씬의 미저장 변경·Prefab 내부 stripped 객체 및 Play 생성 객체는 여기에 포함되지 않으며 live 확인이 필요하다.

## 공장 장식·환경

- Factory Interior v29
- Decor
- Directional Light
- Vehicle Environment Reflection
- Vehicle Rendering Tone

## 신규 환경 파생 root

- WarehouseWindows_FourPane_Draft_Scene
- WarehouseRackLabels_Draft_Scene
- CeilingServices_105_Derived
- WarehouseDoor_WallCut_Draft_Scene

## 생산·물류·운영

- ProductionProgression
- MainSpline
- Object
- Navigation
- KenneyConveyor
- FrameSupplyTunnel
- DepartureStation
- FuelStation
- PrototypePartStacks
- PrototypeSafety
- SupplyManager
- CarSpawner
- InitManager
- GameObjectGroup

## 플레이어·시점·UI

- FactoryPlayer
- SupplyWorker_01
- Cardboard_A
- WorkerGaugeCanvas
- Main Camera
- CameraController
- InputManager

## 비활성 이전 자산

- RetiredFuelVisuals
- RetiredProcessInventory
- RetiredWorkerVisuals


## 경계 및 변경안

- 파생 환경 root 네 개는 제안된 FactoryEnvironment 하위 기능 그룹으로 이동한다. Rack02/04 labels는 이미 실제 각 rack의 자식이므로 빈 원본 wrapper만 따로 관리한다.
- 네 `WarehouseRack_0X detail levels`는 원래 `Blender environment` 자식이다. 이름·LODGroup·팔레트/콜라이더·serialized 참조를 유지한 채 Warehouse/Racks로 옮기는 초안이 있다.
- `Factory Interior v29/Blender environment/Factory_V29_WarehouseProps` 및 `Factory Interior v29/Facility collision`은 코드가 정확한 경로를 조회하므로 고정한다. 다른 임포트 모델의 자식 역시 prefab nesting·runtime name 사용 확인 없이 재부모화하거나 이름을 바꾸지 않는다.
- 생산·물류·플레이어·카메라·UI·관리자 root는 장식물이 아니다. 의미 없는 공통 컨테이너로 묶지 않으며 경로/활성/serialized 참조를 보존한다.
- Retired 3개는 현재 비활성인 별도 root다. 삭제나 활성화 없이 보존하며, 이 사실만으로 그 descendants의 런타임 참조 부재를 단정하지 않는다.
- `Cardboard_A`는 원본 오브젝트이고 Warehouse_Box_*는 runtime prefab pool일 수 있으므로 같은 것으로 병합/삭제하지 않는다.
- 도어 sheet/leaf/slats와 씬 파생 wall root는 실제로 서로 다른 구조에 남아 있다. 파생 root 이동만으로 통합 문 prefab이 완성됐다고 말할 수 없다.
- Editor 초안은 DryRun과 Play 금지·Undo·원래 부모/TRS/world matrix/renderer/collider/LOD 검증을 포함한다. 실제 열린 씬의 dirty 및 실시간 참조, Prefab reparent 가능성, 초기화와 롤백은 Unity 실측 전 미검증이다.

**최신 적용 상태:** 승인된8 hierarchy 이동(파생4+랙4)을 적용·씬 저장했다. WarehouseRackLayout 존재/4racks·각LOD2/한글명0이며 protected legacy Find 경로는 유지했다. backup Assets/Scenes/CarFactory_PreHierarchy_20261118.unity와 whole_scene_hierarchy_audit_20261118/hierarchy_rollback_20261118_110246_381.json을 보존했다. 전체prefab merge가 완료된 것은 아니다. 오프라인 표와 초안의 미검증 표기는 당시 제작단계의 범위다. 기존 아트 재설치 도구는 독자적으로 Blender environment를 다시 구성하므로, 재설치 후 계층이 유지되는지는 별도 통합·검증이 필요하다.

## 정상 Play와 수동 재설치 구분

`FactoryInteriorArtSetup.Apply`는 Editor 전용 명시 메뉴/API이며 코드 검색상 정상 Play의 자동 호출이 없다. 정상 Play의 `FirstProductionLoop`→`FactoryForkliftTransport.Install`→`WarehouseFleetBootstrap.Install`→`WarehouseRackLayout.Install`은 이미 존재하는 `WarehouseRackLayout`을 그대로 반환한다. 저장된 씬에 해당 component가 존재한다. 따라서 보통 Play가 art 전체를 재생성한다는 근거는 없지만, 실제 열린 씬·Play 초기화 확인은 별도로 필요하다.

Editor 메뉴의 수동 art 재설치는 기존 `Factory Interior v29` root를 Undo로 제거하고 다시 만들므로 새 기능별 그룹과 파생물을 잃거나 불일치시킬 수 있다. 재설치 전에 백업·의존성 확인이 필요하고 이 위험은 조직 초안이 해결하지 않는다.
