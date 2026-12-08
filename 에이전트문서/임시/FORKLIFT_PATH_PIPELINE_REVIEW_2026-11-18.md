# 지게차 경로는 어떻게 계산하며 왜 멈추거나 끊기는가

2026-11-18 소스 기준 검토 초안. 프로젝트 적용·Unity 조작 없이 읽은 결과다. 부분 최적화 결과와 후속 단순화 검토를 아래 최신 진행 절에 구분했다.

지게차는 목적지까지 직선을 그어 따라가지 않는다. **작업에 필요한 공간을 확보하고, 방향이 있는 길을 찾고, 실제 회전 가능한 곡선을 만든 뒤, 차체·포크·화물이 그 곡선을 따라 움직여도 부딪히지 않는지 검사한다.** 안전을 확인하는 일이 길 찾기 안에 포함돼 있어 후보가 많이 탈락하면 한 프레임의 계산량이 크게 늘어난다.

## 계산 순서

```mermaid
flowchart TD
  A[빈 슬롯 또는 출고 상자 후보] --> B[슬롯 ticket 임시 예약]
  B --> C[사전 도달성 검사: geometry / 실제 장애물·다른 차]
  C -->|불가| D[ticket 취소 / 다음 후보]
  D --> A
  C -->|가능| E[S 작업구역과 필요한 T 통행구역 원자 예약]
  E -->|충돌하는 다른 예약| F[대기 또는 home에서 다른 작업 선택]
  F --> E
  E --> G[실제 Drive 경로 계산: 소유 resource 조건 포함]
  G --> H[방향 graph + 현재/목표 pose connector 생성]
  H --> I[A*가 확장한 link에만 회전곡선 후보 생성]
  I --> J[후보 구간을 나누어 resource·차체·포크·화물 sweep 검사]
  J -->|탈락| I
  J -->|통과| K[구간 경로 확정]
  K --> L[Fixed tick: 통로 예약 후 작은 이동마다 물리·다른 차 재확인]
  L -->|막힘| M[대기 / 조건에 따라 재계산]
  M --> G
  L --> N[접근에서 T 해제 / S 유지해 lift·하역]
  N --> O[퇴장용 T 우선 확보 / 실제 S 이탈 후 S 해제]
  O --> P[안전 home 정지 확인 후 남은 T 해제]
```

사전 도달성 검사는 등록·예약을 바꾸지 않는다. 현재 작업 소유권에 묶이지 않고 후보 슬롯의 물리적 도달 가능성을 묻는다. 반면 실제 Drive의 Plan은 `enforceOperations=true`여서 소유하지 않은 resource를 가로지르는 후보를 거절한다. 도달성 PASS가 즉시 출발 허가를 뜻하지 않는 이유다.

## 길과 회전의 계산

`ForkliftNavigationRuntime.Plan`은 씬에 설정된 방향 node/link에 현재 위치와 목표 위치를 임시 node로 붙인다. 위치만 아니라 최종 방향과 전진/후진을 함께 다룬다. 허용된 anchor·진입 방향·connector 최대거리 때문에 가까워 보여도 아무 길로나 연결하지 않는다. local dock은 긴 우회 원호가 아니라 제한된 직선 후보만 허용한다.

`ForkliftRoadPlanner.Find`의 A*는 목표까지 직선거리를 예상 비용으로 사용한다. node를 확장할 때 그 link의 후륜 회전반경에 맞는 곡선 후보를 `FactoryLiftRouteSolver.Build`로 만든다. 그 곡선이 full sweep을 통과해야 link를 사용할 수 있다. 결과는 **한 query 안에서만** 캐시하므로 같은 query의 중복 검사는 피하지만 다음 query에서는 다시 계산한다. `shortestOnly` link는 첫 곡선이 막히면 긴 대안 loop를 더 검사하지 않는다.

빈차는 R1.8, 소형 상자로 명시되고 실제 cargo가 body 안에 들어가는 경우 R1.8, 차량·미상 적재는 R3.2다. 차체 중심만 비켜 가는 경로로는 화물 모서리나 후륜 회전 때 바깥으로 휘는 포크를 보호할 수 없으므로 실제 크기 검사가 필요하다.

## 안전 검사가 비싸지는 이유

후보 link는 대략0.1m 간격의 구간으로 나뉜다. 각 구간에서 resource sweep과 물리 sweep이 반복된다. 이 안에서 `ForkliftFootprint.ClearMotion`과 `OccupiesMotion`은 회전 시 모서리 이동량까지 고려해 다시 세분화한다. 일반은 최대0.04m, 정밀 dock은0.01m 기준이다. 따라서 '15개 link를 봤다'는 '충돌 검사15번'이라는 뜻이 아니다. 각 link에 여러 곡선, 여러 구간, 여러 resource volume, 여러 footprint 조각이 붙는다.

현재 `OperationSweepAllowed`는 자신이 소유하지 않은 resource volume마다 `OccupiesMotion`을 호출한다. 멀리 떨어진 구역도 정밀검사까지 들어가면 불필요한 반복 비용이 생긴다. **안전검사를 없애는 대신, 절대로 닿을 수 없는 먼 volume을 보수적인 넓은 검사로 먼저 제외하고 가까운 volume은 기존 방향형 정밀검사를 유지하는 것**이 검토 중인 최적화다. 적용·개선 수치는 아직 확정하지 않았다.

실제 주행도 경로를 맹신하지 않는다. follower는 tick 이동량을 최대0.2m로 제한하고 내부에서는 최대0.04m씩 움직인다. 매 이동 전에 물리와 다른 지게차를 확인한다. 경로 계산 이후 다른 차가 들어오면 기다리는 것이 정상이다.

## 멈춤과 프레임 끊김은 서로 다른 문제다

- **공간을 못 얻어 기다림:** 다른 차량이 충돌하는 S/T를 쓰거나 실제 body/cargo가 남아 있다. 독립 구역은 병행하고 겹치는 구역만 기다리는 것이 목표다. egress는 실행 가능한 ingress보다 우선해 안에 있는 차의 출구를 막지 않는다.
- **경로 후보 없음:** 목표 방향·anchor·회전반경·랙 guard·소유하지 않은 구역 때문에 모든 후보가 탈락할 수 있다. 막힘을 도착으로 바꾸지 않고 대기/안전복귀/다른 작업으로 처리한다.
- **과도하게 막는 예약 판정:** 과거 world AABB가 방향형 차체보다 넓어 닿지 않는 인접 구역을 잡았다. 이를 보수 팽창한 oriented sweep으로 보완했다. 반대로 안전판정을 느슨하게 없애면 안 된다.
- **계산 순간의 프레임 끊김:** 같은 메인 스레드에서 긴 query가 끝날 때까지 프레임이 밀린다. no-route는0.5초 뒤 다시 시도하고, 일반 비-traffic 막힘이2초 지속되면 기존 경로를 보존하며 새 경로를 시도한다. 사전 슬롯 후보검사와 실제 Drive에서도 계산이 생겨 여러 차의 재시도 시점이 겹칠 수 있다.

## 현재 측정과 해석

동일 Editor Profiler의 짧은 표본이다. 실행별 표본 수가 다르고 배포 빌드 성능을 뜻하지 않는다.

| 표본 | 프레임 수 | median | p95 | max |
| --- | ---: | ---: | ---: | ---: |
| fleet ON, 1배속 | 120 | 14.30ms | 894.10ms | 982.43ms |
| fleet OFF | 150 | 12.74ms | 14.75ms | 22.75ms |

중앙값 차이보다 ON의 큰 tail이 두드러진다. 별도 query는868ms/평가15links/swept후보47개였다. 이것은 'A* node15개가 복잡하다'보다 **후보마다 수행하는 중첩 안전검사 비용**을 우선 확인해야 한다는 근거다. 단, 전체 CPU 원인을 이 수치 하나로 전부 확정하지는 않는다.

작은 별도 microbench에서 resource13volume×100회=OccupiesMotion1300호출은30.95ms, ClearMotion100호출은4.53ms였다. 서로 호출 수와 업무가 다르므로 'resource가 전체 프레임의 몇 %' 또는 '최적화하면 이 비율로 빨라진다'로 환산하지 않는다.

## 개선 검증에서 확인할 것

먼 volume 사전 제외가 적용되면 동일 입력에서 통과/거절 결과가 바뀌지 않는지 먼저 본다. 그 다음 같은 query의 link/candidate 수, 시간, 호출 수와 fleet ON/OFF의 median/p95/max를 다시 비교한다. 두 대 이상 동시 작업, 좁은 구간 대기 뒤 재개, 실제 입고 deposit·출고 cargo off가 유지돼야 한다. 전역 한 대씩 운행으로 되돌려 성능이 좋아진 결과는 사용자 요구를 충족하지 않는다.

현재 대표 동시 QA는 최종 동일 run의1414관측/no gaps·twoBody327frames·입고 deposit/출고 cargo off, 별도 run의 wait→grant→실제 이동이다. 전48슬롯·전체26공정·장시간 stress·demo 별도씬 검증 완료와 구분한다. 최적화 후 최종 수치는 fleet 결과를 받아 보완한다.

## 소스 위치

모두 `CarFactoryTycoon/Assets/@Scripts/Comm/FirstProduction/` 아래다.

| 파일/위치 | 역할 |
| --- | --- |
| `WarehouseFleet.cs:43,89,91,97,177,375` | ticket 선택, ingress/egress 원자 예약, footprint 이탈 후 해제, 실제 물류 순서 |
| `ForkliftRigNavigation.cs:58,64,131` | 실제 Plan과 읽기전용 query 구분, Drive·재시도 |
| `ForkliftNavigationRuntime.cs:15,118,138` | 방향 graph/connector, 후보 구간별 resource+물리 sweep |
| `ForkliftRoadPlanner.cs:24` | lazy A*·곡선 후보·query내 cache·측정 counter |
| `ForkliftFootprint.cs:180,234` | 실제 차체/포크/화물 motion 세분화·충돌/구역 검사 |
| `ForkliftTrafficCoordinator.cs:79,111` | 충돌하는 resource만 원자 grant, egress 우선, 소유권 sweep |
| `ForkliftNavigationFollower.cs:25` | tick별 통로 예약과 물리·peer 재검사 |

Graphify query를 먼저 실행했지만 uv trampoline canonicalize 오류로 실패해 위 파일을 직접 확인했다. 문서 초안 작성 중 프로젝트 코드·Unity·사용자 설정은 변경하지 않았다.

## 2026-11-18 최신 진행 — 부분 최적화와 다음 방식 검토

위 설명은 현재 적용된 탐색·sweep 구현이다. resource broadphase는 적용·compile0이며 같은3D 입력1300회 비교에서 차이0/false negative0이다. 같은 micro 입력은30.95→3.57ms/검출200동일이었다. 이는 해당 반복검사만의 수치이며 전체게임 가속비가 아니다. 자연 ON150frames median13.30/p9518.35/max33.08ms를 확인했지만 표본 밖 planner529ms/35links64candidates가 남았다. 이전 baseline과 단계가 달라 정확한 인과 가속비를 계산하지 않는다. 별도 동일 geometric query3회86.2/85.8/86ms도 남아 동기 query 지연 해결 완료가 아니다.

검토했던 전역 main-thread2~4ms/frame incremental scheduler는 사용자의 최신 방향에 따라 **구현 취소·미적용**이다. 더 복잡한 탐색을 프레임에 나누는 대신 이동 길 자체를 단순하게 저작하는 후속 방식을 검토한다.

후속 프로토타입 권장안은 컨베이어처럼 미리 정한 일방통행 Bezier 주경로, 짧은 도킹 곡선, 화물 크기를 포함한 최소 전방 검사, 교차로만 예약, 장애물은 우선 정지·대기다. 필요할 때만 국소 우회 뒤 주경로 복귀를 검토한다. 이 방식도 후륜 조향·전후진·실제 화물 여유 검증은 필요하다. 장애물 검사를 없애거나 불가능 경로를 강제로 통과시키는 제안은 아니다.

local NavMesh는 넓은 구역의 국소 우회 후보를 얻는 선택지로 나중에 비교할 수 있다. NavMeshAgent가 차량 회전·도킹을 그대로 대신한다고 가정하지 않으며 기존 자체 조향은 유지한다. 현재는 사용자가 제안한 방향의 검토 단계이고 NavMesh 구현 확정·착수로 해석하지 않는다. geometry와 물총 판정/표현 검토는 별도 작업으로 계속 진행한다.
