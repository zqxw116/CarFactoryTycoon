# 평지 WASD 지게차 운전 시험 씬

ID: factory-systems/22
Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 별도 시험 씬·컨트롤러 구현 및 기구학/벽 충돌 표본 수락 / 실제 사람 주행감 검증 제외
Priority: completed — 사용자 직접 운전 시제품 제공 범위

## 요청과 구현

기존 공장 물류와 분리된 평지 지게차 시험 씬 `Assets/Scenes/ForkliftDriveTest.unity`를 만들었다. 새 소스는 `Assets/@Scripts/Test/ForkliftDriveTestController.cs`, `ForkliftDriveMath.cs`다. 기존 공장 씬·자동 물류 로직은 변경하지 않았다. 포크 승강·화물/물류는 이 시험 범위가 아니다.

후륜 조향 Rear가 기본이고 Inspector에서 Front로 전환할 수 있다. bicycle 기구학+kinematic Rigidbody로 이동하며 바퀴 시각은 조향과 이동거리에 따라 회전한다. 실제 모델 앞바퀴는 tripo_part_2/3, 뒤는 tripo_part_4/6, 실측 축간 거리는 1.835825m다. 입력의 희망 차체 방향과 후륜 각을 분리해 전진 D가 우회전하도록 했다. 작은 pose 구간과 BoxCast/OverlapBox로 시험 벽 충돌을 확인한다.

사용 방법: 씬을 열고 Game view를 선택한 뒤 Play. W/S는 가감속·후진, A/D는 조향, 우클릭 마우스 이동은 시점, R은 시작 위치/방향 복원이다. 커서는 잠그지 않으며 간단한 속도/조향/막힘 HUD를 표시한다.

## 공식 조사 근거

2026-11-16 공식 자료 확인. 아래는 후륜 조향·바퀴 구현의 근거이며, 현재 프로토타입 방식의 선택은 프로젝트 판단이다.

- [Toyota — Is Driving a Forklift Like Driving a Car?](https://www.toyotaforklift.com/resource-library/blog/toyota-products/is-driving-a-forklift-like-driving-a-car): 자동차와 다른 후륜 조향 특성을 설명한다.
- [OSHA — Traveling & Maneuvering](https://www.osha.gov/etools/powered-industrial-trucks/operating-forklift/traveling-maneuvering): 후륜 조향으로 회전 시 뒤쪽이 반대 방향으로 크게 움직이는 tail swing을 설명한다. 이번 기록은 게임 기구학 참고이며 실제 장비 운전 적합성 검증이 아니다.
- [Unity 6000.3 — Introduction to Wheel colliders](https://docs.unity3d.com/6000.3/Documentation/Manual/wheel-colliders-introduction.html), [WheelCollider tutorial](https://docs.unity3d.com/6000.3/Documentation/Manual/WheelColliderTutorial.html): WheelCollider의 접지·차량 물리와 조향/구동·바퀴 시각 연결을 확인했다. 평지 조작 확인용 첫 프로토타입은 wheel suspension/하중 대신 bicycle 기구학+kinematic Rigidbody로 범위를 제한한다.

## 검증과 완료 범위

Unity 컴파일 후 메모리에서 private FixedUpdate와 Physics.Simulate를 호출한 표본이다. OS 키 입력이나 실제 사람 운전 검증은 아니다.

| 표본 | 결과 |
| --- | --- |
| 정지 후륜 조향 | 실제 뒤바퀴 각 -55°, 차체 yaw 0° |
| 전진 D | 표본 종료 yaw +153.3277° |
| 후진 D | 표본 종료 yaw -124.9779° |
| 경계 벽 | blocked=true, speed=0, 정지 z=8.84m |
| R과 동일 reset 경로 | 위치 (0,0,0), yaw 0°, 수정 후 새 오류 0 |

초기 reset의 kinematic Rigidbody 속도 쓰기가 Unity 오류를 발생시켜 해당 쓰기를 제거하고 다시 검증했다. 기존 콘솔 기록은 지우지 않았다. 자유 커서·Game view 포커스 조건·입력 바인딩은 구현했으며 실제 사용자 키 입력/시점 조작 감각 확인은 남는다.

증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/forklift_drive_prep/drive_validation.json`, 같은 폴더 `ForkliftDriveTest.png`. PNG는 정적 Game camera 렌더이며 HUD를 포함하지 않는다. root가 렌더와 검증 JSON을 확인해 위 시제품 범위로 수락했다.

종료 상태: ForkliftDriveTest가 열린 Edit/clean, timeScale 1. 기존 공장 씬 저장은 하지 않았다. 새 소스 반영 후 Graphify update를 한 번 실행했으나 uv trampoline canonicalize 오류로 실패했다. 빌드·커밋·푸시·Notion 없음.

## 한계와 후속 확인

실제 사람의 키 입력·주행감, 하중·슬립·경사·서스펜션·전복을 검증하거나 시뮬레이션한 결과는 아니다. 이번 완료는 별도 저속 평지 조작 시제품 제공과 위 자동 호출 표본 범위다. 기존 factory-systems/14·18의 자동 물류 완료 상태와 구분한다. 사용자 주행 피드백은 이 시제품에서 확인한다.