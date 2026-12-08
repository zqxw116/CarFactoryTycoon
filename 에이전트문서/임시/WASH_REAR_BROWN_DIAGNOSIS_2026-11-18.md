# 후면 갈색 잔존 진단 — 읽기 전용 분석

사용자 pose: hit(57.018,.478,35.103), camera(58.229,1.3636,34.9599). fleet 실제 중심 Contact BodySurface=true/외부block=false, radius안1845 중952clean/847backface/46selfoccluded. 이것만으로 보이는 갈색 픽셀의 mask값을 확정할 수 없다.

## 소스에 근거한 우선 의심

VehicleWashSurface.BuildCells는 차 전체 bounds를 5면×48²로 투영하고 각 pixel에 첫 외곽 Contact점1개를 저장한다. depth layer가 없다. VehicleWash.shader는 모든 적용 opaque 표면의 fragment를 동일 bounds/face atlas에 투영한다. 내부 cavity도 같은 투영 위치의 외피 cell과 mask를 공유할 수 있다. 실제 갈색 fragment가 어떤 cell.pixel을 읽는지 먼저 맞춰야 한다. 952개 already clean은 그 갈색 fragment가 해당952픽셀 중 하나임을 증명하지 않는다.

BuildCells에서 접근 불가/숨은 cavity를 제외한 빈 pixel은 ResetWash 때 흰색(clean)으로 시작한다. 따라서 단순히 'cavity cell을 생성하지 않아서 brown'은 코드와 맞지 않는다. 다만 cavity fragment가 같은 atlas pixel의 다른 깊이 dirty 외피 cell에 alias하면 남을 수 있다. selfoccluded46개는 실제 BodySurface에 막힌 정상 판정이라 가시성 검사를 끄는 처방은 근거 없다.

shader face는 fragment의 미분기반 geometric normal을 vertex world normal 방향에 맞춘 뒤 worldToLocal로 변환한다. C# cell은 query hitNormal을 InverseTransformDirection해 face를 정한다. 정상 균일scale에선 대체로 일치하지만 shared/smooth normals·양면/뒤집힌면·비균일scale가 있으면 branch 차이 가능성이 있어 실제 normal/face 비교가 필요하다. 확정 원인으로 단정하지 않는다.

renderer 등록은 Initialize 시 enabled/active·CarDolly 제외·명시 exterior 또는 당시 visible renderer에 한정된다. 투명 재질은 wash shader로 바꾸지 않는다. 이후 활성화된 renderer 또는 다른 원래 brown 재질/다른 WashSurface mask는 무관한 갈색일 수 있다. 이것도 실제 갈색 hit renderer/material 이름으로 확인해야 한다.

## fleet가 현재 pose에서 읽을 최소 진단

1. 카메라→보이는 갈색 pixel ray의 실제 renderer/triangle/submesh/material 이름·shader·원래 BaseMap/BaseColor와 WashMask instance를 기록. 현재 muzzle center hit와 동일 fragment인지 먼저 확인.
2. 그 fragment world point를 _WashWorldToLocal로 변환하고 q=saturate((local-min)/size), 실제 triangle의 shader 방향 normal에 따라 face와 floor(uv*48)를 계산. atlas pixel=(face*48+x,y)의 RGBA를 읽는다.
3. cells에서 pixel 일치 항목을 찾아 clean/point/normal/face를 기록. cell 없는 pixel이면 흰색이어야 하므로 다른 material/mask/bounds 문제를 조사한다. dirty pixel이면 cell world point와 갈색 world point의 깊이 차이 및 nozzle→cell Contact 첫 hit를 비교한다.
4. mask pixel clean=1인데 brown이면 실제 material mask동일성/범위matrix/원래albedo 갈색/다른renderer overlay를 조사한다. pixel dirty·cell selfoccluded면 정상 실제차폐인지 카메라와노즐시점차이인지 확인한다.
5. face가 서로 다르면 해당 triangle normal/scale/double-sided/cull 상태를 읽는다. 픽셀을 worldhit에임의로덮거나occlusion을해제하지 않는다.

기존 선택Gizmo는 runtime vehicle의 VehicleWashSurface 및 loop에 있으며 WashGun 선택으로 표시되지 않는다. Scene Gizmos를 켜고 runtime vehicle을 선택해야 한다. 녹색은 마지막 실제 변경 대상 dirtycell만이라 이미 clean인952점이 녹색으로 안보이는 것은 정상이다.

관련: Assets/@Scripts/Comm/FirstProduction/VehicleWashSurface.cs Initialize/BuildCells/ResetWash/UpdateMaterials, Assets/@Resource/Shaders/VehicleWash.shader frag(약85~120행). Graphify query는 uv canonicalize 실패. Unity·코드 수정 없음.


## 실제 확인·적용 및 남은 검증

실제 사용자 pose의 camera center는 floor BodySurface triangle1849를 맞혔지만 shader pixel1899 dirty cell은 roof에1.128m 위로 대응했다(다른표본1.298/1.161m). 공용5면 projection의 depth alias가 확인됐다. depth plane RGBAFloat/4cm discriminator shader와 WashGun-selected helper를 적용·compile0했다. read-only runtime component attached/SceneGizmos=true/shader supported=true/48slots/console errors0을 확인했으나 실제 GPU 같은pose 재현은 미완료다. CarPool.Get/loop.Stamp의 차량·세척상태 생성은 automatic review가 승인범위 초과로 거절했고 우회하지 않았다. 당시 GPU 재현은 미완료였고 이후 사용자 테스트 금지로 승인 대기는 취소됐다. 기존 Gizmo 누락은 WashGun선택과 vehicle/loop-only, Scene/Game Gizmos=false가 겹쳤다. 사용자 승인 Scene Gizmos=true를 유지하고 원래 pose·mask snapshot을 보존했다.

이번 후면 QA 전 사용자 원래 Play의 정상 Stop에서 앱 자동저장으로 main JSON의 day.hour만 바뀌었고 다른 필드는 동일했다. assistant main Set/Delete/Save나 강제복원은 없었다. 이 run을 main hash 동일/전체world원복으로 주장하지 않는다. 빈 QA Play를 종료하고 QA키만 원문 복원했다. mainMatchesPostLive=true(사용자 정상Stop 이후 day.hour 상태 기준)/QA 비교true, Edit·저장 clean/timeScale1/temp=false/SceneGizmos=true/console errors0이다. GPU 재현 추가승인 대기는 사용자 최신 테스트 금지로 취소됐으며 Graphify update는 uv canonicalize 오류로 실패했다.


#### 외향면 로직 적용 — 테스트 금지 후속 지시

사용자 최신 지시로 GPU 재현 승인 대기는 취소됐고 외부만 dirty/wash·내부 원색 유지 로직2파일을 적용했다. BuildCells는 dot(hitNormal,worldPoint−carBoundsWorldCenter)>.005 조건으로 inward cell을 wash/coverage에서 제외하고, shader는 기존 depth4cm에 normal alignment≥.5를 더해 반대 inner projection을 배제한다. SO 값은 유지했다. 이는 휴리스틱이며 깊은 오목 외부면·잘못된 normal·외향 내부면까지 완벽 분류를 보장하지 않는다. 사용자의 테스트 금지에 따라 Play·test car·fixture·테스트·컴파일 검사는 실행하지 않았다. 적용 후 검증 PASS를 주장하지 않는다. backup wash_exterior_before_20261118, 적용 C# SHA01DA68D46BBD36CAB983BA776D3A28BAC5AFF21A1B6B424556397E78E0947FC4/shader SHA325ADE25009E48FB58FDA4985369DE2DBB3D206E08D76B5AEF9E68919A55D399. Graphify update는 uv canonicalize 오류다. 새 asset139 face 문제는 별도 조사 중이다.
