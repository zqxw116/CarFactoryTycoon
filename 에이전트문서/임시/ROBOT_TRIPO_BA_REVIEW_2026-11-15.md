# Tripo 로봇팔 검토 — 2026-11-15

### 2026-11-15 · Tripo B형/A색 로봇팔 생성·최적화 및 관절 연결 실험

사용자 승인으로 Tripo에서 B형 외관/A 주황·차콜 입력으로 생성했다. 원본 478,656삼각형/16부품에서 최종 PBR 검토본 한 대 전체 **9,640삼각형**으로 줄였다. 형상 60 + 4K 색상 20 + PBR 5 = 총85크레딧. 기존 Arm.fbx 및 V3~V6와 Tripo 형상/텍스처/PBR 원본을 보존했다. 새 저장 위치: `ArtSource/Props/RobotArm/Robot_Tripo_BA_2026-11-15/`.

추가 설치된 scenario-blender-expert/export 지침을 적용했다. UV 경계 분리 정점 때문에 첫 감량본에 갈라짐이 생겨 재작업했다. 실제 비교 렌더와 검사 결과는 새 폴더에 보관했다. 초기 실패본 및 실험용 파일은 최종 채택본이 아니다. 생성 이미지나 Tripo 웹 화면을 Blender 최적화본 결과로 혼동하지 않는다.

**기존 관절 자동 호환은 불합격**이다. 원래 관절 부모/월드행렬 재현(최대오차 5.96e-8)과 자손만 회전하는 검사는 통과했지만, 원래 피벗 길이에 각 부위를 확대하면 하우징이 커지고 이음새 비율이 무너졌다. `Robot_Tripo_Experimental_Fit.*`는 채택 금지 실험본이다. 최종 PBR 외형 검토본은 원본 비율의 Unrigged 자산이다. 다음 단계는 기존 제어 구조를 참고하면서 새 외형의 관절 중심/길이/압착판 접점을 보정하거나, 기존 피벗을 고정하려면 연결부만 별도로 재제작하는 것이다. 실제 Unity IK/충돌/체결은 미검증. 메인 씬·프리팹·C# 변경 없음.

상세: `임시/ROBOT_TRIPO_BA_REVIEW_2026-11-15.md`. 게임 채택 완료가 아닌 외형 및 기술 검토본이다.


## 산출물 구분

- `raw/`: 수정하지 않은 생성 GLB 3종. `Robot_B_A_Input.png`: 입력 컨셉.
- `Robot_Tripo_PBR_Final_Unrigged.*`: 원본 비율을 유지한 최종 감량 외형 검토본. Optimized/NormalTransfer 파일은 중간 후보이므로 구분한다.
- `pbr_raw_comparison.png` / `pbr_final_comparison.png`: 같은 카메라에서 실제 렌더 비교. `review/review_sheet.png`: 다각도 실루엣·표면·와이어 검토.
- `Tripo_PBR_Result.png`: Tripo 서비스 생성 화면 증거.
- `audit/fit_review.json`: Sol의 관절 연결 실험 독립 검토.
- `pbr_geometry.json` 및 추가 검사 JSON: 실제 수치/재질/내보내기 검증 근거.
- `published_hashes.json`: 보관 파일 SHA256. 원본 Unity FBX SHA256 불변 확인.

## 연결 판단

기존 로봇은 휴머노이드 스킨이 아니라 기계식 Transform 계층이다. 16개 메시를 기존 RobotArm/Rig_Arm_2~5에 묶는 것은 가능하지만 메시만 교체해 같은 동작을 보장할 수 없다. 고정 피벗 맞춤 실험은 부위별 배율 3.035/1.550/2.017/3.735/3.735가 필요했고, 팔꿈치에서 손목까지의 길이를 맞추며 하우징 지름까지 확대되는 문제가 생겼다. 이름/행렬 검사를 통과한 것과 외형 및 체결 동작 호환은 구분한다.

기존 RoboticArmIK, 축/속도/제한값은 후속 통합 때 재사용 후보이나 새 모델 비율에 따른 재검증이 필요하다. AutoSetupBasic으로 기존 세팅을 덮지 않는다. 새 압착판 접점과 Rig_End를 별도 측정하고 도달/회전/충돌 범위를 확인해야 한다. V5 접점 수치를 이번 Tripo 모델에 재사용하지 않는다.

## 재질 및 품질 범위

최종 FBX/GLB 재임포트 모두 16개 UV 메시, 9,640삼각형. GLB에는 48장, FBX에는 32장 이미지가 재임포트되고 Unity용 MetallicSmoothness 16장은 별도로 제공한다. game_audit는 error 0으로 pass이나 8개 경고(극소 inward face 3개, 일부 non-manifold edge 및 loose element)가 남는다. 무결점 메시나 Unity 통과로 해석하지 않는다.

Tripo PBR 원본과 최적화본의 색상/금속/거칠기 자료를 보존했다. FBX는 packed metallic/roughness를 자동 전달하지 못할 수 있으므로 별도 Unity MetallicSmoothness 파일과 실제 검사 결과를 따른다. Unity URP의 Metallic Map은 sRGB 끄기, Smoothness는 Metallic Alpha로 연결해야 한다. Blender 렌더와 게임 조명은 동일하지 않다.

엄격한 감량에서 원통 베이스와 금속 관절의 음영이 원본보다 거칠어지는 부분은 남아 있다. Tripo 원본의 관절 캡 자체도 기계 가공품처럼 정확한 평면/원형은 아니다. B 컨셉과 동일한 품질이나 최종 아트 채택을 주장하지 않는다.

이번 요청 범위는 생성, 원본 보존, 1만 삼각형 이하 감량, 관절 연결 가능성 확인이다. 실게임 채택·메인 씬 교체·모든 회전 범위 품질 완료를 의미하지 않는다. 검사에 남은 오류/경고는 원문 JSON을 숨기지 않고 함께 보관한다.
