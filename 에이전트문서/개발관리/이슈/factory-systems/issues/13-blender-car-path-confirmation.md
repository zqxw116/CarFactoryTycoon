# Blender 차량4종 경로 확인

Category: enhancement
Status: ready-for-agent
State: closed
Resolution: completed
Progress: 경로 확인·보고 수락 · 차량 교체 없음
Priority: now — 사용자가 지정한 차량과 현재 기본 차량 구별

## 요청과 범위

2026-11-15 사용자 항목2. 기존 사실화 차량1종과 새 디자인3종의 경로만 확인한다. 차량 수정·임포트·교체는 이 요청 범위가 아니다.

## 확인한 경로

Unity 프리팹 공통 폴더는 `Assets/@Resource/Prefabs/Vehicles/`다.

| 구분 | 프리팹 | Blender 원본 |
| --- | --- | --- |
| SM A | `Car_SM_A_10K_Production.prefab` | `v3-production-designs/Car_A_10K.blend` |
| B1 컴팩트 해치백 | `Car_SM_B1_10K_Final.prefab` | `v4-optimized-b/Car_B1_Compact_Hatch.blend` |
| B2 패스트백 | `Car_SM_B2_10K_Final.prefab` | `v4-optimized-b/Car_B2_Fastback.blend` |
| B3 오프로더 | `Car_SM_B3_10K_Final.prefab` | `v4-optimized-b/Car_B3_Offroad.blend` |

Blender 표의 상위 경로는 `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/sm-car-realism-2026-11-14/`다. B별 `*_WindingFinal.blend` 등의 후속 스냅샷도 보존되어 있다. Unity 모델 폴더는 `Assets/@Resource/Models/Vehicles/SMCar/` 아래 `Main_A_10K_20261115`, `Realism_B1_10K_Final_20261115`, `Realism_B2_10K_Final_20261115`, `Realism_B3_10K_Final_20261115`다.

2026-11-17 사용자 결정으로 이전 별도 현실형 세단의 Blender 아트 작업은 폐기됐다. 현재 차량 경로는 위 SM 및 V7 기록을 따른다. 기존 Unity 게임플레이 자산은 이번 정리 대상이 아니다.

## 검증과 완료 조건

파일 존재와 `ProcessAuthoringProfile.asset`의 기본 차량 `SM_A_10K` 및 생산 프리팹 참조를 확인했다. B1~3은 현재 프로필 차량 목록에 없다. 기본 프리팹은 프로필 생성 대상이며 저장 씬 직접 배치와 구별한다. 경로·종류·현재 용도를 사용자에게 보고하면 이 요청을 종료한다. 런타임 차량 교체 검사는 필요하지 않다. 추가 승인 대기 없음.

## Comments

조사 결과를 주 에이전트에게 전달했다. 차량4종은 경로만 확인했으며 Unity/Blender 상태·에셋·씬을 변경하거나 차량을 교체하지 않았다. 2026-11-15 주 에이전트가 경로 확인 범위를 수락했다. 최신 SM 4종의 원본 모델은 보존했다.
