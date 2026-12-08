# 인수인계서 (현재 상태 · 다음 할 일)

> 2026-12-08 축약. 2026-10-26~12-04 날짜별 누적 원문은 [HANDOFF_ARCHIVE_2026-12-08](과거논의사항/HANDOFF_ARCHIVE_2026-12-08.md)에 그대로 보관했다. 결정 경위는 [DEV_HISTORY_LOG](DEV_HISTORY_LOG.md), 진행 상태 원본은 [이슈 INDEX](개발관리/이슈/INDEX.md)의 개별 이슈를 본다.

## 1. 현재 상태 (2026-12-04 기준)

- 방향: 1인칭/근접 3인칭 작업자로 시작해 고용·로봇으로 처리량을 늘리는 B급 공장 게임. 설계 원본은 [GAME_DESIGN](GAME_DESIGN.md). 2단계 그릴미(튜닝 수치)는 아직 진행하지 않았다.
- 작업 씬 `Car_Factory 3`(v46 공장 이관, 기본 차량 A V7), 체결 편집 씬 `ProcessAuthoringV46`. 브랜치 `codex/play-feedback-2026-11-02`.
- 기존 확인된 흐름(2026-11-15, [10번](개발관리/이슈/factory-systems/issues/10-full-automatic-run.md)): 전체 개방·26명 고용 QA에서 세척→26공정 체결→검사·주유→출고를 8배속 135.1초에 확인. 0원부터 전체 경제 완주는 미검증.
- 2026-12-03 8배속 시운전: 작업자 엔진 체결 차량 4대, 26명 고용, 로봇팔 26공정 구매·활성화, 검사 통과 출고 2대(로드 이후 최저 32 FPS). 신규 차량의 로봇팔 전 구간 단독 출고는 미확인. [로그](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/8x factory verification/Factory Play.log>)

### 최근 완료 (2026-12-03~12-04)

- 체결 편집 Game 뷰: 좌측 접이식 패널, 모델·표식 클릭 선택, X/Y/Z 축 드래그, 빈 곳 드래그 카메라·휠 확대, 차량 정차·로봇 베이스·재고 범위 표시, 흡착판 각도 표시. 정밀 회전·그립·IK·메인 배치 적용은 기존 편집 창에서 한다. [검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring interaction/Unity 검증 결과.json>)
- 배치 편집: XZ/Y 드래그, Shift 0.1m 스냅, Esc 취소, Workbench 초안과 Undo·저장 공유, 재생 중 배치·저장 잠금. [검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring UI/Unity 검증 결과.json>)
- 중복 코드 정리: `Assets/@Scripts` 59,337→59,152줄. 모델 임포트 공용화, 런타임 UI 4종 생성 코드 공용화. UI 출력 바이트 비교 일치.
- 세척 초기화 캐시: 후속 13대 중앙값 141.95→1.64ms. 지게차 경로의 묶음 상자 선검사: 회전 경로 1,000회 63.50→20.11ms.
- 자동 세척 마지막 표본: 재시도 최대 12회, 최대 3개 표본 보정 조건 추가. 4배속에서 26공정 로봇 배치 후 두 차량 세척 완료.
- 엔진 북측 보행 통로(편집 모드 7구간 검증), 연속 물안개 메시, 원뿔형 세척 판정, 지게차 경로 계산 프레임 예산 2ms 분할, 컨베이어 메시 프레임 재사용(실제 씬 242.50→82.08ms).

## 2. 차단 사항 (미해결)

1. **전체 자동 출고 미검증** — 26공정 로봇 정차 진단에서 오른쪽·왼쪽 뒤바퀴가 재고를 집고 장착 단계까지 갔으나 12초 동안 장착 목표 오차 0.7275m / 1.8372m가 남아 0/100. 로봇 관절·배치·장착 좌표는 아직 수정하지 않았다. [진단](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash and rear wheel diagnosis/Rear wheel fixtures after wash fix/Factory Play.log:146>)
2. **오른쪽 문 0/100 기록** — 4배속 전체 자동 생산에서 첫 차량 9번 오른쪽 문이 부착된 채 체결 0/100으로 타임아웃(같은 진단의 단독 실행은 100/100). 17번 왼쪽 뒷바퀴도 감지·작업 중·재고 있음 상태에서 0/100 관측 기록이 있다.
3. **로봇 흡착판·부품·차체 관통** — A V7 26공정 점검에서 로봇 체결 15, 대기 위치 도달 실패 9, 집기 미완료 1, 운반 후 미체결 1. 고정 흡착판↔운반 부품 13공정, 운반 부품↔차체 12공정, 운반 부품↔설비 메시 4공정 교차. 편집 씬의 흡착판 각도 제어는 메인 로봇 프리팹과 별개다. [점검표](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Assembly contact audit/공정별 체결 점검.tsv>)
4. **작업자 체결 접촉** — 작업자 모드 19 체결·7 접근 경로 차단. 대시보드↔차체 교차, 장착 시 양손 그립 범위 이탈 8공정(최대 트렁크 오른손 1.421m). 신체 피부 메시·동시 공정 간섭은 미검증.
5. **8배속 5 FPS** — 26.82초에 1초 기준 5 FPS로 중단. Direct3D 12 GPU 표시 대기 869.71ms, 첫 작업음 초기화 329.22ms. 재질·품질·작업음은 변경하지 않았다. [프레임](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash and rear wheel diagnosis/8x baseline/Cutoff CPU frames.txt:212>)
6. **지게차 좁은 통로 교행** — 두 지게차가 같은 큰 화물을 든 좁은 교행 시험에서 양쪽 대기가 남았다. [24번 이슈](개발관리/이슈/factory-systems/24-warehouse-fleet-and-navigation.md) open.

## 3. 다음 할 일 (순서대로)

1. **로봇 체결 보정** — 흡착면과 부품/차량 정합, 접근·이격 경유점, 실제 스킨 변형을 확인하고 동일 프리팹으로 개별·동시 상태를 재생한다. 뒤바퀴 장착 오차와 오른쪽 문 0/100부터 본다. 이후 신규 차량 로봇 전 구간 출고를 확인한다.
2. **다음 기능: [11번 일반 플레이 업그레이드 구매·저장·운영 UI](개발관리/이슈/factory-systems/issues/11-main-upgrades-and-purchase-ui.md)** (ready-for-agent)
   - 기존 망치 3→2타·라인 최고속도 ×1.25 효과 코드를 현장 구매창에 연결(가격/현재·구매 후 효과/상한/잔액 부족 이유).
   - `FirstProductionLoop.Save`의 FactoryRecord에 업그레이드 단계 저장, 이전 저장 호환.
   - 고용·자동화·공정 해금에도 구매 조건과 다음 작업을 일관되게 표시. UI 설계는 AGENTS.md "UI 디자인"을 따른다.
   - 새 가격표·단계 수·최종 밸런스는 확정하지 않는다(2단계 그릴미).
3. 8배속 렌더링 병목과 지게차 교행 대기(24번)는 위 작업과 독립적으로 진행 가능.
4. 독립 실행·빌드·배포는 최후(2026-11-14 사용자 결정).

## 4. 열린 이슈 바로가기

- [factory-systems/24 창고 지게차 4+1·안전 경로](개발관리/이슈/factory-systems/24-warehouse-fleet-and-navigation.md) — 주경로 재사용·sweep·정지 후 재개 적용, 실주행 일부 미검증
- [factory-systems/11 업그레이드 구매·저장·운영 UI](개발관리/이슈/factory-systems/issues/11-main-upgrades-and-purchase-ui.md) — 다음 기능
- [robot-arm/01 새 로봇 외형·기존 제어 보존](개발관리/이슈/robot-arm/issues/01-new-visual-preserved-control.md)
- [vehicle-blender/04 차량 V7 A 메인 전환](개발관리/이슈/vehicle-blender/issues/04-v7-main-vehicle-integration.md)
- [process-authoring/02 작업자 양손·로봇팔 잡기 위치](개발관리/이슈/process-authoring/issues/02-actor-grip-targets.md)
- 전체 목록과 상태는 [INDEX](개발관리/이슈/INDEX.md).

## 5. 실행·조작 (기존 인계 내용)

- `Car_Factory 3` Play. 첫 공정 통로에서 근접 3인칭으로 시작한다.
- WASD 이동 / Shift 달리기 / Space 점프 / 마우스 시선 / C 1·3인칭 / Tab 지도 / Esc 커서 해제, 클릭으로 복귀.
- 조준 후 E로 스택에서 집기·바닥 부품 줍기, 차량에 조준 + E 유지로 부착. 빈손 좌클릭 망치 휘두르기, 실제 망치 접촉으로 체결. G 던지기.
- 공정 고용·로봇·다음 공정·자동 투입은 현장 창에서 구매한다. 주유는 출고 전 게이트에서 빈손 E 유지 또는 현장 F로 고용/자동화.
- 임시 밸런스 값은 `Assets/@Scripts/Data/PrototypeBalanceSettings.asset`(최종 확정 전).
- 체결 편집: `ProcessAuthoringV46` Play → Game 뷰 좌측 패널에서 공정·차종·작업 주체·재생을 고르고 배치 편집으로 표식을 드래그한다. 사용법은 [process-authoring/usage](개발관리/이슈/process-authoring/usage.md).

## 6. 작업 시 주의

- Unity가 Play 모드일 때 `.cs`를 수정하지 않는다(플레이 중 재컴파일 설정).
- 검증 Play 후 `Car_Factory 3`·`ProcessAuthoringV46`·체결 프로필·기존 세이브·사용자 미저장 초안을 보존한다(지금까지 해시 비교로 확인해 왔다).
- 검증 산출물(로그·캡처)은 저장소 밖 `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/<날짜>/`에 둔다. `Assets/Screenshots/`, `Assets/Scenes/CarCompareTemp.unity`는 커밋하지 않는다.
- graphify 갱신은 로컬 uv 실행기 경로 오류로 최근 실패하고 있다.
- 실측으로 확인된 코드 함정(`SetWork(0)` 순서, `GetUnassembledPart` 로그, 물리 레이어 등)은 AGENTS.md "코드 작업 시 주의사항"을 따른다.

## 7. 미결 (2단계 — 프로토타입 후 그릴미)

업그레이드 비용표, 로봇 가격·유지비, 미션 보너스·증가율, 이동·던지기 손맛, UI 세부 등은 [GAME_DESIGN](GAME_DESIGN.md) 8장에 "프로토타입 후 그릴미 검토"로 남아 있다. 프롬프트는 `에이전트문서/임시/GRILL_ME_PHASE2_PROMPT_2026-10-27.md`.
