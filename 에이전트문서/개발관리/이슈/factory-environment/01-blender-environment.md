# 공장 외형 Blender 제작 설계·실행 계획

- ID: factory-environment/01
- Category: art
- Status: ready-for-agent
- State: closed
- Resolution: completed-blender-art-study-v01
- 사용자 승인: 2026-11-11 생성 시안의 전체 방향으로 Blender 제작. 식물 제외. Unity 도입은 별도 승인 전까지 하지 않는다.
- Goal: 내부 철골·천장 설비·작업대·부품 보관·안전 표시·물류 구역으로 공장 외형을 풍성하게 한다. 세부 상호작용 구현은 범위 밖.
- Approach: Blender bpy로 편집 가능한 모듈을 제작하고 별도 .blend와 실제 렌더를 저장한다. 공장 전체를 단일 메시로 합치지 않는다. 실행은 executing-plans 방식으로 직접 진행.
- Source: ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-11/Factory_Concept_Approved.png (식물은 제외). 기존 차량원본 복사본은 크기·분위기 참고용으로만 사용한다.
- Alternatives: Unity 직접 배치는 현재 승인 범위 밖. 외부 에셋 다량 혼합보다 기존 무광 팔레트에 맞춘 자체 모듈을 우선한다.
- Dimensions: 36m 폭 × 64m 길이의 공간 시안, 최고 철골 11.1m. 기존 메인씬의 실제 210m급 라인을 대체하거나 치수 호환을 보장하는 설계가 아니다. 나중에 반복 모듈로 확장·배치 검토한다.
- Constraints: 식물 0, 유료 생성/다운로드 0, Unity Assets 변경 0, 차량 원본 기하 변경 0, 커밋/푸시/외부 게시 없음.

## 제작·검증 순서

- [x] 원본 차량 파일 보존, 별도 Blender 파일·폴더 준비.
- [x] 구조물/가림 가능한 지붕/컨베이어/공정 설비/랙/창고/유틸리티/표시/참고 차량/카메라를 컬렉션으로 분리해 제작.
- [x] 철골·덕트·등·펜스·작업대·문/유리/타이어/엔진 보관대를 구성. 현재 단계는 외형이며 기능·정확한 체결 동작은 만들지 않는다.
- [x] 전체 조감도와 통로 근접 렌더를 보고 가림·부유·관통·밀도를 수정.
- [x] .blend 재가져오기 없이 실제 저장 파일/렌더/오브젝트 구성·원본 보존을 검증. HANDOFF와 DEV_HISTORY_LOG 갱신.

## 검수 초점

식물 제외, 통로를 채우지 않는 배치, 크기 일관성, 렌더에서 천장 가림, 반복 메시 공유, 원본 차량 보존, 메인씬 무변경을 확인한다. 하이러라키 개별 편집이 가능해야 한다. Unity 최적화·충돌·조명 재현·공정 배치 대응은 승인 후 별도 검증이다.

## 결과·검증 (2026-11-12)

- 산출물: 위 ArtSource 폴더의 Factory_Interior_v01.blend, Overview/Aisle/Parts PNG 3장, build_factory.py·finish_factory.py, build-report.json. 실제 bpy로 제작한 모델이며 생성 이미지 자체를 결과로 대신한 것이 아니다.
- 컬렉션 12, 오브젝트 2,269 / 메시 오브젝트 2,221 / 고유 메시 270. 철골·덕트·케이블 트레이·조명·컨베이어·터널·창고 셔터·랙·작업대·펜스·제어반·바닥 표시 포함. 원본 차량 7개와 단순 로봇 3개는 배치 크기 참고용이며 새 게임 기능은 없다.
- 실제 렌더를 보고 표지판 지지대, 터널 뒤쪽 형상, 실내 천장과 카메라를 보완했다. 식물 오브젝트 0, 빈 메시 0, 0 이하 스케일 0. 차량 원본 파일의 SHA256이 이전 이동 검증값과 동일하다.
- 별도 백그라운드 Blender 5.2에서 저장한 .blend 재오픈 PASS: Factory_Interior_ArtStudy / 오브젝트 2,269 / 컬렉션12 / Camera_Overview. 차량 알베도 이미지 packed 1개. PNG 크기 Overview1600x1050, Aisle/Parts1600x1000 확인.
- 최초 파일 헤더 단순 검사는 Zstandard 압축 .blend를 고려하지 않아 실패했다. 파일 손상이 아니라 검사 방식 문제이며 실제 Blender 재오픈으로 검증했다.
- Unity Assets/씬/프리팹/스크립트는 이번 작업에서 쓰지 않았다. 유료 생성·다운로드·FBX 내보내기·커밋·푸시·Notion 게시 없음.
- 완료 범위는 Blender 외형 초안 v01이다. 생성 시안과 모든 형상이 동일한 최종 게임 에셋이나 현재 메인 라인 전체의 치수 대응 완료를 뜻하지 않는다. Unity 도입 승인 이후 실제 라인 크기·이동 경로·충돌·재질·인스턴싱/LOD/그림자 비용을 별도 점검한다.

## 열어서 보는 방법

1. Factory_Interior_v01.blend를 열면 Camera_Overview의 전체 조감도 구도다. 기본 Scene은 Blender 초기 기본씬이고 실제 작업은 Factory_Interior_ArtStudy에 있다.
2. Outliner의 01~12 컬렉션으로 요소별 편집한다. 03_Roof_Panels_Toggle은 전체를 보기 위해 기본 숨김이다. 실내를 보려면 컬렉션의 화면/렌더 숨김을 해제하고 Camera_Assembly_Aisle 또는 Camera_Parts_Racks를 Scene Camera로 선택한다. 기존 Roof_Panel 2개는 교체된 일체형 지붕 참고라 개별 숨김을 유지한다.
3. Num0은 카메라 보기, Home은 전체 보기, 중클릭은 회전, Shift+중클릭은 이동이다. 기존 차량원본 Study는 별도 파일이며 이번 공장 파일이 그 원본을 덮어쓰지 않는다.
4. 저장 파일은 .blend 압축 형식이다. 재생 스크립트는 기존 결과 덮어쓰기를 막으며 재제작 시 새 버전 폴더를 사용한다. 현재 상태를 확인할 때 스크립트를 다시 실행할 필요 없다.
