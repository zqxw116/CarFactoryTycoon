# 창고 지게차 4대·차량 납품 1대와 안전 경로 명세·구현 계획

ID: factory-systems/24
Category: enhancement
Status: ready-for-agent
State: open
Progress: 주경로 스플라인 재사용·선택 경로 sweep·정지 후 재개 적용 · Edit 어셈블리 및 경로 smoke 확인 · 실주행 미검증

> 실행 담당: root가 배정한 navigation/fleet 에이전트. 구현 계획은 superpowers:executing-plans 또는 subagent-driven-development의 작업별 검증 절차로 실행한다. Unity 및 C# 편집 lease를 지키며 사용자 추가 승인 질문으로 기존 승인을 반복하지 않는다.

## 2026-11-18 주경로 재사용 적용

기존 일방통행 노드와 문·랙·납품 접점은 유지했다. 주경로는 기존 직선·원호 스플라인을 링크·회전반경·전후진별로 공유하며 시작과 도착 포즈가 변경되면 다시 만든다. 후보 경로를 먼저 선택한 뒤 그 경로에서만 화물 포함 물리 sweep과 작업구역 소유권을 검사한다. 막힌 후보가 있으면 다른 후보를 검토하고, 주행 중 새 장애물을 만나면 현재 경로와 예약을 유지하며 정지했다가 안전해지면 재개한다. 각 이동 전에 작업구역 소유권을 다시 검사한다. 기존 정밀 도킹과 4+1 작업 배정·재고·정산 흐름은 유지했다.

Unity Edit에서 새 어셈블리를 확인했다. 물리 오브젝트 없는 경로 smoke check에서 첫 후보 거절 뒤 허용 링크 2개로 연결했고, 관련 없는 링크는 sweep하지 않았다. 이번 수정 후 실제 fleet의 동시 작업·정지/재개·하역 및 성능은 미검증이다. Graphify 갱신은 uv trampoline canonicalize 오류로 실패했다.


## 2026-11-18 현재 작업·다음 방식 검토

[경로 계산·지연 설명](../../../임시/FORKLIFT_PATH_PIPELINE_REVIEW_2026-11-18.md)을 작성했다. 현재 source는 A*+full sweep이며 broadphase 부분 최적화만 적용됐다. 동일1300비교 차이0/false negative0, micro30.95→3.57ms/검출200동일. ON150frames13.30/18.35/33.08ms(median/p95/max) 표본 밖529ms query가 남아 전체 hitch 해결은 미완료다.

사용자 최신 방향에 따라 global2~4ms/frame incremental scheduler 구현은 취소·프로젝트 미적용이다. 저작한 일방통행 Bezier 주경로/짧은 도킹 곡선/화물 포함 전방 검사/교차로 예약/우선 대기를 후속 프로토타입 권장안으로 검토한다. 필요 시 국소 우회 뒤 주경로 복귀, 넓은 구역 local NavMesh 선택지는 후속 비교이며 NavMesh 구현 승인이 아니다. 자체 조향·실제 안전 여유를 유지한다. geometry 보완과 물총 판정/입자/Gizmo는 병행 진행하고 검증 결과를 따로 기록한다.

**Goal:** NavMesh 없이 후륜 조향·차체/화물 점유 크기와 양보를 고려해, 랙·기둥·컨베이어를 통과하지 않는 창고 입출고·차량 인계 흐름을 만든다.

**Architecture:** A* 통로 탐색, heading/gear를 지키는 후륜 경로, 차체·포크·화물 swept 검증, 통로 예약을 분리한다. 별도 시험에서 성립한 뒤 메인 fleet·문·랙·외부 야드에 연결한다. 엄격한 X 우선/Z 후순서는 요구가 아니다.

**Tech Stack:** Unity 6000.3, C#, 기존 지게차 리그와 공장 제어. 이번 지게차 경로는 NavMesh를 사용하지 않는다.

**Spec:** 이 문서의 승인 범위. 이전 목적 정정과 시험 이력은 [23번](issues/23-axis-route-and-clearance-navigation.md).

## 승인된 역할과 공간

| 역할 | 수량 | 동작 |
| --- | --- | --- |
| 창고 입고 | 2 | 북측 Dock_Shutter.002에서 입고 상자를 받아 랙 1~3층의 운반 가능한 빈 슬롯을 무작위로 선택·예약한 뒤 채운다. |
| 창고 출고 | 2 | 랙에서 예약한 상자를 집어 북측 Dock_Shutter.003을 통해 외부로 내보낸다. |
| 중간 차량 납품 | 1 | 빈 지게차가 북측 새 문으로 들어와 중간 완성 차량을 싣고 같은 문 밖에서 인계한다. |

새 세 번째 문은 Design_Sign.007 아래 북측 x=70.5, z=52.4 위치로 사용자가 확인했다. .002 입고 / .003 상자 출고 / 왼쪽 새 문 차량 납품으로 구분한다. 문 폭·높이·바닥 y는 실제 모델·화물 여유를 측정해 맞춘다. 북쪽 이동을 막지 않으며 ExteriorYard를 창고 문 쪽으로 확장해 출입·회전·양보 공간과 연속 운행 노면을 제공한다.

슬롯은 rack/층(1~3)/slot별로 관리한다. 선택은 빈 슬롯 중 실제 접근 가능한 후보에 한정하고 이동 전에 예약한다. 두 입고자가 같은 슬롯을 차지하지 않게 하며 취소 시 예약을 해제한다. 출고도 상자를 먼저 예약해 중복 집기를 막는다. 하역/인수 완료 후에만 점유·재고를 확정한다.

## 랙 재배치 추가 승인

기존 랙 배치를 고정하는 제약을 해제했다. 사용자 요청 패턴은 `랙 → 지게차 이동 가능한 공간 → 랙 → 랙 → 지게차 이동 가능한 공간 → 랙`이다. 작업 배치는 외곽 단일 랙 / 통로 / 중앙 등을 맞댄 랙 2열 / 통로 / 외곽 단일 랙으로 정리한다. 적재 화물까지 포함한 footprint와 회전 sweep이 통과할 공간을 확보하도록 랙을 재배치한다. 통로를 확보하더라도 랙·기둥·컨베이어의 고체 충돌 조건은 유지한다.

Tile_WarehouseProps_023 같은 불필요한 오브젝트는 씬에서 제거할 수 있다. 022/023처럼 합쳐진 메시 때문에 필요한 부품만 배치하기 어렵다면 Blender 원본을 사용하거나 메시를 분리해 필요한 조립 부품만 씬에 배치할 수 있다. 원본 FBX·Blender·소스 에셋은 보존하며 씬의 배치/파생본 변경과 구분한다.

## 공통 보존 조건

- 빈차·상자 적재·차량 적재의 차체/포크/화물 점유 영역을 모두 검사한다. 랙·기둥·컨베이어는 경로와 swept 검사에서 고체 장애물로 유지한다.
- 마주 오는 지게차는 폭이 충분하면 각자 진행 방향 기준 우측으로 교행한다. 기존 후륜 조향과 차체/화물 swept clearance를 유지하고, 폭이 부족하면 bay에서 양보한다. 예약·양보·재계획으로 처리하며 불가능/막힘을 도착으로 반환하거나 장애물 통과·대각 fallback·순간 yaw 변경으로 해결하지 않는다.
- 문이 충분히 열린 뒤 통과하고 전체 차체·화물이 빠질 때까지 열린 상태를 유지한다. 도킹 최종 방향, 직선 집기·이탈, 전후진과 회전반경을 지킨다.
- 경제/credit 콜백은 기존 차량 인계와 승인된 보급 완료에 정확히 한 번 연결한다. 취소·비활성화·풀 재사용·life 변경에서도 중복 정산/상자/예약이 생기지 않아야 한다.
- 원본 모델·IK·사용자 포즈/그립/재고 배치·기존 dirty를 보존한다. Assets/Scenes/CarFactory_DirtySnapshot_20261116.unity는 saveAsCopy로 남긴 dirty 원본 백업이며 덮어쓰지 않는다.
- hierarchy 오브젝트 이름은 영어, UI 한국어는 유지한다. 파일·namespace·원본 FBX/bone/animation 경로를 일괄 치환하지 않는다. 실제 상속 노드까지 sole Unity writer가 traverse하고 scene instance 이름 override의 binding 안전성을 확인한다.
- C#/씬 적용은 담당 lease 종료 후 진행한다. 준비 중인 패치와 프로젝트 적용·검증 완료를 구분한다. 빌드·커밋·푸시·Notion은 이번 범위에 없다.

## Review Focus

적재 상태 전환 때 넓어지는 화물 모서리, 좁은 통로의 두 대 교행, 동시에 고른 같은 랙 슬롯, 셔터 통과 중 취소/재시작, 계층 이름 변경 뒤 기존 편집 marker·애니메이션 참조를 각 단계에서 확인한다.

## 단계 계획

### 1. 별도 경로 시험 → 메인 연결 전 수락

담당 파일: Assets/@Scripts/Comm/FirstProduction/의 ForkliftLaneSearch.cs(A*), ForkliftLaneReservations.cs(통로 예약 큐), ForkliftRoadPlanner.cs(heading/gear와 구간 후보), ForkliftLaneNetwork.cs(pose/link/gate), ForkliftFootprint.cs(차체·포크·화물 3D 박스/sweep). 기존 후륜 math·지게차 시험 컨트롤러를 사용한다.

- [ ] 상자·기둥·랙/컨베이어 상당 장애물을 둔 별도 시험 구역에서 빈차, V7 차량 적재, 두 대 교행 표본을 만든다.
- [ ] 경로 없음/우회, 화물 모서리와 회전 중 sweep, 후진/최종 heading, 충분한 폭의 우측 교행·폭 부족 시 bay 양보 후 진행·예약 해제를 확인한다. 랙·기둥·컨베이어 관통 0이어야 한다.
- [ ] 실제 Unity pose·물리 표본과 새 오류/blocked 상태를 기록해 root가 수락한 뒤 메인 연결로 넘어간다. 그래프/예약 단위 PASS만으로 이 단계를 끝내지 않는다.

독립 실제 Unity Edit 물리 표본에서 빈차와 실제 V7 적재차가 기둥을 우회해 Arrived, 좁은 통로 두 대 양보와 넓은 통로 우측 교행도 두 대 모두 Arrived·overlap 0을 확인했고 root가 메인 연결 단계를 수락했다. 증거: C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/forklift_drive_prep/navigation_isolated_wide.txt. 전체 메인 물류·모든 장애물 경계 검증과 구분한다.

### 2. 메인 4+1 fleet·랙·3문·북측 야드 연결

주 연결 파일: FactoryLiftRig.cs, FactoryForkliftTransport.cs, FactoryReceivingYard.cs, FactoryDispatchShutter.cs, FactoryExpansion.cs 및 메인 Car_Factory 3. 실제 신규 코드 분할은 담당자가 이 연결 범위 안에서 정한다.

- [ ] 검증된 경로/예약 경계를 기존 Drive·도킹·입출고 상태에 연결한다. 동일 화물 인스턴스와 문/경제 콜백 소유권을 보존한다.
- [ ] 입고 2·출고 2·차량 납품 1 인스턴스, 랙 1~3층 슬롯 선택/예약/점유·취소·중복 집기 방지를 연결한다.
- [ ] .002/.003/Design_Sign.007 아래 새 문과 북측 ExteriorYard를 실제 치수로 연결한다. 새 wall aperture만 열고 랙·기둥·컨베이어 충돌은 유지한다.
- [ ] 영어명 사본/담당 치환 목록을 lease 종료 후 반영한다. 편집 root/group/Marker는 영어 이름 우선 조회 후 기존 한글 이름 fallback으로 같은 객체를 찾아 이름만 migration한다. 기존 메인·편집 씬을 재생성하지 않고 ID·포즈·직렬화 참조를 대조한다. live 전체 traverse로 남은 한글 이름을 확인한다.

### 3. 짧은 통합 QA와 복원

- [ ] 입고 2대의 서로 다른 슬롯 예약·1~3층 하역, 출고 2대의 상자 인수·.003 외부 운반, 차량 지게차의 새 문 진입·동일 문 외부 인계와 복귀를 대표 표본으로 확인한다.
- [ ] 좁은 구간 교행, 갑작스런 상자/상대차, 문 점유 중 취소·비활성화·재시작을 확인한다. 출고/인계·credit 증감은 작업당 1회, 화물/예약 유실·중복 0이어야 한다.
- [ ] 짧은 배속 표본에서 프레임 이동/sweep 세분화와 정지/후진을 확인하고 일반/QA 저장 원문·임시 플래그·배속·원래 dirty 및 씬 상태를 복원한다. 실제 입력·전체 물류·경계 전수 검증의 미실시 범위는 따로 남긴다.

## 이름 변경 적용 상태

workspace english_hierarchy_prep_20261116/의 16개 소스를 프로젝트에 적용했다. application_result.json 기준 before/after SHA 불일치 0·도메인 리로드 확인·컴파일/콘솔 오류 0, 기존 Car_Factory 3 dirty=true 유지·씬 저장/닫기 없음이다. 영어 이름 우선/기존 한글 이름 legacy fallback은 같은 객체를 migration해 ID·pose를 보존한다. 이 적용 작업에서 공유 물류 5파일이나 scene marker migration은 실행하지 않았다. 후속 실제 live 전체 hierarchy traverse에서 한글 이름 0을 확인했다. 이 결과는 현재 열린 메인 계층의 검증이며 모든 별도 편집 씬을 재생성하거나 원본 FBX 이름을 변경한 것은 아니다.



## 2026-11-17 현행 동시 통합 상태

[24번 명세·계획](24-warehouse-fleet-and-navigation.md)은 open이다. 현행은 전역 FIFO/창고 전체 직렬 점유를 제거한 동시 resource 예약이다. S_A(lower)/S_B(upper)의 E/W lane·dock bundle, 별도 VehicleP와 W/E yard·문·hub/spine T를 원자 set으로 예약하며 좁은 충돌 구간만 대기한다. home에서 가능한 대체 작업을 고르고 ingress T 이탈 시 T 해제/S 유지, egress 우선 grant→실제 S 이탈 해제→검증된 home 정지 뒤 T 해제를 지킨다. 실제 Drive만 guard하고 사전 ticket reachability는 geometric이며 full physics/peer/cargo 검사는 유지한다. 이전 직렬5대 QA는 과거 회귀 baseline이고 사용자 요구 완료의 근거가 아니다.

최종 fresh5x 동일 run frame1633: monitor1414/no gaps/twoBody 동시이동327frames, 입고1 home→(85,47) cargo 운반→실제 deposit 재고11→12/cargo=false와 출고1 B pickup 재고12→11→external home(110,76) cargo off를 확인했다. 대표 동시 이동·입출고 실작업 진전 PASS다. 별도 oriented run은 twoBody146frames, wait mask291→frame704 grant→실제 이동, B 외부 cargo off, A 접근 실패 뒤 home(110,88) safe retreat/release→다른 작업 진전을 확인했다. 서로 다른 run 수치를 합산하지 않는다.

east lower bypass/clear retreat와 보수 팽창 oriented resource sweep(.04/.01)을 적용했고 최종 Unity compile0이다. 차량 초기 home 배치 뒤 CompleteLineTrip의 home+stationary 검사로 SafeParked를 설정하며 physics 예외는 없다. 최종 표본 VehicleDelivery home SafeParked=true다. 과거 prepared A의 실제 pickup→북문→외부 bay(45,90)/cargo=null/dispatch busy=false/car inactive/contract settled/accepted 이벤트1회는 별도 회귀 증거이며 cash delta/FinishCallback 직접횟수는 미측정이다.

일부 도달 불가 접근은 안전 복귀·해제 후 재시도하며 전48슬롯/층·취소 경계 전수, 전체26공정, 장시간 stress, demo 별도씬 실제 주행은 미검증이다. 원본 모델·사용자 편집값·48slots/96solid rails·3층 lift/지지·영어 hierarchy를 보존한다. 명시 compactbox+actualfit R1.8/차량·미상 R3.2다. 마우스 없이 짧은5x 검증 범위이며 전체 물류 무정지 보장은 아니다.

QA키 CarFactoryTycoon.FactoryGrowth.v1.QA만 사용자 승인으로 변경·복원하고 main 실제 진행에는 쓰지 않는다. 원본 snapshot/QA 전후 raw·씬 backup은 workspace 및 기존 경로에 보존했다. 최종 cleanup 확인: 승인 QA키 SHA9336B0A248F5AA821DE50C6785DF36A0630304B86057AF72A2EA275A16B952A4 복원, main noWrite/SHA F676587C0E3A15B9FF530C54543D03B87F37115E90465AB1F5272404FFD4262D 원본 동일. Edit/clean/temp=false/timeScale1/console errors0/monitor removed다. fleet의 최종 Graphify update1회는 uv trampoline canonicalize 오류로 실패했다. Graphify는 fleet 최종 갱신 담당이며 기존 uv trampoline canonicalize 오류, git status not-worktree 오류가 있다. 빌드·커밋·푸시·Notion 없음.
