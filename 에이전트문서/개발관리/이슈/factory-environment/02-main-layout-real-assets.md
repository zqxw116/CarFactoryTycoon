# 메인 공장 실측·실제 부품·RobotKyle 보완 v02

- ID: factory-environment/02
- Category: art
- Status: ready-for-agent
- State: closed
- Resolution: completed-blender-v02-visual-study
- 사용자 요구: 메인 공장이 더 넓으므로 장식을 다양화한다. 임의 차량 부품 금지, 실제 분해 부품 사용. 단순 로봇 대신 Unity 작업자 로봇 사용 또는 품질 보완.
- 승인 범위: 기존 Blender 제작 지시의 수정. Unity 도입 승인은 아직 없다.
- 실측: Unity MCP 현재 Car_Factory 3 바닥70x65m, 중심(57,-0.41,12.5). 210m는 라인 이동 경로 길이로 건물 길이와 다르다. 26개 StationController와 기존 곡선 컨베이어/중심점301개를 읽었다. Unity sceneDirty=false.
- 실제 원본: 메인 재고의 26개 부품 유형 메시·UV·재질, RobotKyle 스킨의 현재 자세를 베이크한 정적 복사본, 로봇팔 원본10메시/현장260인스턴스. Unity 자산을 수정하지 않고 ArtSource로 스냅샷만 추출했다.
- 결정: 임의 문/유리/타이어/엔진 및 단순 블록 로봇은 새 작업씬에서 사용하지 않는다. 메인 공장70x65m와 실제 지그재그 라인 배치로 새 Blender 작업씬을 제작한다. 별도 파일로 v01을 보존한다.
- 다양화: 부품 물류·고층 랙·문/유리/시트/후드/트렁크/대시보드/바퀴 보관·정비 작업대/호이스트·램프 검사·포장·입고 도크·유틸리티 설비로 구역을 나눈다. 일반 선반/받침대/상자는 환경 장식이며 차량 부품 형상을 임의로 만들지 않는다.

## 순서

- [x] 메인씬 읽기 및 원본 스냅샷 (씬/자산 미변경).
- [x] 실제 바닥·라인·공정 로봇팔 배치에 맞춰 Blender v02 제작.
- [x] 26종 실제 부품·RobotKyle와 추가 환경 장식 배치.
- [x] 실제 렌더 확인·수정, 저장 파일 재오픈·형상/UV/재질 참조 검증.
- [x] HANDOFF·DEV_HISTORY_LOG 갱신. Unity 도입은 보류.

## 제한

작업자 복사본은 환경 시안용 정적 현재 자세이며 Blender로 게임 AI/애니메이션을 옮기는 작업이 아니다. 차량 부품은 현재 메인에서 사용하는 기존 Car_Factory 자산의 실제 분해 부품을 사용한다. Tripo 차량 추가 분리 보류 이슈를 임의로 진행하지 않는다. Blender v02는 실제 부품/로봇으로 환경을 검토하는 초안이며 게임 내 성능·충돌·정확한 상호작용 검증은 Unity 도입 승인 후 별도다.

## 완료 결과·사용법 (2026-11-12)

- 파일: ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-12_v02/Factory_MainLayout_v02.blend. 활성 작업씬 Factory_MainLayout_v02. v01 파일은 보존했고 Unity 도입은 하지 않았다.
- 실제 바닥70×65m와 지그재그 컨베이어 메시/301중심샘플, 실제 로봇팔26개(10메시씩260인스턴스)를 반영했다. 210m는 라인 경로 길이이며 건물 길이가 아니다.
- 현재 메인 PartStack에서 사용하는 기존 Car_Factory 부품26종의 메시·UV·재질로 받침대와 랙을 배치했다. 도어·유리·후드·트렁크·시트·대시보드·바퀴·램프·엔진 등이다. 임의 차량 부품은 새 작업씬에 없다. Tripo 추가 분리가 완료됐다는 의미는 아니다.
- 메인 RobotKyle를 현재 자세의 정적 복사본으로9개 배치했다. 원본 스킨/리그/애니메이션·Unity 설정은 수정하지 않았다. 로봇팔도 실제 원본이다. 완성 차량은 기존 Tripo 참고 복사본이며 새로운 부품을 대신하는 소품이 아니다.
- 물류 고층랙/전용 부품보관/정비 벤치·호이스트/검사·포장/출고/입고 셔터/제어반/유틸리티로 다양화했다. 16컬렉션/2,138오브젝트, 식물 없음.
- 실제 렌더에서 덕트 속 카메라(검은 화면), 전경 조명 가림, 작업자와 제어반 간격을 수정하고4장을 재출력했다. 최종 부품/RobotKyle 근접 뷰 확인 완료.
- 검증: 부품26종 원본 정점·면수/UV존재/실제배치 검사 PASS, 최대좌표차5.94e-8m 이하. 빈메시0. 별도 Blender 재오픈 PASS(작업씬/2,138오브젝트/카메라). 최종 PNG4장 유효 헤더·해상도 확인. Unity 마지막 Car_Factory 3 edit/dirty=false.
- 산출물: Overview/ActualParts/RobotKyle/Production PNG, unity-source-snapshot.json, build_main_factory.py/finish_main_factory.py/review_main_factory.py, v02-report.json.
- 보기: 활성씬 Factory_MainLayout_v02, V02_Camera_Overview가 기본이다. 실내는 해당 씬의03_Roof_Panels_Toggle 컬렉션 표시 후 V02_Camera_ActualParts/RobotKyle/Production 선택. 파일의 다른 비교씬은 이전 초안이다. 완성 파일을 볼 때 제작 스크립트를 다시 실행하지 않는다.
- 제한: 외형 초안. 작업자 애니메이션/AI·자동물류·차량 동작·충돌·Unity성능 검증은 별도다. 실제 부품은 현재 메인 기존 차량 모델이며 향후 Tripo 분해 완료품은 별도 교체 판단. Unity 도입 승인 보류 유지. 유료 생성/다운로드/Unity자산·씬 수정/커밋/푸시/Notion게시 없음.
