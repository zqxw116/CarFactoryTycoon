> 2026-12-08 HANDOFF 축약 전 원문 보관

# 인수인계서 (현재 상태 · 다음 할 일)

### 2026-12-04 · 체결 Game 뷰 소형 패널과 축 조작

공정·차종·재생·배치·흡착판을 좌측 접이식 패널에 모았다. Game 뷰에서 실제 표시 모델이나 표식을 클릭해 선택하고 얇은 외곽선과 축을 표시한다. X/Y/Z 화살표를 끌어 한 축씩 움직인다. 차량 정차점은 컨베이어 방향 축만 쓴다. 빈 곳 드래그로 카메라를 옮기며 휠은 우클릭 없이 확대·축소한다. 배치 모드에 차량 정차, 로봇 베이스, 재고 범위 사각형을 표시한다. 지원되는 흡착판에서 손목 기준 각도, 바닥 기준 법선 기울기와 현재·집기·장착 방향을 볼 수 있다. 정밀 회전, 그립, IK와 메인 배치 적용은 기존 편집 창에서 조작한다.

실제 815×707 Game 뷰에서 로봇 메시 클릭을 확인했다. 프레임 간격을 둔 Unity 마우스 입력으로 X/Y/Z 드래그 3건, 빈 곳 드래그, 휠 양방향을 검증했다. Undo 뒤 초안이 같았고 Play 종료 후 사용자 미저장 초안과 씬 3개 및 체결 프로필 해시가 일치했다. 오른쪽 문 재시도에서 실제 월드 흡착판 방향 변화와 실행 중 저장 잠금을 관측했으며 체결 완료 검증은 범위 밖이다. [검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring interaction/Unity 검증 결과.json>) · [배치](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring interaction/선택 외곽선과 바닥 범위.png>) · [흡착판](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring interaction/흡착판 각도 재생 확인.png>)

### 2026-12-04 · V46 체결 씬 Game 뷰 배치 편집

상단은 공정·차종·작업 주체, 하단은 재생·배속·결과로 배치했다. `배치 편집`에서 차를 정차시키고 재고·집기·팔 대기·차량 정차 및 작업자 위치를 표시한다. 표식이나 설비를 선택한 후 XZ 평면과 Y 높이로 드래그한다. Shift는 0.1m 간격, Esc는 드래그 취소다. 기존 Workbench 초안과 Undo·저장을 공유한다. 작업자 표시선은 배치 기준이며 로봇의 점선은 목표점 연결이다.

815×387 조작부와 1918×879 작업자·로봇 뷰를 캡처했다. Live Game 입력의 프레임별 마우스 상태로 대기점을 X +0.088m, Z +0.237m 이동한 뒤 Undo로 초안 일치를 확인했다. 높이 미리보기의 Esc 취소, 재생 중 배치 및 저장 잠금도 통과했다. 기존 체결 프로필, 세 씬과 사용자 편집 초안은 해시가 일치했다. 기존 파일에 테스트 변경을 저장하는 시나리오는 실행하지 않았다. [검증 결과](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring UI/Unity 검증 결과.json>) · [로봇팔](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring UI/로봇팔 배치와 목표 연결선.png>) · [작업자](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Process authoring UI/작업자 배치와 이동 경로.png>)

### 2026-12-04 · 모델 임포트와 런타임 UI 중복 코드 정리

프로젝트 자체 C#인 Assets/@Scripts가 59,337→59,152줄로 185줄(0.31%) 줄었다. 빈 줄과 주석 전용 줄을 제외하면 51,739→51,599줄이다. 차량·작업자 모델 설정에서 텍스처, 재질, 폴더, FBX 설정을 공유해 89줄 줄였다. 주유 업그레이드·생산 성장·보급 고용·배속 UI의 텍스트/버튼/이벤트 시스템 생성 공통 코드로 96줄 줄였다. 스크립트 GUID, 메뉴, 역할별 리그 설정, UI 이벤트 연결을 보존했다.

Editor 및 Player 분리 컴파일과 실제 Unity Editor 컴파일을 확인했다. 기존 임포트 메뉴 두 개의 등록 및 설정 코드 동등성을 확인했다. Play에서 UI 네 종류의 텍스트, 앵커, 버튼 출력을 바이트 단위로 비교해 일치했고 배속 버튼은 두 버전 모두 1→2→1이었다. 전체 에셋 재임포트는 검증 범위에 포함하지 않았다.

변경 전 4배속에서는 수정 이전부터 있던 세척 접근/분사 대기 문제가 재현됐다. 변경 후 4배속 주행에서 작업자 26명 고용, 로봇팔 26공정 배치, 차량 2 대 세척 완료를 확인했다. 전체 출고와 전체 코드 50% 감축은 이번 검증에서 달성하지 못했다. 씬과 세이브를 보존했다. [UI 출력](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Code reduction/UI refactored.txt>) · [임포트 메뉴](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Code reduction/Model importer menus.txt>) · [변경 전 4배속](<C:\Users\sky\Documents\ChatGPT\CarFactoryTycon 2\Unity Review\2026-12-04\Code reduction\Baseline game\Factory Play.log>) · [변경 후 4배속](<C:\Users\sky\Documents\ChatGPT\CarFactoryTycon 2\Unity Review\2026-12-04\Code reduction\Optimized game\Factory Play.log>)


### 2026-12-04 · 차체 세척 준비와 지게차 경로 계산 최적화

같은 차체 메시·좌표·바닥 접근 표본의 초기 세척 데이터를 한 건 보관한다. 읽기 가능한 A V7 차체는 정점 스트림과 인덱스 데이터, 레이아웃을 직접 비교한다. 실제 조건이 바뀌면 기존 레이캐스트를 수행한다. 각 차량의 세척 진행도와 텍스처는 독립이다. 격리 Play의 후속 13대 세척 초기화 중앙값은 141.95→1.64ms(86.4배)였다. 동일 위치 14건과 바닥 변경 대조군 1건에서 원본과 세척 셀 지문이 일치했다.

지게차 경로 계획에서 차체·포크·화물을 모두 감싸는 상자를 먼저 검사한다. 통과가 확실한 자세에서 한 차례의 물리 질의로 확인하고, 장애물 후보나 버퍼 포화가 있으면 원래 개별 검사를 수행한다. 충돌 결과 11건이 일치했고, 개방된 화물 통로의 회전 경로 1,000회는 63.50→20.11ms(3.16배)였다. 공유 계획 예산, 장애물 이동, 예약, 취소 후 재시도 검증을 통과했다. 두 지게차가 같은 큰 화물을 든 좁은 교행 시험에서는 양쪽 대기가 남았다.

메인 공장 4배속과 815×387 Game 뷰에서 전체 26공정 로봇 배치 후 세척을 재생했다. 수정 전 2대/55.84초, 로드 이후 최저 73.0 FPS였다. 수정 후 1차 2대/61.58초·17.0 FPS, 재시행 2대/58.16초·78.0 FPS였다. 공장 전체 100배 성능 향상이나 전체 출고는 입증되지 않았다. 무거운 콜스택 추출을 플레이 도중 수행했던 최초 기준 주행은 비교에서 제외했다. 씬과 기존 세이브는 보존했다. graphify 갱신은 로컬 uv 실행기 경로 오류로 완료되지 않았다. [세척 실측](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Factory logic performance/Optimized wash.tsv>) · [지게차 실측](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Factory logic performance/Forklift results.txt>) · [메인 기준](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Factory logic performance/Baseline game/Factory Play.log>) · [메인 최종](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-04/Factory logic performance/Optimized game/Factory Play.log>)


### 2026-12-03 · A V7 체결 편집 씬 26공정 동작·관통 점검

`ProcessAuthoringV46` 실제 Play에서 A V7의 조립 공정 26개를 개별 활성화하고 로봇 모드와 작업자 모드로 각각 재생했다. 로봇은 체결 15개, 대기 위치 도달 실패 9개, 집기 단계 미완료 1개, 운반 후 미체결 1개였다. 1,921자세(운반 1,214개)에서 고정 흡착판과 운반 부품이 13개 공정, 운반 부품과 차체가 12개 공정, 운반 부품과 실제 설비 메시가 4개 공정에서 교차했다. 각도 보정 흡착판을 적용한 오른쪽 앞문과 좌우 앞바퀴는 흡착판·부품 교차를 검출하지 않았으나 차체 교차가 남았다. 인접 손목 링 접합부와 움직이는 스킨 메시는 별도 확인이 필요하다.

작업자는 19개 체결 및 7개 접근 경로 차단을 기록했다. 프레임 끝 8,675자세에서 대시보드가 대기 중 차체와 104개 표본에서 교차했고 접근 중 안전바 콜라이더 안으로 최대 56.2mm 들어갔다. 양손 그립은 운반·대기 6,101표본에서 기존 120mm 범위 안이었고, 장착에서는 8개 공정에서 범위를 벗어났다. 최대는 트렁크 오른손 1.421m였다. 관절을 기준으로 근사한 신체와 운반 부품 교차 후보는 24공정, 차량·대차 교차 후보는 14공정이다. 최종 장착 구간의 메시 교차 수에는 일부 설치 접촉이 포함될 수 있다. 신체 피부 메시, 표본 사이, 동시 공정 간섭은 미검증이다.

체결 편집 씬에서 양쪽 뒤바퀴가 각각 100/100까지 진행했으나 회전 보정 없는 고정 흡착판과 차체가 운반 중 교차했다. 편집 씬의 흡착판 각도 제어 3개와 편집 전용 자세 보정은 메인 로봇 프리팹과 별개다. 지난 메인 정차 테스트에서 양쪽 뒤바퀴가 장착 위치에 도달하지 못했다. 이번에는 메인 재생, 관절 보정, 경로 보정을 진행하지 않았다. 기존 열린 편집 상태를 유지하고 계측 스크립트를 검토 폴더에 보관했다. 다음 보정 시 흡착면과 부품/차량의 정합에 더해 접근·이격 경유점과 실제 스킨 변형을 확인하고, 동일한 프리팹으로 개별·동시 상태를 재생한다. [공정별 점검표](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Assembly contact audit/공정별 체결 점검.tsv>) · [로봇 메시 교차](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Assembly contact audit/Robot mesh audit.json>) · [작업자 메시·양손 교차](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Assembly contact audit/Rendered worker verification/Worker contact findings.tsv>)


### 2026-12-03 · 자동 세척 마지막 표본과 뒤바퀴 로봇 진단

자동 세척은 진행이 없는 여섯 번의 순회 후 유효한 미시도 위치가 있어도 중단됐다. 새 분사 위치를 찾는 동안에만 최대 12회까지 허용한다. 재시도 수정만 적용한 4배속 Play에서는 두 번째 차의 같은 쪽 하단 외판 3개가 99.959%에서 남았다. 기존 보정은 표본 1개만 허용했다. 보완 뒤 최대 3개를 검사하며, 각 표본에 같은 외판의 이미 세척된 이웃 두 개 이상(모서리 공유 한 개 이상)이 있어야 한다. 여러 표본일 때는 그 표본 또는 같은 면에서 모서리를 공유하는 표본의 실제 분사 기록도 필요하다. 보정 전에 모든 조건을 검증해 보정 결과가 다른 표본의 근거로 사용되지 않는다. 코루틴 재현 5건과 국소 표본 검증 7건을 통과했다. 최종 4배속 실제 생산에서 로봇팔 26공정 배치 후 두 차량 세척 완료(각 4210 표본, 로드 이후 최저 72 FPS)를 확인했다. 이 실행은 단일 표본 보정을 기록했으며, 이전 3개 사례는 격리 검증에서 재현했다.

4배속 전체 자동 생산은 첫 차량의 9번 오른쪽 문이 부착된 상태에서 체결 0/100을 유지해 타임아웃했다(최저 56 FPS). 26공정 로봇 설정과 실제 A V7을 사용한 별도 정차 진단에서 오른쪽·왼쪽 뒤바퀴가 모두 재고를 집고 장착 단계로 진입했다. 각 12초 동안 오른쪽은 0.7275m, 왼쪽은 1.8372m 장착 목표 오차가 남아 미부착 0/100이었다. 같은 진단에서 오른쪽 문 단독은 100/100이었다. 로봇 관절·배치·장착 좌표를 수정하지 않았으며 전체 자동 출고는 이 작업에서 검증하지 못했다.

8배속은 26.82초에 1초 기준 5 FPS에서 중단했다. 정확한 프레임의 Direct3D 12 GPU 표시 완료 대기 869.71ms, 앞선 다른 프레임의 첫 작업음 초기화 329.22ms를 확인했다. 재질·품질·작업음은 변경하지 않았다. 씬 파일 해시와 기존 세이브, 공정 편집 씬 상태를 확인했다. [최종 4배속 세척](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash and rear wheel diagnosis/4x final wash verification/Factory Play.log>) · [다중 표본 재현](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash and rear wheel diagnosis/4x wash after fix/Factory Play.log:273>) · [양쪽 뒤바퀴](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash and rear wheel diagnosis/Rear wheel fixtures after wash fix/Factory Play.log:146>) · [8배속 중단](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash and rear wheel diagnosis/8x baseline/Cutoff CPU frames.txt:212>)

### 2026-12-03 · 8배속 엔진 체결·로봇 팔 배치와 출고 시운전

Car_Factory 3 전면 Game 뷰 815×387, CPU 프로파일러 기록 조건에서 8배속으로 실행했다. 첫 3초를 초기 로드로 분리하고 그 뒤 온전한 1초 구간부터 10 FPS 이하를 기록, 5 FPS 이하에서 중단하도록 계측했다. 주 실행 130.40초의 로드 이후 최저는 32 FPS였다. 안전 가드가 있는 상태에서 실제 작업자가 엔진을 집어 부착하고 체결한 차량 4대, 작업자 26명 고용, 로봇팔 26공정 구매·활성화, 검사 통과 출고 2대(전환 전·후 각 1대, 각 1600원)를 확인했다. 1초 구간 10 FPS 이하 기록은 없었다. 가장 긴 개별 프레임은 35.31초의 321.12ms였고 CPU 프로파일의 해당 지연은 Game 뷰 URP 렌더링에 집중됐다.

빈 라인에서 로봇팔 먼저 배치한 8배속 별도 실행은 로봇 엔진 체결 동작을 확인했다. 첫 차량의 정지 진행도 0.2854는 9번 오른쪽 문 정지점과 일치했다. 뒤따르던 차량은 마지막 세척 표본에서 실패했다(커버리지 99.979%, 최저 45 FPS). 추가 진단에서는 첫 차량이 이 구간을 통과했으며 17번 왼쪽 뒷바퀴에서 차량 감지·로봇 작업 중·재고 있음에도 관측 4초 후 부착·체결량이 0/100이었다(최저 54 FPS). 이 진단은 상태 기록 후 종료했다. 신규 차량의 로봇팔 전 구간 단독 출고는 미확인이다. 씬·재질·게임플레이 코드는 수정하지 않았고, Play 후 기존 편집 상태와 세이브가 유지됐다.

[8배속 전체 결과](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/8x factory verification/Factory Play.log>) · [느린 개별 프레임](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/8x factory verification/Slow frames.txt>) · [신규 차량 재현](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/8x factory verification/New vehicles after robot placement/Factory Play.log>) · [17번 체결 상태](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/8x factory verification/Robot bottleneck probe/Factory Play.log:246>)

### 2026-12-03 · 시작 프레임 프로파일링과 컨베이어 메시

같은 2배속, 전면 Game 뷰 815×387에서 수정 전 1.06초와 수정 후 1.04초 모두 27 FPS를 기록해 중단했다. 이전 19 FPS 실행은 프로파일러 원본이 없어 이번 27 FPS 재현과 구분한다. 수정 후 초반 메인 스레드에서 Google 에디터 콜백 299.78ms, Timeline 샘플 확인 63.63ms, Quick Install 48.15ms를 한 프레임에서 확인했다. 이후 151.82ms 프레임은 에디터 창 정리 80.01ms 및 지게차 계획 34.75ms를 포함했다. 프로파일러 활성 상태의 수치다.

컨베이어는 동일 모듈 안에서 거리 값의 비트가 같은 정점의 스플라인 프레임을 재사용한다. 즉시 재생성에서 이미 예약된 요청을 소비한다. 수정 전 Play 시작의 별도 재생성 181.30ms 호출이 수정 후 시작 프레임에서 사라졌다. Unity Edit 반복 계측 중앙값은 실제 씬 242.50→82.08ms, 잘린 범위 216.33→63.78ms였다. 두 범위의 정점·노멀·UV·인덱스 해시와 충돌판 공유를 확인했다.

작업자 26명 고용 후 생산 준비에서 중단했다. 엔진 집기부터 체결까지, 로봇팔 배치와 완성차 출고는 미검증이다. 기존 씬과 세이브 상태를 복원했다. [수정 후 2배속 로그](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Startup bottleneck and delivery/Factory Play.log>) · [CPU 프로파일](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Startup bottleneck and delivery/Startup and cutoff frames.txt>) · [메시 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Startup bottleneck and delivery/Conveyor geometry and timings.json>)

### 2026-12-03 · 엔진 북측 보행 통로와 연속 물안개

자동 작업자가 잡은 엔진을 들고 이동할 때 내비메시 시작점이 가드 반대쪽으로 투영됐고, 안쪽에는 좌석 재고대가 통로를 막았다. 엔진의 새 접근은 재고대를 빠져나온 뒤 제어반 밖 북쪽 보행 통로로 이동한다. 구간별 실제 작업자 크기의 캡슐 검사 후 기존 이동과 체결 동작을 사용한다. 씬과 콜라이더 파일을 수정하지 않았다. Unity 편집 모드에서 실제 제어반 프리팹, 재고대, 가드 154개, A V7 차체와 엔진 목표로 7개 구간을 검증했고 바닥은 25cm 간격으로 확인했다.

연속 물안개를 노즐과 연결한 한 메시(44정점·60삼각형)로 표시하고, 분사 흔적과 차체 접촉은 기존 충돌 검사와 세척 판정을 사용한다. 세척 재질의 고정 입력은 초기화에 한 차례 설정하고 차체가 움직일 때만 좌표 행렬을 갱신한다. 동일한 Unity 편집 모드 반복 계측에서 정차 재질 8개는 호출당 7.12→0.217µs, 32개는 29.80→0.214µs였다. 좌표가 변한 32개 재질은 29.75→4.50µs였다. 단일 재질 갱신 함수의 격리 측정치다.

기존 접근 2배속 실행에서 26명 고용, 최저 42 FPS를 기록하고 엔진 이동에서 막혔다. 이어진 별도 2배속 진단은 시작 1.01초의 19 FPS로 중단했다. 이후 최종 북쪽 경로는 편집 모드로 검증했다. 실제 엔진 체결, 로봇팔 배치, 완성차 출고는 남아 있다. 차후 UI 시안과 검토에 Hallmark와 Impeccable을 사용하도록 프로젝트 규칙을 추가했다. [편집 모드 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Engine access and pressure wash/Unity Edit verification.log>) · [19 FPS 중단](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Engine access and pressure wash/19 FPS startup stop.log>)

### 2026-12-03 · 44초대 지게차 경로 계산과 원뿔형 세척

Car_Factory 3에서 815×387 Game 뷰, 2배속, 프로파일러 끔, MCP 시험 중 일시 분리 조건으로 재현했다. 이전 Profiler에서 44초대 지게차 경로 계산이 프레임마다 약 318ms씩 반복됐다. 경로 탐색과 충돌 스윕은 공용 프레임 예산 2ms를 목표로 나눠 실행한다. 같은 44초대 실측은 117~118 FPS, 관측 프레임 7.7~9.7ms였으며 첫 1초와 전체 최저는 44 FPS였다. Unity Edit Mode에서 빈 차와 적재 경로의 일치, 취소와 재시도, 움직인 장애물과 통행 예약, 출구 예약 영역을 검증했다.

세척 시 노즐의 원뿔과 실제 판정 범위를 공유한다. 노즐에서 35cm 떨어진 단면은 약 1.09m, 1m 거리에서는 지름 최대 2.8m다. 48삼각형 메시 하나와 프레임당 최대 2개 접촉 물방울을 사용한다. 세척 표본 검사는 프레임당 96개로 제한한다. 자동 작업자는 같은 위치에서 인접한 면을 이어 닦고, 마무리 이동이 막힐 때 도달한 위치에서 다시 분사한다. 한 텍셀만 남고 같은 면의 이웃이 실제로 세척된 경우에만 자동 재시도 종료 시 보정한다. 최종 실행에서 이 보정 로그는 발생하지 않았다.

첫 차 세척 29.7초, 두 번째 차 세척 32.3초를 실제 시간으로 확인했다. 작업자 26명 고용 뒤 엔진 공정 접근이 GuardCollider에 막혀 106.0초에 종료됐다. 로봇팔 배치와 완성차 출고는 미검증이다. Play 종료 후 기존 세이브와 ProcessAuthoringV46 편집 상태가 복구됐다. [2배속 로그](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash cone and forklift planning/2x final performance.log>) · [세척 근접 화면](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Wash cone and forklift planning/Wash detail B.png>)

### 2026-12-03 · 2배속 초반 FPS와 이어지는 생산 시험

815×387 Game 뷰, 프로파일러 끔, MCP 시험 중 일시 분리 조건에서 Car_Factory 3의 첫 1초는 47 FPS였고 작업자 26명 고용을 마쳤다. Play 진입 지연 중 MCP 도구 목록 재등록 콜백 466ms를 계측했다. 세척 준비는 같은 4,210개 샘플로 479~519ms에서 100~106ms로 단축했다. 지게차 도착점 선검사와 재시도 간격을 보완한 뒤에도 최종 실행 약 44초에 1.09초 프레임으로 중단했다. 로봇팔 배치와 출고는 미검증이다. [2배속 시운전](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-02/Accelerated factory progression/Startup performance/2x end-to-end/Factory Play.log>)

### 2026-12-03 · 공정 테스트 화면과 초반 프레임 진단

ProcessAuthoringV46 Play의 Game 패널에서 공정·차종·작업 주체, 재생과 상태를 조작한다. 체결 데이터 편집창은 배치·IK·저장을 담당하고 Game 선택을 공유한다. Car_Factory 3의 2배속 초반 1초는 3→7→11 FPS로 개선됐으며 30 FPS 제한에서 중단했다. 초기 Unity 메인 스레드 작업은 추가 진단 대상이다. [체결 도구 화면](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-03/Process authoring controls>) · [초반 FPS 원본 로그](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-02/Accelerated factory progression/Startup performance>)

### 2026-12-02 · R3 은색 링 웨이트 스키닝

기존 RobotArm_6000_R3_B.blend의 tripo_part_11에 손목과 흡착판 가중치를 추가했다. 181은 기본, 196은 앞문 접근 자세, 212는 앞바퀴 전진 검토다. ProcessAuthoringV46의 A V7 세 공정은 기존 IK와 은색 링을 공유하며 별도 고무 연결부를 제거했다. 집기 접근 굽힘을 88도로 제한했고 1배속에서 세 공정 3회 체결 및 차량 전진을 확인했다. [Blender 뷰포트와 Unity 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-12-02/R3 weighted wrist>)

### 2026-12-02 · R3 손목 연결부

ProcessAuthoringV46의 오른쪽 앞문과 양쪽 앞바퀴에 주황색 손목과 은색 링에 각각 고정되는 고무 메시를 적용했다. 170정점·336삼각형이며 기존 관절과 체결 로직을 사용한다. A V7 1배속에서 세 공정 모두 3회 체결 후 차량이 전진했고, 649개 샘플에서 연결부의 자체 교차나 차체·대상 부품과의 교차가 없었다. [Unity 캡처와 검사](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-02/R3 wrist connection>)

### 2026-12-01 · R3 회전 흡착판과 변형 손목 연결부

ProcessAuthoringV46의 A V7 오른쪽 앞문과 양쪽 앞바퀴에 회전 흡착판과 고무 슬리브를 적용했다. 베이스는 피트 이전 좌표를 사용한다. 왼쪽 앞바퀴는 75mm 손목 스트로크와 정차점 보정으로 도달한다. 저장본 1배속에서 세 공정 모두 3회 체결과 차량 전진을 확인했다. 715개 메시 샘플에서 팔·흡착판·슬리브와 공정 대상 부품 및 차체의 교차는 없었으며 운반 부품과 차체 또는 대차 사이 교차는 남았다. [집기·운반·체결 캡처와 검사](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-12-01/R3 articulated suction>)

### 2026-11-29 · 체결 편집 씬의 Blender R3

ProcessAuthoringV46의 26공정에 Blender R3 모델과 관절을 적용했다. 씬 전용 프리팹은 Robot_6000_R3_Authoring에 있다. 팔꿈치 180° 기본 자세와 기존 체결 판정을 유지하고, 엔진과 오른쪽 앞바퀴의 설치 위치를 맞췄다. A V7 오른쪽 문·엔진·오른쪽 앞바퀴는 각각 세 번 체결해 완료했다. 다른 공정의 체결 동작은 개별 검증 대상이다.


### 2026-11-26 · 공용 R3 규격과 제어반

편집 씬과 메인 일반 플레이의 26공정에서 단일 R3 0.74649배와 메인 원본 받침을 공유한다. 편집 공정의 오른쪽 뒤에 한 제어반을 두고 네 면을 U 바로 표시했다. 메인 F 투자 패널이 고용·구매를 담당한다. 기존 체결 데이터와 초기·후속 초안은 별도로 보존했다. [공정 배치와 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-26/Unified R3 and process cells/R3 공용 규격과 공정 제어반.md>)

### 2026-11-26 · V46 공정 편집 씬과 R3 높이

`Open Workbench`는 `ProcessAuthoringV46.unity`를 열고 A V7을 기본으로 쓴다. 26공정 R3, 27개 실제 부품, 대차·가이드·HMI·주유 자산을 연결했다. 26대의 R3는 같은 설치점에서 이전 팔의 상단 높이로 균일 축소했다. 축소 후 오른쪽 문·엔진 R3와 오른쪽 문 작업자가 실제 체결했다. 기존 씬과 미저장 초안은 복구할 수 있다. [V46 공정 편집 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-26/V46 process authoring/V46 공정 편집 씬 검증.md>)

### 2026-11-26 · V46 창고 랙 입출고와 공정 편집 준비

전용 셔터 앞부터 입출고 두 대가 각자 움직이고 공유 통로는 기존 안전 예약을 사용한다. 레일 288개를 표시하고 실제 포크 상면 기준으로 상자를 싣는다. 일반 Play에서 1층 Storage 13 인출과 2층 Storage 14 입고를 같은 상자 ID로 확인했다. 공정 편집 씬은 오른쪽 문 로봇팔을 선택한 Edit Mode로 열었고 기존 미저장 초안을 보존했다. [Unity Play와 공정 편집 준비](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-26/Warehouse rack transfers/창고 입출고 및 공정 편집 준비.md>)

### 2026-11-26 · V46 북측 독립 승강과 대차 보충

드랍리프트는 행거 해제 후 하강하며 차량과 대차 후미가 이탈할 때까지 아래에서 기다립니다. 메인만 상부 복귀 후 옆 승강기가 빈 대차 한 장을 올려 이송하고 셔터를 닫습니다. 연속 두 사이클과 대기 주문 0건에서의 보충은 [실제 Play와 Blender 정본](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-11-26/Factory v46 - Independent dolly supply/v46 북측 독립 승강과 대차 보충.md>)에 기록했습니다.

### 2026-11-26 · V46 수평 개폐와 텔레스코픽 행거

두 층의 공용 곡선 턱은 각 420mm 수평 이동합니다. 차체 접촉 슈 상면에는 검정 고무를 적용했고, 중앙 슬리브가 검사 480mm와 도크 320mm를 별도로 움직입니다. 2층에서 대차 안착 후 열고 빈 상태로 올린 뒤 닫아 복귀합니다. [Unity Play 결과와 Blender 정본](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-11-26/Factory v46 - Sliding hanger lifts/v46 수평 개폐와 텔레스코픽 행거 검증.md>)

### 2026-11-26 · 북측 대차 공급과 검사 행거 정리

Blender 기준 씬에서 R2 지하 회전판과 관련 안내물을 철거하고 주 드랍리프트의 5.42×3.80m 개구부를 기존 슬랩으로 복구했다. 정상 신규 주문 #17이 우측 닫힌 덮개 밑 대차 준비→수평 이송 4.900m→상부 인계→1층 라인 투입을 완료했다. 네 셔터의 반사 회색 강재와 안전제일 표식 방향을 갱신하고 충돌판과 부모 역할을 묶었다. 1층 중앙 I 레일·기둥·횡보를 유지하며 이전 바깥 가이드 2개와 받침 6개를 제거했다. 검사 턱의 축·차체 네 접점은 유지하며 핀·부싱, 25개 메시, 공용 U가드 14개를 발행했다. 바퀴 검사 접촉 패드, 가공강 샤프트 및 작은 체결부의 공유 컬러·노멀을 갱신했다. [북측 실제 Play와 네 셔터](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-25/North drop and shutter refinement/북측 대차 공급 및 셔터 검증.md>) · [Blender 정본과 발행 절차](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-11-25/Factory v46 - Inspection hanger and shutter refinements/검사 행거와 셔터 부분 발행.md>)


### 2026-11-25 · v46 대차와 셔틀 피트 마감

세 셔틀 피트에 기존 차콜 압연강·프레스 강판을 재사용했고 A V7 대차에 공유 PBR 아틀라스를 적용했다. 2층 가이드롤러를 레일에 맞추고, 같은 레일 단면을 1층 검사 행거에 연결했다. 일반 Play에서 롤러 높이 변화 0mm, 하부 턱 승강 480mm, Receiver03 대차 바닥과 받침의 높이 차 0mm를 기록했다. [Blender 작업본 및 부분 발행](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-11-25/Factory v46 - Dolly and below-floor finishes/대차 및 피트 마감 발행.md>) · [Unity Play 전후](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-11-25/Factory v46 - Dolly and below-floor finishes/Review/셔틀 피트 전후.png>)


### 2026-11-25 · Blender 기준 v46 설비 외장과 Receiver03 인수대

Blender 기준 씬에 컴팩트 U자 안전바 26개와 충돌판 26개, HMI 통로 정렬, H보 코프 이음 및 설비 UV·재질 수정을 반영했다. Blender 소스와 같은 Return01·Receiver03·Return07의 `안전제일` 표식이 실제 수평 덮개 두 장을 따라 갈라진다. Receiver03의 개방형 받침이 0.770m 올라 대차와 차량을 인계하며, 대차가 개구부에서 139mm 벗어나고 받침이 내려간 뒤 덮개가 닫혔다. Return07 벨트 끝면을 기존 정점으로 보강했다. [Receiver03 동작·정본과 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-25/Receiver03 및 셔터 표식/Receiver03 작업 및 검증.md>) · [Blender 설비 검토와 부분 발행](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-11-25/Factory v46 - Safety guards and equipment finish/검토 및 부분 발행.md>)


### 2026-11-25 · Blender 기준 v46 검사 이송과 로봇 접촉

`Factory_Simulation_Blender_V46.unity`에서 Return01·07 덮개가 양쪽으로 수평 이동하며, 행거가 대차에서 차량을 들어 시험 벨트에 놓고 다시 다음 대차에 내린다. 상부 행거는 중복 열린 자세를 정리하고 실제 좌우 피벗을 연결했다. 최종 4배속 Play에서 로봇 8대가 실제 집기·안착·체결을 완료했고 안착 전 타격은 0회였다. 같은 실행에서 최소 차량 간격 8.150m와 출고 3대를 확인했다. 엔진 레디 슬롯의 프레스판 간격은 20.84mm에서 0mm로 줄었다. [실제 동작과 로봇별 측정](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-25/검사 설비 및 로봇 동작/장비와 로봇 실제 검증.md>)


### 2026-11-25 · Blender 원본 기준 Unity v46 시뮬레이션

`Factory_Simulation_Blender_V46.unity`를 열고 Play하면 Blender에서 가져온 공장에 A V7 생산·검사·출고와 창고 물류가 가동한다. `V`로 관전과 작업 시점, `-`·`=`로 배속을 바꾼다. 짧은 4배속 검증에서 신규 #17의 상부 투입과 라인 안착, 재공품 #1·#2의 주유와 실제 셔터 출고, 창고 입고·인출, Return01·Return07 개폐를 확인했다. 기존 두 Unity 씬의 파일 해시와 Play 전후 게임 저장 키를 비교했다. [실행 및 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-25/Blender 원본 기준 시뮬레이션/실행 및 검증.md>)


### 2026-11-24 · Unity v46 연속 생산 시뮬레이션

`Factory_Simulation_V46.unity`를 열어 Play하면 A V7 재공품 16대와 2층 대기 차체 8개, 사람·로봇이 섞인 26개 공정으로 가동한다. 실제 투입과 세척·조립·검사·주유·출고, 창고 상자 입출고 및 불합격차 야드 운반이 기존 운영 경로를 사용한다. `V`로 관전 시점을 바꾸고 `−`·`=`로 배속을 조정한다. 저장은 Play 세션에 격리되고 정산 팝업 없이 다음 날로 이어진다. 최종 4배속 Play 관찰에서 재공품 12대의 실제 출고와 풀 반환, 불합격차 지게차 운반 1회, 랙 입고 1개·인출 2개를 확인했다. 새 주문 #17–#23은 실제 투입됐고 #17–#22가 100% 세척과 부품 체결을 진행했다. 별도 8배속 추적에서는 신규 #17이 일반 투입→100% 세척→부품 26개 체결→검사·주유→셔터 출고·풀 반환까지 완료했다. 현실 258.15초였다. 뒤이은 #18과 #19는 종료 시 각각 20개, 18개 부품을 체결했다. 저장 키와 종료 시 타임스케일을 확인했다. [사용법·가동 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-24/v46 시뮬레이션/04 가동 검증/실행 및 검증.md>) · [Play 로그](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-24/v46 시뮬레이션/04 가동 검증/v46 Play 검증.log>)


### 2026-11-24 · Unity v46 Return07 수평 셔터

시뮬레이션 Return07의 두 아연도금 슬랫 셔터가 양옆 카세트로 수평 이동한다. 실제 Play에서 셔터 선단 1.272m 이동, 높이 변화 0mm, 닫힘·열림·재닫힘 바닥 판정 25/0/25 및 대차 8.30m 회송·재결합을 확인했다. 후속 Blender 편집은 전체 공장 작업 파일을 열고 전용 재적용 메뉴로 Return07만 갱신한다. [작업 원본과 재적용](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Blender/2026-11-24/Factory v46 - Return07 sliding shutter/작업 및 재적용.md>)

### 2026-11-24 · Unity v46 시뮬레이션 성능

동일한 GameView 가동 구간에서 1배속 10.00 → 37.65 FPS, 4배속 1.97 → 24.75 FPS를 기록했다. P95는 각각 1,115.30 → 31.00ms와 3,714.32 → 89.22ms였다. 양쪽 배속에서 실제 셔터 통과와 풀 반환 4대를 확인했다. [실측 성능과 검증](<C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/Unity Review/2026-11-24/v46 시뮬레이션/05 성능 프로파일/성능 검증.md>)

### 2026-11-24 · Unity v46 자동 세척과 단일차 생산

`Car_Factory 3`에서 뒤집힌 주 슬래브 충돌면을 교정하고 인피드와 재고 사이 실측 정차점 x≈51m에 자동 세척을 배정했다. 차체의 실제 정차와 발판·캡슐·분사 시야를 확인하고, 고용자가 인수할 수 있는 차를 일반 도크에서 제한한다. 손 IK가 실제 평가되기 전에 집기 시간 초과로 취소되지 않으며 평가가 진행되지 않을 때는 실제 시간 제한으로 해제한다. 정상 주문 1대와 26개 공정 고용, 4배속, 창고 상자 입출고 스케줄러만 일시정지한 QA에서 동일 A V7 차체의 전체 세척→26공정→검사→주유→1,600원 정산→열린 출고 셔터 통과를 확인했다. 별도의 4배속 일반 주문 2대에서는 창고 스케줄러를 켠 상태로 각 차의 정차 후 연속 100% 세척을 확인했다. 두 검증에서 일반·QA 저장 키 모두 동일했다. [검증과 경계](DEV_HISTORY_LOG.md#2026-11-24--unity-v46-자동-세척과-단일차-생산)

### 2026-11-24 · Unity v46 입고 설비·창고 물류·환경 재질

`Car_Factory 3`의 상부 행거 4대는 대기 차체를 실제 요청 차량에 인계하고 빈 상태로 복귀한다. 메인 씬에서 셔틀·양쪽 승강기·좌우 턱·새들과 검사 뒤 주유·출고를 확인했다. 독립 구간에서 2대 이상 동시 주행 1,083프레임 및 3대 동시 주행 33프레임, 랙 2입고·2인출, 미완성차 야드 운반까지 확인했다. 남쪽 깊은 랙 120번 슬롯에서 같은 상자를 실은 채 서쪽 통로로 후진 선회하고 출고 셔터를 통과했다. v46 재질 22개 복원과 재실행 변경 0개를 확인했다. [검증과 경계](DEV_HISTORY_LOG.md#2026-11-24--unity-v46-입고-설비창고-물류환경-재질)

### 2026-11-23 · 기본 A V7 조립 공정 보정

`Car_Factory 3` 기본 차종 `SM_A_10K`가 `Car_A_V7_FittedProduction.prefab`을 사용한다. 26개 공정의 양손·로봇 접촉점과 작업 위치를 실제 메시 및 메인 씬 충돌체 기준으로 맞췄다. 실제 씬 복제본에서 작업자·로봇 52조합을 Low 0.50m/s와 High 1.00m/s에서 각각 검증했다. 공정 편집 창 **차종** 탭에 접촉점, 집기 슬롯, 대기 위치, 경로와 보정값이 있다. 상세와 복구 기준은 [부품 잡기 이슈](개발관리/이슈/process-authoring/issues/02-actor-grip-targets.md)와 [사용법](개발관리/이슈/process-authoring/usage.md)을 참고한다.


### 2026-11-23 · Unity 메인 씬 v46 공장 이관

`Car_Factory 3`에 v46 작업장과 제어를 저장했다. 기존 조립·세척·진행도 위에서 2층 차체 하강, 대차 회송, 검사 01–05, 07 하강 뒤 주유·출고, 미완성차 분기 운반이 동작한다. 창고 랙은 2×3 배치, 3개 높이의 실제 슬롯 144개이며 지게차는 입고·출고·차량 공용 각 1대다. Play에서 첫날 망치 투입과 정산, 완성차 주유·셔터 출고, 미완성차 북쪽 야드 운반, 대표 랙의 실물 입고·출고를 확인했다. 상세 검증과 경계는 [개발 이력](DEV_HISTORY_LOG.md#2026-11-23--unity-메인-씬-v46-랙승강기검사-적용)을 참고한다.

### 2026-11-22 · Unity 완성 지게차 외형 적용

`Car_Factory 3`의 중간 운반과 입·출고 공용 지게차 원본에 최종 `Forklift_Production` 외형을 적용했다. 씬 재로드 후 차체 콜라이더 크기, 조향·바퀴 회전, 화물과 포크 승강 및 스윕을 확인했다. 전체 배송 Play 검증과 복구 정보는 [지게차 이슈](개발관리/이슈/factory-systems/issues/18-external-transfer-persistent-forklifts.md)에 있다.

### 2026-11-22 · Unity 공장 로봇 R3 외형 적용

`Car_Factory 3` 공정 로봇 26대에 R3 외형을 연결했다. NewTripo 12대와 레거시 14대는 각각 기존 작업 프리팹을 복제한 R3 프리팹을 사용한다. Unity 재로드 후 기존 공정 참조, IK 설정과 대기·부품 위치 표본 궤적이 같았다. 손목 파트 4·7·11·12를 지정 원본 기준으로 재정렬했고 `Rig_End`에서 프레스판 표면까지 최대 0.003 mm였다. 공정 편집 씬은 자체 복제 데이터로 저장되어 별도 반영이 필요하다. 전체 생산 Play 및 외형 간섭 확인과 복구 경로는 [로봇 외형 이슈](개발관리/이슈/robot-arm/issues/01-new-visual-preserved-control.md)를 따른다.


### 2026-11-20 · Blender v44 출고 대차 수평 복귀

`FactoryInterior_Review/Factory_Warehouse_v44_Review.blend`에서 01 출고 하강 후 대차가 고정 롤러를 따라 측면 개구로 들어가고 차폐문 뒤에서 숨는다. 빈 테이블은 독립 복귀한다. 01·03·04만 표현하고 v43을 보관했다. 2층 데크 메시와 기존 씬 자산을 유지했다.

### 2026-11-20 · Blender v43 보이는 대차 회수와 2층 데크

`FactoryInterior_Review/Factory_Warehouse_v43_Review.blend`은 출고 하강(01), 메인 리프트 하부(03), 측면 승강(04)만 모델링했다. 02 지하 구간은 v42에 보관했다. v43 프레임 688·705에서 대차가 슬래브 뒤에서 숨고 나타난다. `Dolly Return | Visible 01 03 04` 씬과 출고 뷰포트를 참고한다. 곡선·직선 데크 마감과 엔진·콕핏도 통합했다. 별도 `Factory_Cell_Control_SmartMesh_PBR.glb`는 검토용 제어 설비 소품이다. Blender 재임포트 정점 5,549개, 높이 1.70m, 바닥 피벗을 확인했다.

### 2026-11-20 · Blender v42 곡선 행거와 지하 대차 복귀

별도 `FactoryInterior_Review/Factory_Warehouse_v42_Review.blend`에 사용자 사진의 황색 곡선 행거와 회색 고정 포털, 황색 승강 이송부를 반영했다. 주 리프트·생산 배출부 슬래브를 절개했고 측면 리프트 샤프트를 지하 복귀선과 연결했다. `Dolly Return | Subfloor Cutaway` 씬에서 프레임 673~988의 동일 대차 복귀를 확인한다. v41과 Unity는 보존했다.

### 2026-11-20 · Blender v41 리프트 샤프트와 설비 상세

별도 검토 파일 `FactoryInterior_Review/Factory_Warehouse_v41_Review.blend`에 측면 리프트 하부 개구·상부 랜딩·보강 롤러·트윈 트롤리를 통합했다. v40 인계 타이밍은 그대로다. 프레임 38과 72에서 개구와 대차 이송을 볼 수 있다. 현장용 제어함과 차량 엔진·대시보드 외관을 바꿨다. v40 및 Unity 씬은 보존했다.

### 2026-11-20 · Blender v40 평탄 반입 레일 및 측면 돌리 승강

별도 검토 파일 `FactoryInterior_Review/Factory_Warehouse_v40_Review.blend`에 평탄한 2층 반입·반환 레일, 9행거, 곡선 하부 점검 데크와 두 리프트를 묶었다. 프레임 57·82·101·111·141·190에서 같은 빈 돌리 상승, 횡이송, 차체 안착, 죠 개방, 빈 행거 복귀, 1층 도착을 확인한다. v39와 Unity 씬은 보존했다. Check.json과 GIF에 검토 근거가 있다.

### 2026-11-20 · Blender v39 북측 2층 차체 반입

별도 검토 파일 `FactoryInterior_Review/Factory_Warehouse_v39_Review.blend`에 서벽 차체 반입·빈 행거 반환, 북측 U턴, 1층 서향 리프트와 26개 바닥 설치 로봇·황색 안전 프레임을 묶었다. v38 및 Unity 씬은 변경하지 않았다. 타임라인 1·52·67·113 프레임에서 상부 대기, 돌리 안착, 서향 출발, 리프트 복귀를 확인할 수 있다. 검토 폴더의 Check.json과 뷰포트를 참고한다.

### 2026-11-20 · Blender v38 로봇 크기와 생산차 조립 단계

작업공간 `FactoryInterior_Review/Factory_Warehouse_v38_Review.blend`을 저장했다. 구형 팔과 비교해 v37 받침이 넓게 보이던 원인을 측정했다. v38 로봇 26개를 전체 비율대로 70% 축소했고 장착 높이 z0.560m를 유지했다. Unity 생산차의 실제 FBX·돌리·정차 위치를 사용한 조립 스냅샷 26개는 레이어 15/10/1개로 확인한다. 공통 바닥 받침을 추가해 팔 하단과 바닥을 연결하고, 0.50m 간격 휠 팔 두 쌍은 조립 레이어별 교대로 확인한다. v37 원본과 Unity는 보존했다.

### 2026-11-19 · Blender v37 작업자 시점 아트 패스

작업공간 `FactoryInterior_Review/Factory_Warehouse_v37_Review.blend`을 저장했다. 사용자 제공 공장 사진 두 장을 참고해 실내 실링 콘크리트, 회색 H기둥과 흑연색 트러스, 기둥 설비와 부품 카트를 조정했다. 기존 v36 창고 5열·보행로·횡단보도·채광창을 보존했다. 1.70m 눈높이 수평 4방향과 상세 뷰포트 및 검사 JSON을 같은 폴더에 보관했다.

### 2026-11-19 · Blender v36 고창 간격·직선 조명·창고 동선

작업공간 `FactoryInterior_Review/Factory_Warehouse_v36_Review.blend`에 별도 검토본을 저장했다. 동서 고창 16개의 간격을 1.20m, 세로 멀리언을 창당 2개로 맞췄다. 컨베이어 양쪽에 모듈형 직선 등기구를 설치하고 레일·퍼린 행거·분기 전선을 추가했다. 벽 골판만 0.78m 반복 텍스처로 넓혔고 v35 천장과 입고장은 보존했다. 창고 5열 22개 랙에 220자리, 주 작업 통로 5.836~6.016m를 확보하고 보행로와 횡단보도 3개를 정리했다. 동일 1.70m 눈높이의 4방향 및 상세 뷰포트를 같은 폴더에 보관했다.

### 2026-11-19 · Blender v35 랙·고창·컨베이어 조명

작업공간 `FactoryInterior_Review/Factory_Warehouse_v35_Review.blend`을 저장했다. 창고 2팔레트 폭 독립 5단 랙을 본열 5+5개와 후열 2개로 설치했다. 120개 자리, 적재 102개, 본열 사이 5.606m, 새 후열 칸 사이 5.216m다. 남서쪽에 같은 제품군 1~5단 샘플과 에셋을 보관했다. 동서 고창 16개, 기둥 받침 21개, 컨베이어 양쪽 조명을 검토했다. 동일 눈높이 1.70m의 수평 4방향 뷰포트와 상세 뷰포트를 같은 폴더에 보관했다. Unity 적용과 지게차 실주행 검증은 남아 있다.

### 2026-11-19 · Blender v34 박공지붕과 측면 채광

작업공간 `FactoryInterior_Review/Factory_Warehouse_v34_Review.blend`을 별도로 저장했다. 처마 14.03m·용마루 23.0m 단일 박공지붕과 사면 이음부, 2.8m 정사각 채광창 20개, 기존 기둥 21개에 연결된 H형강 프레임 7개를 확인했다. 동·서 고창을 높이 4.25m로 키웠다. 남북은 2.76m다. 채광과 그늘의 Cycles 표본, 실제 Blender 뷰포트, 기하 검사 JSON을 같은 폴더에 보관했다. v33 입고장·도크·차선과 Unity 런타임은 변경 범위 밖이다.

### 2026-11-19 · Blender v33 창고 외부와 지게차 도색

작업공간 `FactoryInterior_Review/Factory_Warehouse_v33_Review.blend`에 북측 창고 콘크리트 하역장, 아스팔트 연결로, 외곽 울타리·조명·산업 배경을 추가했다. 원래 셔터 프레임 두 개의 막힌 속만 비우고 셔터 피벗·닫힌 배치를 보존했다. 바닥 표본 27개와 개방 도크 표본 12개를 확인했다. 작업공간 뷰포트에서는 촬영할 때만 두 셔터를 4.5m 올렸다.

같은 검토본에서 `Forklift lane edge 05/06` 도색을 직선과 접선 연결 원호로 정리했다. 두 오브젝트의 폭과 진입부 끝점을 유지하고 면 826→224개를 확인했다. v32와 차량 출고장은 보존했고 Unity에 적용하지 않았다.

### 2026-11-19 · Blender v32 공장 검토본

작업공간 `FactoryInterior_Review/Factory_Warehouse_v32_Review.blend`을 별도로 저장했다. 남측 정문 헤더를 연속 벽체에 합치고 본관 하부 창 14개를 막았다. Outliner의 Walls ▸ North Wall ▸ Windows 아래에서 창틀·유리 부모를 확인할 수 있다. 위에서 보이지 않는 천장 면은 그림자 광선을 차단한다. 폭 0.82m 채광 줄 6개의 양방향 지오메트리를 확인했고, Cycles 재열기 표본에서 슬롯 아래가 양옆 밝은 그림자보다 11.28배 밝았다.

공유 I형 기둥 21개와 지붕 철골, 반복 트레이 가로대 186개를 정리하고, 텍스처 수납·안전망과 연료소를 통합했다. 같은 고정 환경 범위에서 모디파이어 평가 삼각형 624,570→330,592를 확인했다. v31과 Unity는 유지했다. 검토본과 뷰포트·검증 자료는 작업공간에 보관했다.

### 2026-11-19 · Blender v31 공장 검토본

작업공간 `FactoryInterior_Review/Factory_Warehouse_v31_Review.blend`에 지붕·후면 벽·바닥·공정·창고를 합쳤다. 실제 채광 슬롯 2줄, 지붕 트러스 14개와 두 줄 LED 팬던트 16개를 구성했다. 천장 면은 아래에서 보이며 위에서 공장 내부를 확인할 수 있다. 후면 헤더는 연속 패널에 통합하고 창과 사인 간격을 양쪽 0.25m로 맞췄다. 창·프레임·유리와 HVAC에 영어 부모를 추가했다.

`Factory_Warehouse_v31_Audit.json`에서 이동 모델·컨베이어·작업자·분사 효과를 제외한 평가 메시를 비교했다. v30 지붕 표시 기준 690,544에서 v31 624,570 삼각형으로 감소했다. 다음 최적화 후보는 텍스트 표지와 반복 토트·케이블 트레이 부품이다. v30과 Unity는 보존했다.

### 2026-11-18 · 공장 메시 외향면 복구와 지게차 주경로 재사용

`Factory Interior v29`의 닫힌 메시 요소 4,870개(삼각형 502,760개) 외향면을 복구했다. Unity FBX 임포트 후처리 20개 원본의 메시 서브에셋 827개와 파생 메시 에셋 41개에 적용했다. 재임포트 후 메시 1,412개·삼각형 802,275개·닫힌 요소 8,899개를 확인했고, 반전으로 판정된 요소는 0개다. 열린 면 등 판정 제외 요소 7,642개와 씬 직렬화 참조를 보존했다. 대표 랙을 Scene View에서 확인했다. Play·빌드는 실행하지 않았다.

지게차는 기존 주경로 스플라인을 재사용하고 선택한 경로에만 화물 포함 sweep과 구역 소유권 검사를 한다. 주행 중 장애물을 만나면 경로와 예약을 유지한 채 정지하고 안전해지면 재개한다. Edit 어셈블리와 경로 smoke를 확인했고 실제 4+1 동시 주행과 하역·성능 확인은 남았다. [24번 이슈](개발관리/이슈/factory-systems/24-warehouse-fleet-and-navigation.md)

### 2026-11-18 · 외향면 세척 로직 적용·사용자 지시로 검증 미실시

사용자 최신 지시로 GPU 재현 승인 대기는 취소됐고 외부만 dirty/wash·내부 원색 유지 로직2파일을 적용했다. BuildCells는 dot(hitNormal,worldPoint−carBoundsWorldCenter)>.005 조건으로 inward cell을 wash/coverage에서 제외하고, shader는 기존 depth4cm에 normal alignment≥.5를 더해 반대 inner projection을 배제한다. SO 값은 유지했다. 이는 휴리스틱이며 깊은 오목 외부면·잘못된 normal·외향 내부면까지 완벽 분류를 보장하지 않는다. 사용자의 테스트 금지에 따라 Play·test car·fixture·테스트·컴파일 검사는 실행하지 않았다. 적용 후 검증 PASS를 주장하지 않는다. backup wash_exterior_before_20261118, 적용 C# SHA01DA68D46BBD36CAB983BA776D3A28BAC5AFF21A1B6B424556397E78E0947FC4/shader SHA325ADE25009E48FB58FDA4985369DE2DBB3D206E08D76B5AEF9E68919A55D399. Graphify update는 uv canonicalize 오류다. 139 면 방향은 후속 창고 메시 작업에서 복구했다.

[후면 진단](임시/WASH_REAR_BROWN_DIAGNOSIS_2026-11-18.md): 실제 사용자 pose의 camera center는 floor BodySurface triangle1849를 맞혔지만 shader pixel1899 dirty cell은 roof에1.128m 위로 대응했다(다른표본1.298/1.161m). 공용5면 projection의 depth alias가 확인됐다. depth plane RGBAFloat/4cm discriminator shader와 WashGun-selected helper를 적용·compile0했다. read-only runtime component attached/SceneGizmos=true/shader supported=true/48slots/console errors0을 확인했으나 실제 GPU 같은pose 재현은 미완료다. CarPool.Get/loop.Stamp의 차량·세척상태 생성은 automatic review가 승인범위 초과로 거절했고 우회하지 않았다. 당시 GPU 재현은 미완료였고 이후 사용자 테스트 금지로 승인 대기는 취소됐다. 기존 Gizmo 누락은 WashGun선택과 vehicle/loop-only, Scene/Game Gizmos=false가 겹쳤다. 사용자 승인 Scene Gizmos=true를 유지하고 원래 pose·mask snapshot을 보존했다.

[전체 hierarchy map](임시/WHOLE_SCENE_HIERARCHY_MAP_2026-11-18.md): 승인된8 hierarchy 이동(파생4+랙4)을 적용·씬 저장했다. WarehouseRackLayout 존재/4racks·각LOD2/한글명0이며 protected legacy Find 경로는 유지했다. backup Assets/Scenes/CarFactory_PreHierarchy_20261118.unity와 whole_scene_hierarchy_audit_20261118/hierarchy_rollback_20261118_110246_381.json을 보존했다. 전체prefab merge가 완료된 것은 아니다. 이번 후면 QA 전 사용자 원래 Play의 정상 Stop에서 앱 자동저장으로 main JSON의 day.hour만 바뀌었고 다른 필드는 동일했다. assistant main Set/Delete/Save나 강제복원은 없었다. 이 run을 main hash 동일/전체world원복으로 주장하지 않는다. 빈 QA Play를 종료하고 QA키만 원문 복원했다. mainMatchesPostLive=true(사용자 정상Stop 이후 day.hour 상태 기준)/QA 비교true, Edit·저장 clean/timeScale1/temp=false/SceneGizmos=true/console errors0이다. GPU 재현 추가승인 대기는 사용자 최신 테스트 금지로 취소됐으며 Graphify update는 uv canonicalize 오류로 실패했다.

### 2026-11-18 · 지게차 경로 단순화 검토·geometry/물총 진행

[경로 계산 설명](임시/FORKLIFT_PATH_PIPELINE_REVIEW_2026-11-18.md)은 현재 A*·중첩 sweep 계산과 지연 원인, 부분 broadphase 개선을 설명한다. broadphase compile0/동일1300비교 차이0이지만 긴 동기 planner query가 남아 성능 해결 완료가 아니다. incremental2~4ms/frame scheduler 계획은 사용자 최신 방향으로 취소·미적용이다. 다음은 저작한 일방통행 Bezier 주경로+짧은 dock curve+화물 포함 전방 검사+교차로 예약+우선 대기 방식의 프로토타입 검토다. local NavMesh는 넓은 구역의 선택적 국소 우회 후보로만 검토하며 구현 확정이 아니다. [24번](개발관리/이슈/factory-systems/24-warehouse-fleet-and-navigation.md)은 open이다.

[창고 구조 감사](임시/WAREHOUSE_STRUCTURE_AUDIT_2026-11-18.md)의 .003/095 결합·벽 cut·two four-pane windows·099 rack2/4·rack03 v2·Ceiling1054parts를 적용했다. rack03은3submesh/3materials/1428tri/bounds동일,LOD0 21→19·기존3collider child를 보존했다. 실제문4.5m 개방에서 leaf/slats/inset 동일이동과 외부노출·darkplate없음을 확인했다. 물총 실제 eligible cell 캐시/선택 Gizmo·별도 initial-emission guide와 broadphase는 적용·컴파일0이며 SO세척값을 유지했다. 실제 물총1회 Spray는5440cells/contact=true/clean changed217=debug eligible217 동일을 확인했다. 판정·SO튜닝 변경 없이 actual cached local cells만 정확표시하며 particle initial guide는 별도다. 사용자는 Play/Scene Gizmos에서 runtime vehicle을 선택해 실제cells를, Player loop를 선택해 particle guide를 확인한다. 최종 cleanup: Play 종료/Edit·씬 저장완료 clean/timeScale1/console errors0/temp=false, 임시 카메라 제거. QA pref만 pre-run 원문으로 복원했고 main+QA 전후 비교 true다. 적용 전 backup Assets/Scenes/CarFactory_PreStructure_20261118.unity를 보존했다. 최종 Graphify 갱신은 fleet 담당이며 결과는 별도다. 아래11/17 대표 동시 작업 QA는 기존 회귀 baseline으로 보존하며 새 경로 방식 완료를 뜻하지 않는다.

### 2026-11-17 · 창고 4+1 fleet·대표 동시 작업 검증

[24번 명세·계획](개발관리/이슈/factory-systems/24-warehouse-fleet-and-navigation.md)은 open이다. 현행은 전역 FIFO/창고 전체 직렬 점유를 제거한 동시 resource 예약이다. S_A(lower)/S_B(upper)의 E/W lane·dock bundle, 별도 VehicleP와 W/E yard·문·hub/spine T를 원자 set으로 예약하며 좁은 충돌 구간만 대기한다. home에서 가능한 대체 작업을 고르고 ingress T 이탈 시 T 해제/S 유지, egress 우선 grant→실제 S 이탈 해제→검증된 home 정지 뒤 T 해제를 지킨다. 실제 Drive만 guard하고 사전 ticket reachability는 geometric이며 full physics/peer/cargo 검사는 유지한다. 이전 직렬5대 QA는 과거 회귀 baseline이고 사용자 요구 완료의 근거가 아니다.

최종 fresh5x 동일 run frame1633: monitor1414/no gaps/twoBody 동시이동327frames, 입고1 home→(85,47) cargo 운반→실제 deposit 재고11→12/cargo=false와 출고1 B pickup 재고12→11→external home(110,76) cargo off를 확인했다. 대표 동시 이동·입출고 실작업 진전 PASS다. 별도 oriented run은 twoBody146frames, wait mask291→frame704 grant→실제 이동, B 외부 cargo off, A 접근 실패 뒤 home(110,88) safe retreat/release→다른 작업 진전을 확인했다. 서로 다른 run 수치를 합산하지 않는다.

east lower bypass/clear retreat와 보수 팽창 oriented resource sweep(.04/.01)을 적용했고 최종 Unity compile0이다. 차량 초기 home 배치 뒤 CompleteLineTrip의 home+stationary 검사로 SafeParked를 설정하며 physics 예외는 없다. 최종 표본 VehicleDelivery home SafeParked=true다. 과거 prepared A의 실제 pickup→북문→외부 bay(45,90)/cargo=null/dispatch busy=false/car inactive/contract settled/accepted 이벤트1회는 별도 회귀 증거이며 cash delta/FinishCallback 직접횟수는 미측정이다.

일부 도달 불가 접근은 안전 복귀·해제 후 재시도하며 전48슬롯/층·취소 경계 전수, 전체26공정, 장시간 stress, demo 별도씬 실제 주행은 미검증이다. 원본 모델·사용자 편집값·48slots/96solid rails·3층 lift/지지·영어 hierarchy를 보존한다. 명시 compactbox+actualfit R1.8/차량·미상 R3.2다. 마우스 없이 짧은5x 검증 범위이며 전체 물류 무정지 보장은 아니다.

QA키 CarFactoryTycoon.FactoryGrowth.v1.QA만 사용자 승인으로 변경·복원하고 main 실제 진행에는 쓰지 않는다. 원본 snapshot/QA 전후 raw·씬 backup은 workspace 및 기존 경로에 보존했다. 최종 cleanup 확인: 승인 QA키 SHA9336B0A248F5AA821DE50C6785DF36A0630304B86057AF72A2EA275A16B952A4 복원, main noWrite/SHA F676587C0E3A15B9FF530C54543D03B87F37115E90465AB1F5272404FFD4262D 원본 동일. Edit/clean/temp=false/timeScale1/console errors0/monitor removed다. fleet의 최종 Graphify update1회는 uv trampoline canonicalize 오류로 실패했다. Graphify는 fleet 최종 갱신 담당이며 기존 uv trampoline canonicalize 오류, git status not-worktree 오류가 있다. 빌드·커밋·푸시·Notion 없음.

### 2026-11-16 · 로봇·지게차 메시 경량화 비교

[메시 경량화 비교](개발관리/이슈/robot-arm/issues/02-mesh-optimization-comparison.md): quality 0.8 원본/파생 비교 씬 Assets/Scenes/MeshOptimizationTest.unity를 완성했다. 로봇 14,688→14,276정점/11,685→10,861tri, 지게차 19,912→19,253정점/15,791→14,481tri로 20% 목표에 미달했다. 격리 렌더와 원본/파생 IK·기존 지게차 리그 복제의 바퀴·포크 변환 표본을 확인했다. 원본 FBX 두 파일은 이전 백업과 동일하며 메인 교체는 하지 않았다. 전체 물류 Play는 미검증. 씬은 닫았고 Car_Factory 3 Edit/clean이다.


### 2026-11-16 · 신형 로봇·지게차 메시 임포트 압축

`Robot_NewTripo.fbx`와 `Forklift_Optimized.fbx`의 Mesh Compression을 Off→Low로 바꾸고 재임포트했다. Optimize Mesh polygons/vertices는 원래부터 켜져 있어 유지했다. FBX 원본은 동일하며 GUID와 모든 메시 local ID·인덱스, 로봇 12메시/14,688정점/11,685삼각형, 지게차 10메시/19,912정점/15,791삼각형이 유지됐다. 최대 위치 오차 각각 3.58e-7/3.13e-7, UV 7.69e-6/7.63e-6, 법선 성분 0.0483/0.0500이다. 두 프리팹의 메시 누락 0, 지게차 시험 씬 바퀴 4개 피벗 부모를 확인했다. 격리 로봇 프리팹 SolveStep 근거리 표본 1개 오차 1.06mm. 같은 카메라 지게차 렌더 전후 눈에 띄는 손상 없음. 로봇 Low 격리 렌더도 확인했으나 이전 이미지와 조건이 달라 동일 조건 비교는 아니다. 실제 슬롯 집기·체결 재시험과 전체 운행은 미검증이며 기존 검증 범위를 확대하지 않는다. 백업과 측정·렌더: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/mesh_import_backup_2026-11-16/`. 기존 레거시 로봇·FBX 원본·씬·코드 변경 없음. 사용자 씬 활동 중이며 본 작업에서 씬 전환·저장하지 않았다. Graphify query는 uv canonicalize 오류.

### 2026-11-16 · V7 차량 A 전환·로봇 12대 부분 적용·지게차 운전 시험 씬

[차량 V7 적용](개발관리/이슈/vehicle-blender/issues/04-v7-main-vehicle-integration.md). `Assets/Car_Factory/Models/ABC_V7/`를 `Models/Cars/ABC_V7/`로 GUID를 유지해 옮겼다. A/B Hatch/C Fastback 원본을 보존했고 B/C는 정리만 했다. A 생산 프리팹은 `Assets/@Resource/Prefabs/Vehicles/Car_A_V7_Production.prefab`. 기본 ID `SM_A_10K`는 유지하고 프로필 및 열려 있던 clean 편집 draft의 해당 prefab 참조만 바꿨다. 27개 조립 부품·새 렌더러 53개, 기존 제어·콜라이더·대차·사용자 포즈/그립/배치를 유지했다. 세척은 새 차체를 참조하며 차체 트림 사본 3개와 유리 사본 1개(6곳 사용)를 연결했다.

자연 투입 1대에서 세척 Spray API 42회로 5,440셀 coverage 1, 대시보드 부착 API와 망치 API 3회로 50/50 및 gate 해제를 확인했다. 실제 플레이어 입력 검증은 아니다. 중간 dispatch 지정·인수 임계점/repair lock까지 확인했고 새 V7의 지게차 실운반·정산·26공정 완주는 미검증이다. `vehicle_v7_allparts_static.png`는 격리 정적 전체 형상 미리보기다. 증거: `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/vehicle_v7_validation.json`, 같은 폴더의 move/prefab/bind/glass evidence 및 `vehicle_v7_washed_runtime.png`.

[기존 지게차](개발관리/이슈/factory-systems/issues/18-external-transfer-persistent-forklifts.md)는 오늘 적용된 `Forklift_Optimized`가 보급·입고 2대 모두에 이미 연결되어 중복 변경하지 않았다. 새 렌더러 각 10개·옛 렌더러 각 18개 숨김·SteelRevision 재질을 확인했다. MaterialReview는 미채택이다. 이번 재확인을 새 모델 전체 운반 경로 통과로 확대하지 않는다.

[로봇 외형 교체](개발관리/이슈/robot-arm/issues/01-new-visual-preserved-control.md)의 2026-11-22 항목에 현재 R3 적용과 검증 범위를 기록했다.

[별도 WASD 지게차 시험](개발관리/이슈/factory-systems/issues/22-forklift-driving-test.md)은 `Assets/Scenes/ForkliftDriveTest.unity`와 `Assets/@Scripts/Test/`의 새 컨트롤러 2개로 구현했다. Rear 기본/Front 설정 가능, 앞바퀴 2/3·뒤 4/6, 축간 1.835825m. Game view 선택 후 Play에서 W/S 가감속·후진, A/D 조향, 우클릭 시점, R 리셋을 사용하며 커서는 자유다. 메모리 FixedUpdate+Physics.Simulate 표본은 정지 후륜 -55°/차체 yaw0, 전진 D yaw+153.33°·후진 D -124.98°, 벽 blocked/speed0/z8.84, reset 원점/yaw0/수정 후 새 오류0이었다. 초기 kinematic 속도 쓰기 오류는 수정했고 기존 콘솔 기록은 보존했다. 실제 사람 입력·주행감·하중/경사/전복은 미검증인 kinematic 시제품이다. 증거는 workspace `forklift_drive_prep/drive_validation.json`과 `ForkliftDriveTest.png`(정적 카메라 렌더, HUD 미포함). 현재 Unity는 ForkliftDriveTest Edit/clean·배속1이다. 기존 공장 씬/물류는 변경하지 않았고 Graphify update 1회는 uv canonicalize 오류로 실패했다.

차량 QA 종료는 Edit·Car_Factory 3 clean·배속 1, QA 임시 키 원문/플래그 false 복원 확인. 일반 저장은 QA 플래그로 분리했으나 사전 스냅샷이 없어 비트 동일 비교는 하지 않았다. 이번 차량 C#·씬 저장 없음. 사용자 기존 dirty와 원본을 보존했다. Graphify query는 uv trampoline canonicalize 오류로 실패해 범위를 제한해 파일을 확인했다. 빌드·커밋·푸시·Notion 없음. 기존 `.meta` 무시 정책은 유지하며 향후 동기화 시 새 에셋 GUID를 함께 보존해야 한다.

### 2026-11-16 · 지게차 강재 재질 비교 검토본 (미채택)

사용자 요청으로 기존 외형을 보존한 별도 재질 비교본을 만들었다. `Assets/@Resource/Models/Vehicles/Forklift_MaterialReview_2026-11-16/Forklift_MetalStudy_Review.prefab`. 도장부의 작은 노멀·스무스니스 변화와 포크 전용 밝은 강재 알베도·방향성 결을 적용했다. 도장부 차이는 미세하고 포크는 기존보다 다소 밝다. 색 기반 마스크 한계가 있으며 사용자 외관 선택 전이다. 원본 Tripo 결함 노멀은 사용하지 않았다.

동일 각도·조명 Unity 비교는 `ArtSource/Props/Forklift/Forklift_MaterialReview_2026-11-16/Full_Comparison.png`, 포크 확대는 `Fork_Comparison.png`. 같은 공장 조명에서 검토 복제만 렌더한 화면으로 실제 게임 화면과 구분한다. 두 프리팹 모두 메시 10개·15,791삼각형. 새 노멀맵 NormalMap/선형, 마스크 선형, 세 재질 `_NORMALMAP` 활성 확인. 공장 지게차 렌더러 20개 중 검토 재질 사용 0, 씬 clean/Edit 확인. 기존 메인 채택·씬 저장·C# 수정·커밋·푸시·Notion 없음. 사용자 선택 후 적용 여부를 결정한다.


### 2026-11-16 · 지게차 도장강·노출 금속 재질 보정

사용자 요청으로 기존 알베도 전용 예외를 적용해 Car_Factory 3의 지게차 2대와 외형 프리팹의 재질을 수정했다. 원래 `Forklift_Albedo.mat`/`Forklift_Albedo.png`는 유지하고 같은 폴더에 `Forklift_Albedo_SteelRevision.png`, `Forklift_Mask_Body.png`, `Forklift_Mask_MastSteel.png`, 두 SteelRevision 재질을 추가했다. 노랑은 채도와 밝기를 각각 최대 18% 낮췄다. URP Lit 금속/스무스니스 맵은 노란 도장 metallic 0, smoothness 약 0.48, 차체 어두운 부위 metallic 0, smoothness 약 0.22, 마스트/포크의 어두운 부위 metallic 약 0.75, smoothness 약 0.39다. 타이어·좌석은 비금속, 기존 결함 노멀맵 미사용. 색 기반 마스크이므로 부위별 완벽한 물리 분리는 아니다.

기존 공장 커스텀 Reflection Probe를 사용했고 조명·메시·UV·리그는 변경하지 않았다. 씬의 20개 렌더러와 프리팹의 10개 렌더러 재질 매핑, URP Lit 키워드·선형 마스크·알파 입력·노멀맵 없음, 씬 저장 및 Edit 상태를 확인했다. 동일 카메라 실제 Unity 렌더 전후 `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/forklift_before_material.png` / `forklift_after_material.png`. 사용자 최종 외관 평가는 대기. 게임 운행 테스트는 이번 재질 작업 범위에 포함하지 않았다. 커밋·푸시·Notion 없음.

### 2026-11-16 · 최적화 지게차 Unity 씬 적용

`Car_Factory 3`의 보급·입고 지게차 두 대에 최적화 외형을 적용했다. 원본 렌더러를 숨기고 기존 바퀴·포크 제어점과 콜라이더를 유지하며 새 메시를 연결했다. 숨긴 블레이드 기준점을 보정해 기존 Rig 초기 승강 계산으로 새 포크가 바닥에 잠기지 않게 했다. URP Lit, 2K 알베도만, Metallic/Smoothness 0. 독립 외형 프리팹 `Assets/@Resource/Prefabs/Vehicles/Forklift_Optimized.prefab`; 모델·텍스처·재질 `Assets/@Resource/Models/Vehicles/Forklift_Optimized/`. 프리팹 자체는 외형만이며 운송 기능은 씬의 기존 리그 연결로 제공된다.

FBX 왕복 10메시/15,791tri/각 UV 확인. 씬 저장 후 재로드로 두 대 각각 새 렌더러 10개·숨긴 기존 렌더러 18개 및 부모 관계 확인. Edit PreviewScene에서 실제 FactoryLiftRig 복제 표본: 포크 +0.5m 상승 시 차체 이동 0, 주행 1m/조향 -32.8도에서 앞·뒷바퀴 회전 확인. 두 리그 초기화 전후 새 포크 위치차 0m. Unity 공장 실화면 `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/forklift_tripo_2026-11-16/Unity_Applied.png`. Play 모드, 화물 접촉 및 전체 운송 경로는 미검증. 기존 FBX 프리팹 자식 재부모화 실패 14건은 콘솔에 남았고, 씬을 재로드해 일반 복제본으로 재적용 후 관계를 확인했다. C# 수정 없음. 원본 보존, 커밋·푸시·Notion 없음. Graphify query는 uv trampoline canonicalize 오류로 실패해 해당 소스 검색으로 대체.


### 2026-11-16 · Tripo 사용자 리토폴 지게차 바퀴·마스트 수정 및 별도 최적화본

사용자의 약2.2만 정점 지게차에서 정상 **오른쪽 뒷바퀴**를 기준으로 나머지3개를 교체하고 원래 앞바퀴 크기를 유지했다. 상부 마스트를 가로막던 잘못된 면을 제거했다. Tripo 원본과 텍스처 복제본을 보존했으며 승인된2K 텍스처10크레딧(1880→1870) 외 추가 비용은 없다.

내보낸 GLB 기준 원본21,960V/16,097tri → 수정본20,502V/16,507tri → 최적화본19,895V/15,791tri. Tripo UI의21,885표시정점과 구별한다. 바퀴 교체로 수정 단계 삼각형은 늘었으며 최적화는 수정본 대비716tri(4.3%)/607V(3.0%) 감소다. 원본·수정본·최적화본의 blend/GLB와 비교 이미지·검사 JSON·작업 스크립트는 `ArtSource/Props/Forklift/Forklift_UserRetopo_2026-11-16/`에 보관했다.

원본 노멀맵의 검은 삼각형 음영을 알베도 진단으로 확인하여 수정/최적화본은 알베도1장·Metallic0·Roughness1로 저장했다.10개 메시와 바퀴/포크 분리 및UV를 유지하고 GLB왕복을 검사했다. 최종 수정본/최적화본은 game메시검사PASS이나 원래의 비다양체·겹친 면·부품근접 경고가 남는다. 최적화본은 차체 Decimate 비율0.9(차체 삼각형 약10%감축), 뒷바퀴는 근접검사 안정성을 위해 미용접 데이터를 유지했다. 검사PASS를 게임 적용 완료로 해석하지 않는다. 최종 overview 재렌더 및 바퀴 비교를 검토했으며 사용자 외관 채택은 별도다. 상세는 같은 폴더 `Forklift_Repair_Report.txt`와 `Artifact_Manifest.json`.

당시에는 Unity 연결 전이었다. 이후 적용 및 검증 범위는 위 최신 항목을 따른다.

### 2026-11-15 · 사용자9항목·세척 보완 — 프로토타입 기능 수락

[관리자 개방12](개발관리/이슈/factory-systems/issues/12-admin-full-line-opening.md)·[물류14~18](개발관리/이슈/factory-systems/issues/18-external-transfer-persistent-forklifts.md)·[자동 진행19](개발관리/이슈/factory-systems/issues/19-auto-dashboard-and-continuity.md)·[수동 이동20](개발관리/이슈/factory-systems/issues/20-view-facing-strafe-backpedal.md)·[세척21](개발관리/이슈/factory-systems/issues/21-wider-faster-initial-wash.md)을 대표 기능 범위로 수락했다. 차량4종은 [13번 경로 확인](개발관리/이슈/factory-systems/issues/13-blender-car-path-confirmation.md)만 했고 교체하지 않았다. 원본 모델·사용자 그립/배치·다른 세션 아트는 보존했다.

자연SM_A는 차체hull 기준 기본 작업 위치 보정 뒤 첫3공정에서 각부품3타/실패없음으로 체결했다. 숨겨진 공정 선택을 VisibleProcesses로 제한하고 Blocked 관전도 연속모드를 유지한다. 관리자26실개방과 이미 운반 중2공정 계약 보존을 확인했으며, 준비 출고 표본은x57/z-29→외부(70,-55) 인계·차량inactive·160원1회·Visible2→26을 확인했다. **새SM_A를 처음부터26공정 전체 재완주한 검증은 아니다.**

출고와 분리한 준비 복귀 표본은 같은Rig -4791688의 상자 하역(87.39,-.27,45.8)·credit12→24정확히1회·원래park(76.2,-.41,31.33)복귀/Available=true/obstruction=null을 확인했다. 실제보급자는QA재고0/고용준비 뒤Manager예약→Loading credit24→23/carry6→하역재고0→6, 다음자연왕복에서credit23→22/재고6→12를 확인했다. door1은적재/복귀/하역trace, door2는외부→내부통과/trips3, door0은counter만 확인했다. 수치806경로/167pose PASS는 전동선/모션시각품질 승인과 구별한다. 창고는상시접근하고 생산쪽만잠금, 외부입고·지게차·보급연결만 채택했으며 상부레일/보급자제거/완전자동창고는 별도 미정이다.

수동A/D/S는1/3인칭6표본의signed Animator값과몸/시점내적1.0을 확인했다. 세척반경0.95→1.4m/청소3→5초당/물효과확대를 적용하고 실제runtime1.4·자연세척통과를 확인했다. 증거는 `C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/flow-recovery-2026-11-15.json`; return-bay/return-park 캡처는복귀결과이며 외부출고운행중이미지가 아니다. 모든취소/닫힘점유경계·개별그립/휠/상자접지·모션미술은 전수미검증이며 후순위다.

종료: Unity Edit·배속1·Car_Factory 3 clean, QA내용/임시저장플래그원복 확인. runInBackground=true는원래값으로이번QA에서변경없음. 기존dirty로봇재질/CarPaintScan/crane-lift는유지. 커밋·푸시·Notion없음. Graphify는이전lock쓰기PermissionError와승격갱신무응답으로미완료이며, 최종승격짧은1회도상한중단/기존graph유지했다. 다른세션프로세스·lock삭제·.git설정변경없음. **다음개발은 [11번 망치·라인 구매/저장·운영UI](개발관리/이슈/factory-systems/issues/11-main-upgrades-and-purchase-ui.md)**이며 미구현범위는기존이슈를따른다.

### 2026-11-15 · 로봇팔 V2 외형 복구·기존 관절 연결 검토본

**검증 범위: 주의: Unity가 플레이 중이어서 최종 52,162tri 프리팹 갱신은 보류했다. 아래 Unity 검증과 Unity_V2_Review.png는 직전 51,506tri 버전의 증거다. 최종 Blender/FBX/GLB와 직접 연결 JSON은 저장했으나 최종 Unity 재검증은 아직 필요하다.**

사용자가 찌그러진 9,640tri 결과를 반려하고 형태 유지를 위해 1만 초과를 허용했다. 새 Blender expert/hard-surface/export 지침을 적용해 베이스와 원형 캡을 다시 만들고 B형 하우징을 보존했다. 이후 사용자가 약5만도 많다고 지적했으므로 **현재 버전을 먼저 완성하고 부품·관절별 집계만 수행**, 추가 감축은 하지 않았다. 최종 한 대 전체 52,162삼각형/21메시. 원본/V1 보존, 추가 Tripo 비용0.

기존 관절 피벗·부모 관계를 유지하면서 베이스 높이와 링크 중앙/전완 연결부만 연장했다. B형 외장의 폭을 유지했지만 원본 B 이미지의 전체 길이·높이 비율과 완전히 같지는 않다. 새로운 메시를 3.7배 통째로 늘린 V1 실험은 사용하지 않는다. Unity에서 캡 교체와 분할 외장 사이의 틈을 발견하여 별도 보완·확인했다.

Unity 별도 검토 프리팹: `Assets/@Resource/Models/Robots/Robot_Tripo_BA_V2_Review/RobotArm_Tripo_BA_V2_Review.prefab`. 기존 RoboticArmIK의 회전축/속도/제한값을 복사하고 실제 게임의 미터 좌표 관절에 명시적 메시 데이터를 연결했다. 관절 위치·스케일 오차0. 실제 SolveStep을 사용한 도달 가능한 표본3개는 목표 오차2mm 이내/각도 제한 준수. 이 검사는 Edit 모드 PreviewScene에서 수행했으며 전체 생산/픽업/충돌/전체 회전 범위 Play 검증은 아니다. 메인 씬 로봇 교체 및 C# 수정 없음. 메인 씬 dirty 상태 불변 확인.

소스·렌더·증거: `ArtSource/Props/RobotArm/Robot_Tripo_BA_V2_2026-11-15/`. 상세/삼각형 집계: `임시/ROBOT_TRIPO_V2_REVIEW_2026-11-15.md`. 다음 감축은 메인 링크와 넓은 어깨/팔꿈치 하우징부터 형상 비교하면서 진행한다. 사용자 외관 채택 완료로 간주하지 않는다.


에이전트 역할·모델 선택은 루트 `AGENTS.md`의 「에이전트 역할·모델 선택 (2026-11-15 사용자 확정)」을 따른다.

### 2026-11-15 · SM 차량 A 메인 외관 적용 — 기능 테스트 중단

> 아래 중단 지시는 당시 차량 외관·재질 검토 세션의 범위다. 이후 승인된 사용자9항목 기능 개발과 세척 보완의 현재 결과·권한 범위는 이 문서 상단 「사용자9항목·세척 보완」을 따른다. 아래 아트 결과와 당시 검증 한계는 그대로 보존한다.

사용자가 최신 지시로 작업 범위를 **차량의 때깔(외관·재질·조명·최적화)**로 좁혔다. 조립/접촉 테스트를 다시 시작하지 않는다. 화면 제어 없이 Unity MCP와 파일 작업만 사용한다.

메인 Car_Factory 3 기본 차량은 SM_A_10K, 프리팹은 Assets/@Resource/Prefabs/Vehicles/Car_SM_A_10K_Production.prefab. 차량 부품만 9,613버텍스/10,481삼각형/27부품, 재질 3개/슬롯36개(기존9,938/20재질/86슬롯). 대차 제외. 피벗·형상 위치·법선과 삼각형 수 보존. 128² atlas 3장, 128 custom 반사 cubemap(실시간 갱신 없음), Neutral/FXAA 적용. 유리 _ALPHAPREMULTIPLY_ON 누락을 수정 저장했다.

최종 외관 비교: C:/Users/sky/Documents/ChatGPT/CarFactoryTycon 2/unity-main-vehicle-2026-11-15/Vehicle_Visual_Comparison.html. Visual_Review.png / Visual_Production.png / Visual_Wheel_Production.png는 동일 공장 조명·카메라의 렌더링 전용 모델 캡처이다. 복제 시 원본 inactive 참조 메시를 반드시 숨김 유지한다(강제 활성화하면 기존 로우폴리와 겹쳐 잘못된 화면이 됨). Invalid_GameplayClone_* 성능 자료는 제외; FPS 개선 수치 미확정. 바퀴는 698V/738tri이며 확대 시 윤곽 각짐과 림 단순화가 남음.

기존 기능 관련 변경: PartStack 음수 집기 collider 수정, CarPaintController/VehicleWashSurface의 재질 공유·유리 보존, 두 셰이더 PBR 지원. 사용자 범위 변경 전에 일부 검증했으나 전체 조립·자동 출고 통과로 보고하지 않는다. 왼쪽 미러 자동 망치 접근 실패가 있었고 외관 범위에 맞춰 중단했다. 최종 QA 저장/플래그·일반 저장 및 편집 상태 복원은 restoration.json을 확인. 임시 테스트 객체는 제거한다. 커밋·푸시·Notion 없음. graphify update .는 응답 없이 대기하여 중단했으므로 인덱스 갱신 완료를 주장하지 않는다.


### 2026-11-15 · Tripo B형/A색 로봇팔 생성·최적화 및 관절 연결 실험

사용자 승인으로 Tripo에서 B형 외관/A 주황·차콜 입력으로 생성했다. 원본 478,656삼각형/16부품에서 최종 PBR 검토본 한 대 전체 **9,640삼각형**으로 줄였다. 형상 60 + 4K 색상 20 + PBR 5 = 총85크레딧. 기존 Arm.fbx 및 V3~V6와 Tripo 형상/텍스처/PBR 원본을 보존했다. 새 저장 위치: `ArtSource/Props/RobotArm/Robot_Tripo_BA_2026-11-15/`.

추가 설치된 scenario-blender-expert/export 지침을 적용했다. UV 경계 분리 정점 때문에 첫 감량본에 갈라짐이 생겨 재작업했다. 실제 비교 렌더와 검사 결과는 새 폴더에 보관했다. 초기 실패본 및 실험용 파일은 최종 채택본이 아니다. 생성 이미지나 Tripo 웹 화면을 Blender 최적화본 결과로 혼동하지 않는다.

**기존 관절 자동 호환은 불합격**이다. 원래 관절 부모/월드행렬 재현(최대오차 5.96e-8)과 자손만 회전하는 검사는 통과했지만, 원래 피벗 길이에 각 부위를 확대하면 하우징이 커지고 이음새 비율이 무너졌다. `Robot_Tripo_Experimental_Fit.*`는 채택 금지 실험본이다. 최종 PBR 외형 검토본은 원본 비율의 Unrigged 자산이다. 다음 단계는 기존 제어 구조를 참고하면서 새 외형의 관절 중심/길이/압착판 접점을 보정하거나, 기존 피벗을 고정하려면 연결부만 별도로 재제작하는 것이다. 실제 Unity IK/충돌/체결은 미검증. 메인 씬·프리팹·C# 변경 없음.

상세: `임시/ROBOT_TRIPO_BA_REVIEW_2026-11-15.md`. 게임 채택 완료가 아닌 외형 및 기술 검토본이다.


### 2026-11-15 · 실제26공정 출고 확인·다음은 구매/업그레이드/운영 UI

[전체 자동 진행 결과](개발관리/이슈/factory-systems/issues/10-full-automatic-run.md). 전체 개방·26명 고용 QA에서 새 차량의 실제 세척→26공정 체결→검사·고용 주유→출고를 8배속135.1초에 확인했다. 동일 차량/life의 TaskIndex -1→0~26, 조립27/27(기본 프레임 포함), settled=true, 풀 반환을 추적했다. 최종 납품1회·1,600원·불합격0, 자동 관전 정상 종료.

초기0원 표본에서는 실제 세척·슬롯 집기·부착·망치 체결·첫 납품을 확인하고, 첫 납품 뒤에만 테스트 자금100,000원을 지원해 실제 현장 구매로5공정까지 열었다. 이를 전체개방QA의26공정 생산과 구분한다. 0원부터26개해금 전체 경제 완주나 모든 수동 체결 품질 검증을 했다고 하지 않는다.

이번 차단 수정: 큰 dt 점프 변위, 자동 망치의 손/헤드 방향 정합, 점프 직후 집기 NavMesh 후보 높이, 대각선 지게차 출구, 적재 외곽 회전/경계 여유. 2공정 고용 QA의 실제 세척·체결 차량을 8배속 약32.0초에 가로 적재·철망 출구·외곽 회전·창고 하역·납품까지 확인했다. 성공1회·납품금160원. 개별 모션·재고 미술·사용자 그립/포즈는 손대지 않았다.

다음 개발은 [망치·라인 업그레이드 현행 구매·저장 연결 및 구매/운영 UI](개발관리/이슈/factory-systems/issues/11-main-upgrades-and-purchase-ui.md). 효과 코드는 있지만 메인 구매 접점과 저장 단계가 빠져 있다. 기존 고용·로봇·공정 해금·자동 투입은 재사용한다. 그다음 비용/현재·다음 효과/구매 불가 이유/해금 후 작업을 UI로 일관되게 연결한다. 새로운 성장 단계/가격은 사용자 플레이 후 정한다. 독립 실행·빌드·배포는 최후다.

종료 확인: Unity Edit·1배속, 원래 Car_Factory 2 씬(미저장 변경 없음)으로 복귀. 일반 저장 불변, QA 저장 내용/존재 여부·QA 플래그·백그라운드 설정 원복 확인. 씬 저장 없이 사용자 편집 데이터와 기존 변경을 보존했다. 기록/진행 지도 갱신, 커밋·푸시·Notion 게시 없음.

### 2026-11-14 · 로봇팔 V6 재질 검토본

사용자가 V5 형상은 나아졌으나 플라스틱처럼 보인다고 지적했다. Sol이 재질/조명 원인을 검토하고 Terra가 V6 도장 요철·거칠기 및 관절 가공 결/반사를 보완했다. 형상·관절을 유지한 재질 검토본으로, 사용자 최종 채택 전이다. 한 대 9,420삼각형. 원본/V4/V5는 보존했고 Unity 씬/프리팹/C#은 수정하지 않았다.

소스 및 실제 렌더: `ArtSource/Props/RobotArm/Robot_BA_V6_2026-11-14/`. 원형 관절은 금속, 주황 외장은 도장층으로 구분한다. Blender 표현과 Unity URP 표현은 별도 검증해야 한다. 기존 관절 계층을 보존하되 새 판 접점/기존 Rig_End 차이와 실제 체결 미검증 주의사항은 V5 연결 인계를 그대로 따른다. Tripo 크레딧은 사용하지 않았다.


### 2026-11-14 · 전체 흐름 차단 보완·후반 정상 출고 재확인 완료

[연속 생산 차단 수정과 검증 범위](개발관리/이슈/factory-systems/issues/09-continuous-flow-blockers.md). 운반 경계·다음 행 펜스·보급 접근점·미개방 주유소 선행 고용 문제를 수정했다. 앞선 8배속 표본에서 실제 하역/정산·품절 0→12·5→6 해금·기존 계약 인수 후 26공정 실개방을 확인했다.

후속으로 유효한 완성차 1대의 검사→고용 주유→열린 출고문 통과→풀 반환까지 **8배속 약 16초**에 확인했다. 납품금 1,600원 정확히 1회, 자동 관전 ‘완성차 출고 완료’, 콘솔 오류 0개. 새 차단 없음/.cs 추가 수정 없음. 세척·조립 상태와 검사 진입 위치를 준비한 후반 표본이며, 처음부터 26공정 연속 완주와 개별 체결 품질은 미검증이다. 모션·그립·배치 전수 튜닝은 후순위로 유지한다.

마우스·키보드·창 전환 없이 수행. Unity Edit·배속 1 복귀, 일반 저장 불변·QA 저장/플래그/백그라운드 설정 복원, 저장 전 메인 씬 변경 보존. 씬 저장·재로드·커밋·푸시·Notion 게시 없음. 다음은 사용자 플레이에서 드러나는 실제 시스템 차단을 우선하며, 이 후반 출고 표본을 반복할 필요는 없다.

### 2026-11-14 · 로봇팔 V5 — B 외장 재제작, A 색감 재조정

V4는 사용자가 **B와 형상·색감이 다르다**고 반려했다. 원본 외형에 새 관절 캡을 붙이는 접근을 폐기하고, 원본의 관절 계층/피벗만 유지하며 Arm_2·3·4·5 외장을 새로 모델링했다. 기준은 B의 매끄러운 덮개·가늘어지는 상부 곡면·길쭉한 손목과 A의 주황/차콜이다. V5는 사용자 외형 검토 대기이며 채택 완료로 간주하지 않는다.

- 저장: `ArtSource/Props/RobotArm/Robot_BA_V5_2026-11-14/`. 원본/V3/V4 보존. 메인 Unity 씬/프리팹/C# 변경 없음.
- **한 대 전체 9,420삼각형**. 텍스처 패널 홈/나사, 새 하부 모터 공간과 각진 모터 스택, 연속 곡면 상부, 늘어난 손목, 원형 베이스. 사용자 표시 하단 측면 박스는 제거 유지.
- 외장 2K atlas, 관절 캡 1K, 베이스/금속 512 맵. 총 15장: BaseColor/Normal/MetalSmooth 5세트. MetalSmooth는 R=metallic/A=smoothness, 노멀/마스크는 Non-Color. 작은 나사 메시 없음.
- 실제 Blender 렌더: `Robot_BA_Whole.png`, `Robot_BA_Joint.png`, 환경 반사 비교 `Robot_BA_Studio.png`. `Robot_BA_Studio.blend`는 동일 모델의 CC0 Blender studio HDRI 조명본이며 Unity 게임 조명을 뜻하지 않는다.
- 새 FBX 재임포트 검증 PASS: 9,420tri, 원본 관절 부모 및 레스트 월드 행렬 일치(최대 2.98e-08), 관절별 해당 자손만 회전, 원본 FBX SHA256 불변. 최종 화면 한 각도의 독립 시각 검토에서 명백한 구멍/분리/관통을 발견하지 않았다. 전체 관절 범위 충돌 검사는 하지 않았다.
- **Unity 실동작 미검증**. 기존 RobotArm/Rig_Arm_2~5 및 IK 설정을 유지하고 이름별 외형 메시/재질만 교체한다. 새 압착판 PartAttachment와 기존 Rig_End는 약 0.579m 차이이므로 endEffector 접점 연결/도달 확인이 필요하다. 자동 drop-in 호환, 실제 체결 성공, 압착 애니메이션 포함을 주장하지 않는다. 연결 절차는 `임시/ROBOT_BA_V5_INTEGRATION_2026-11-14.md`.


### 2026-11-14 · 다중 차량 연속 관전·철망·가로 적재 외곽 운반

관리자 테스트 도구 → 공정 자동 관전 시작. 정상 투입 큐(최대 5 요청)와 차간 간격을 사용해 여러 차량을 동시에 생산하고, 실제 플레이어가 세척·슬롯 집기·부착·망치 작업을 한다. 고용 공정과 지게차 납품은 병렬로 진행된다. 자동모드에서 하루 정산 팝업·퇴근 정지는 없고 날짜와 비용만 정리한다. 0.5 / 1 / 2 / 4 / 8배, 종료 버튼/F8. 종료 시 배속·시점·일과 규칙을 복원한다. 최종 합격 차량이 실제 출고해 풀로 반환되면 관전이 끝난다. 시작 전 일반 진행을 저장하고 관리자 시연 이후 변경은 일반 저장에서 제외한다.

중간 인수점은 마지막 체결 정차점에서 한 공정 및 차량 간격을 확보한다. Blender 체결 검사 모델 1개를 현행 인수점으로 옮겨 재사용한다. 해금 전 계약 차량이 빠진 뒤 인수점을 옮기며, 새 행의 설비는 기존 인수가 끝나기 전 외곽 운반 통로를 막지 않도록 늦게 표시한다. 자동 관전에서 새 행을 열 자금이 모이면 입력 큐를 더 채우지 않고 기존 차량을 인수한 뒤 확장한다.

지게차는 **차량 가로 적재**를 유지한다. 벨트에서 8.5m 외곽까지 직선 후진한 다음 곡선 주행으로 창고에 운반한다. 하역점은 제품 적재 지게차의 왕복로에서 분리했다. 바퀴 회전·후륜 조향을 이동량에 연결하며 차체·적재물 경로에 장애물이 있으면 양보한다. 철망 충돌·NavMesh 장애물과 약 1.4m 벨트 옆 보행 통로를 추가했다. 공정 편집 26개 프리뷰도 같은 철망 자산을 사용한다. 인수점 남측에는 가로 적재용 6m 출구를 시각 메시와 충돌체 양쪽에 낸다. 원본 FBX·직접 편집한 그립·재고 배치·경로는 보존했다.

검증: 임시 QA 저장의 메인 Play에서 실제 전체 세척, 슬롯 집기·대시보드 체결, 가로 적재 운반을 확인했다. 마지막 연속 검사는 첫 차만 세척 완료로 준비하고 8배속으로 진행해 **납품 성공 7회 / 불합격 1회 / 3공정 해금**까지 확인했다. 자동모드의 날짜 전환은 팝업 없이 계속됐고 창고 제품 지게차도 왕복했다. 별도 완성차 준비 검사에서는 수밀·주행·체결 검사 → 주유 → 출고문 통과, 1,600원 1회 지급, 풀 반환 후 관전 종료를 확인했다. **26공정 처음부터 연속 완주, 모든 행의 가로 적재 경로, 개별 작업 모션 전수 검사는 미실시**. 사용자가 요청한 프로토타입 표본 검증 범위다.

발견·수정: 재고 더미를 NavMesh 장애물에 반영하고 접근 가능한 슬롯 앞 지점을 선택한다. 차량 접근도 철망을 우회한다. 8배속 자동 이동은 현재 프레임 dt로 목표점까지 이동량을 제한한다. 읽기 불가 철망 메시, 초기화 전 Animator layer 접근, 재로드 뒤 NavMeshPath null 방어를 수정했다. 중간 실행에서 UnityEditor.Tools의 Library/StateCache 공유 위반과 PlayerLoop 재진입 메시지가 있었으나 마지막 Play에서는 콘솔 오류 0개였다. 재발하면 편집기 상태/패키지 문제로 분리 조사한다.

최종 상태: 메인 씬 **Edit 모드**, 기존 저장 전 편집 상태 유지, 씬 저장하지 않음. 임시 QA 저장 내용과 QA 플래그를 원복했고 배속 1이다. 코드/검증 근거는 [공장 시스템 기록](개발관리/이슈/factory-systems/spec.md). 이번 변경은 커밋·푸시·Notion 게시하지 않았다. 다음은 사용자 관전에서 드러나는 실제 진행 차단을 우선 처리한다. 개별 그립·체결 모션은 사용자가 조정한다.

### 2026-11-14 · 현실형 세단, 중간 인수, 검사 및 출고

2026-11-17 사용자 결정으로 이 세션의 현실형 세단 아트는 폐기하고 관련 제작 자료를 삭제했다. 현재 메인 차량은 위 V7 적용 기록을 따른다. 기존 Unity 게임플레이 자산과 공정 편집값은 이번 삭제 대상에서 제외했다.

첫 차량은 창고 인수 지점에서 지게차가 내려놓은 뒤 정산된다. 창고 입고 지게차는 기존 랙 앞 전용 팔레트와 입고 팔레트 사이에서 상자 3개를 쌓고 역순으로 회수한다. 이 연출은 PartStack 보급량을 변경하지 않는다. 전체 개방 차량은 v29 검사 모델 중심을 따라 이동하고, 합격·주유 뒤 출고 셔터를 통과한다. 셔터가 저장되지 않은 v29 씬에서도 Play 시 모델을 조립한다. 마지막 작업은 Unity Edit 모드에서 종료했고 메인 씬의 저장 전 편집 내용은 열어둔 상태다.


### v29 메인 씬 창고·투입 콘솔 재배치 (2026-11-13)

현재 창고 창구는 첫 랙 남쪽 창고 집기 앞 (84.30, -0.31, 23.65), 보급 적재점은 랙 첫 팔레트 앞 (83.18, -0.31, 26.68)이다. 투입 콘솔은 터널 남측 입구 (61.38, 0.49, 32.49)에 있으며 몸체에 망치가 닿으면 기존 차량 대기열에 요청한다. 설치 도구의 AlignServicePoints가 모델·충돌체를 기준으로 배치를 재현한다. 아래 Unity_main_verification.json의 기존 창구 위치는 이전 검사 좌표다.

### Unity 메인 공장 환경 v29 (2026-11-13)

메인 씬 `Assets/Car_Factory/DemoScene/Car_Factory 3.unity`에 `Factory Interior v29`를 저장했다. Unity 모델·재질 원본은 `Assets/@Resource/Models/Factory/Factory_V29_Art`, Blender 원본·바퀴 비교·팔 시안은 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v29`에 있다. 모델은 28개 FBX로 내보냈다. 현재 저장된 씬에서 바로 플레이할 수 있다.

- **배치 좌표**. Blender (x, y, z)는 Unity (57 + x, -0.41 + z, 12.5 + y)에 대응한다. 기존 MainSpline·생산 레일·작업자·실제 재고·물리 바닥은 메인 게임이 관리한다. 데코를 다시 배치할 때는 창고 고용대와 적재 지점까지의 통로를 확보한다.
- **첫 공정 통로**. 플레이어의 실제 시작점은 Unity X 55.50, Z 38.40이다. 첫 셀에서 X 53.85~57.30, Z 35.88~39.35의 작업 공간을 비웠다. 재내보내기 시 UnityExport 쪽의 통로 보정 도구와 매니페스트를 함께 확인한다.
- **최적화 집계**. FBX 28개를 모두 더하면 791,906삼각형이다. 랙 4세트는 근거리와 원거리 메시를 모두 포함한다. 근거리만 선택한 전체 모델 합계는 777,650삼각형이며 실제 카메라 프레임의 렌더링 수와 구별한다. Unity 추가 천장판 4장은 총 48삼각형이다. 먼저 플레이어 시점에서 CPU·GPU 프레임 시간을 재고, 창고·외부·천장 순으로 가시 범위와 배칭을 검토한다.
- **공정과 카메라**. 공정 줄의 집기는 해금 상태를 따르고 높은 카메라에서는 지붕을 걷어 내부를 보인다. 수밀 → 주행 → 최종 체결 검사 기구는 전체 해금 시 실제 공정 좌표에 배치된다. 검사 트리거·물 분사·판정은 Unity에 있다. 생산 로직을 고칠 때 임시 설비와 정식 설비가 겹치지 않는지 확인한다.
- **출고와 지게차**. 출고문 기준은 Unity (57, -0.41, -28.8)이다. 완료 차량은 대차에서 내려 문 밖으로 주행한다. 지게차 2대는 각 5,974삼각형이고 포크·바퀴 피벗을 보존했다. 지게차 보급 AI는 후속 작업이다. 4개 랙과 2대 지게차의 점유 영역을 옮기면 충돌체와 내비게이션 장애물도 같이 옮긴다.
- **로봇팔 시안**. `RobotArm_ToolConcepts.blend`에 A 평행 두 손가락 그리퍼, B 4점 진공 패드, C 가이드 너트러너가 있다. 공정별 선택 후 Unity 말단 접촉점과 부품 그립 좌표를 맞춘다.
- **인계 파일**. `FactoryInteriorArtSetup`은 편집 모드에서 환경을 재설치하는 도구다. Blender 내보내기와 씬 배치를 다시 적용하면 생성된 루트의 직접 편집은 대체된다. 공동 작업에 전달할 때 씬과 FBX·재질·텍스처·스크립트의 참조용 .meta를 함께 유지한다.

검증 기록은 v29 폴더의 `Unity_main_verification.json`과 `Unity_main_before_after.jpg`에 있다. 별도 QA 저장으로 시작 상태와 26공정 전체 개방을 검사했다. 첫 차량 투입·이동, 창고 고용대 NavMesh 경로 완료, 분사 8개·데크 상승 0.16m·벨트 이동·스캔광, 출고 경로 끝 -33.8m에서 차량 풀 반환을 확인했다. 출고는 레일 끝에서 출고 루틴을 직접 호출한 검사다. 기본 1인칭 좌우·중앙에서 새 환경 메시까지 6.88 / 5.20 / 9.51m를 확보했다. 출발 지점의 장식 셀을 다시 내보낼 때 이 통로를 유지한다. 실제 프레임 시간과 모바일 FPS는 미측정이다.

### 지게차 휠 안쪽 단면과 로봇팔 체결 도구 시안 (2026-11-13)

Blender 공장 비교본은 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v29/Factory_Warehouse_v29.blend`이다. 앞·뒷바퀴의 중심부를 림 안으로 들였다. 지게차 1대 5,974삼각형, 2대 11,948삼각형(운전자·화물 제외). 동일 각도 비교는 `Recessed_wheel_comparison.jpg`에서 확인한다. 별도 파일 `RobotArm_ToolConcepts.blend`과 비교 이미지 `RobotArm_ToolConcepts.jpg`에 기존 말단과 평행 그리퍼·진공 패드·체결 스핀들 시안을 담았다. 로봇팔 공정별 도구 채택은 미정이다.

### 지게차 한 대 기준 경량화 (2026-11-13)

Blender 비교본 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v28/Factory_Warehouse_v28.blend`. 이전 v27 원본의 SHA-256을 검증했다. 지게차 1대 50,508 → 5,750삼각형, 2대 101,016 → 11,500. 사용자 목표 1대 6,000, 형상 보존 시 허용 한도 1대 10,000. 운전자와 화물은 별도. 같은 폴더의 Forklift_parts_v27_v28.csv에서 18부위별 수치를 확인한다. 12개 운행 프레임·40개 계층 및 애니메이션 트랙을 대조했고 포크 좌우 받침면 높이를 검사했다. Forklift_before_after.jpg에 동일 카메라 3시점 전후 렌더 보관. Unity 반영 전.

### 지게차 차체와 로봇팔 근거리 관절 (2026-11-13)

v26 원본 SHA-256 검증. 이전 Blender 비교본 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v27/Factory_Warehouse_v27.blend`. 두 지게차가 경량 차체 메시를 공유한다. 운전자 제외 지게차 1대 98,692 → 50,508삼각형, 2대 197,384 → 101,016. 차체만 63,508 → 15,324. 후면 외판과 긴 외곽 부재는 원형 보존, 내부 경량 메시에는 원본 표면 노멀 전사. 차체 외 메시와 운행·포크·바퀴의 계층/키프레임 및 12프레임 월드 변환 일치. 조립 로봇팔 근거리 1대 2,314 → 2,548삼각형, 셀 1곳 3,966, 원거리 로봇팔 1,269. 관절 커버에 금속 테두리·씰·인덱스를 추가했다. 비교 사진과 Geometry_comparison.json은 같은 폴더에 있다. Unity 반영은 별도다.

### 2차 프로토타입 시스템 통합 리뷰 (2026-11-13)

메인 씬에서 첫 납품·투자, 보급·고용·자동화, 하루 정산과 복귀, 검사·주유·연속 출고의 대표 흐름을 확인했다. 부채와 품절이 겹칠 때 무료 보급자 고용이 막히는 문제를 수정하고 재고 12개와 집기 슬롯 복구를 확인했다. [검증 근거와 범위](개발관리/이슈/factory-systems/spec.md).

### 근거리 조립 셀·물류 랙 4천 이하 비교본 (2026-11-13)

비교본 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v26/Factory_Warehouse_v26.blend`. v25 원본 SHA-256 확인. 근거리 조립 셀 1곳 16,824 → 3,732삼각형(2,385V), 26곳 합계 97,032. 창고 대형 랙 1세트(팔레트 16개 포함) 62,572 → 3,756삼각형(2,664V), 4세트 합계 15,024. 로봇팔은 기존 텍스처·관절 분할을 유지하며 원거리 LOD를 사용. 랙 기둥 타공과 조작반 통풍구는 내장 이미지로 표현. 같은 폴더 Cell_and_rack_before_after.jpg에 전후 촬영본. Unity 실기 검증은 별도.

### 공장 로봇팔·랙 거리별 비교 (2026-11-13)

v25 Blender 비교 기준은 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v25/Factory_Warehouse_v25.blend`. 기준 v24는 별도 보관하고 SHA-256을 검증했다. 원본 지오메트리를 유지하며 활성 씬 카메라에서 로봇팔 중심 14m, 랙 중심 22m를 넘으면 경량 메시로 전환한다. 310프레임 공장 본체 821,355삼각형 기준으로 창고 근거리 613,199, 조립 셀 535,319, 전체 조감 439,247. 각 세트 33개의 랙 보강대는 원형 유지. 같은 폴더에 원본·결과 PNG, Facility_LOD_comparison.jpg, Facility_LOD_assets.csv, Facility_LOD_verification.json을 보관한다. Unity LODGroup 적용과 게임 프레임 시간 측정은 별도다.

### 공장 재고·대기 부품과 설비 LOD (2026-11-13)

공장 환경 최적화의 판단 기준은 공장 본체다. 완성차·차체·조립 부품(재고와 대기 슬롯 포함), 작업자·휴대 망치, 외부 출고장은 제외한다. 이동식 지게차와 수밀 분사 연출은 별도 예산으로 집계한다. 프레임 310에서 표시된 고정 시설은 v23 868,565 → v24 821,355삼각형(47,210 감소). 건물·생산설비·창고 집기별 수치는 v24 폴더의 Factory_only_assets.csv를 사용한다.

이전 비교 기준은 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v24/Factory_Warehouse_v24.blend`다. 공장 씬에는 재고·대기 부품과 설비 176개에 중간 메시를 적용했다. 랙 기둥 4개는 대각 보강대 때문에 근접 원본을 사용한다. 같은 파일의 Parts LOD Library 씬에서 근접·중간·원거리 메시를 확인한다. 부품별 수치는 같은 폴더의 Parts_LOD.csv, 전체 집계는 Factory_mesh_inventory.csv다. Unity에서 거리 전환과 실기 프레임 시간은 별도 검증한다.

### Blender 공장 경량화 비교 (2026-11-13)

v23 비교본은 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v23/Factory_Warehouse_v23.blend`에 있다. 같은 폴더의 `Factory_before_after.jpg`에서 공장 전체·작업 통로·출고 대기장을 비교할 수 있다. Blender에서 표시 중인 메시 기준 2,696,306 → 2,135,545삼각형. 다음은 Unity 별도 검증 씬에서 같은 시점의 CPU·GPU 프레임 시간 및 드로우 콜 측정이다.

### Unity Warehouse 지게차·팔레트 랙 (2026-11-13)

비교 기준 원본은 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v22/Factory_Warehouse_v22.blend`다. v21 출하장·작업자 배치를 이어받았다. 공식 Unity Warehouse의 Forklift.fbx를 보급차·하역장 예비차에 연결했다. 오른쪽 창고의 네 랙은 Shelf.fbx에서 따온 두 칸짜리 모듈이며 기존 화물 64개가 Pallet.fbx 위에 놓인다. 하역장에는 원본 팔레트·상자·롤테이너를 배치했다. 차량 조립용 실제 부품은 기존 재고를 유지한다. Blender 검토 카메라 4개와 같은 폴더 JPG를 사용한다.


### 공장 태블릿과 성장 복귀 (2026-11-13)

[동작과 검증 수치](개발관리/이슈/factory-systems/issues/07-tablet-and-save.md). Tab 또는 화면 오른쪽 아래 관리 태블릿으로 조회한다. 관리자 도구로 자금·라인·차량을 바꾸면 해당 Play 동안 일반 저장을 멈춘다. 현장 구매와 재실행 뒤 2공정·10,220원·작업자·로봇·창고 보급자·자동 투입이 일치했다. 급여 정산 후 재실행 시 2일 차 10,145원. 첫 투자 비용과 보상 체감은 후속 레벨 디자인에서 다룬다. [검사 후 주유·출고](개발관리/이슈/factory-systems/issues/08-final-fueling.md)에서 수동·고용·자동 주유, 불량 차량 통과와 저장 복귀를 확인했다. 두 대 연속 검사에서 앞차 주유 대기 중 뒷차가 6.3m 간격을 유지했다. 두 차량이 차례로 주유·출고해 각 1,600원을 한 번씩 지급했다. 핵심 공장 흐름은 통합 리뷰 가능한 상태다.

### 바퀴 4개 독립 공정과 완성차 검사 (2026-11-13)

[독립 바퀴 구현·작업자 표본](개발관리/이슈/process-authoring/issues/08-independent-wheels.md). 기존 차량 기준 14번 오른쪽 앞, 15번 오른쪽 뒤, 16번 왼쪽 앞, 17번 왼쪽 뒤 바퀴. [완성차 수밀·주행·체결 검사와 출고](개발관리/이슈/factory-systems/issues/06-final-inspection.md)는 마지막 공정 해금 뒤 투입한 차량부터 적용한다. 메인 씬 검사에서 총 26공정, 정상 차량 1,600원 지급과 중앙문 통과, 미체결 바퀴 차량은 불량 1건·0원.

### 현재 플레이·작업 동작 확인 (2026-11-13)

[현장 관리자와 테스트 라인](개발관리/이슈/factory-systems/issues/05-admin-animation-line.md). 메인 씬에서 관리자 패널을 항상 제공한다. 현재 Play에 전체 조립 라인과 사람을 배치할 수 있다. 분사건은 양 시점에서 플레이어 오른손에 장착한다. [무릎 동작과 공정 편집 재현](개발관리/이슈/worker-interaction/issues/02-work-motions.md). 기존 차종에서 14~17번 개별 바퀴가 낮은 작업, 앞범퍼(11번)가 허리 숙이는 작업 표본이다.

### 출하 대기장과 공정별 작업자 (2026-11-13)

v21 당시 Blender 원본은 `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-13_v21/Factory_Marshalling_v21.blend`이다. 같은 폴더에서 출고문, 야드, 작업 셀, 지게차 렌더를 볼 수 있다. 조립 셀 26곳과 검사 단말 3곳에 공정별 RobotKyle를 배치했고 별도 현장 담당은 없다. 보급 지게차는 엔진 팔레트를 운반하며 하역장 예비차와 메시를 공유한다. 완성차는 하단 중앙문을 통과해 A01에 직접 주차한다.

RobotKyle FBX(무릎·숙이기·점프·오른손 망치 4클립)는 사용자에게 사전 보고하고 수정본을 Unity에 반영했다. 기존 GUID를 유지했다. Unity 재임포트 뒤 프리뷰에서 시작 정면으로 점프 3.157m, 오른손 망치 1초를 확인했다. 이후 [작업 동작 연결·확인](개발관리/이슈/worker-interaction/issues/02-work-motions.md)에서 두 게임 컨트롤러에 연결했다. 낮은 작업점 접근, 플레이어 이동 점프와 망치 재시작을 메인 씬에서 표본 확인했다. 다음 공유 커밋에는 4클립 FBX의 GUID를 보존하는 .fbx.meta도 필요하다.


### 현재 개발 우선순위 (2026-11-13)

[2차 프로토타입 공장 시스템 통합 순서](개발관리/이슈/factory-systems/spec.md). [구역 개방·창고 보급 검증](개발관리/이슈/factory-systems/issues/01-area-and-warehouse.md) 완료. 창고 실제 보행·F 창구 및 0원 품절 회복 확인. [공정별 고용·로봇 전환](개발관리/이슈/factory-systems/issues/02-process-staffing.md) 완료. 로봇 대시보드·작업자 엔진·플레이어 엔진커버 차량의 납품 220원을 확인했다. [구매형 자동 투입·공용 대기열](개발관리/이슈/factory-systems/issues/03-automatic-input.md) 연결 및 정체 해소 확인. [하루 운영·정산](개발관리/이슈/factory-systems/issues/04-day-settlement.md) 연결 및 다음 날 자금·고용 유지 확인. 완성차 검사·출고는 위의 06번에서 연결했다. 관리·저장은 위의 07번에서 연결했다. 부품별 실플레이는 공통 규칙을 대표하는 공정과 동작이 다른 공정에 집중한다.

### 엔진커버 납품 (2026-11-13)

[검증 기록](개발관리/이슈/first-production-loop/issues/03-engine-cover.md). 세 번째 공정 해금과 220원 지급까지 확인.

### 첫 투자 이후 플레이 검증 (2026-11-13)

[작업자 고용·엔진 납품 기록](개발관리/이슈/first-production-loop/issues/02-post-investment.md). 대시보드 납품선을 작업자 정차 뒤로 조정하고 고용 후 세척/작업자 체결로 100원 지급 확인. 레버 정지 중 취소 반복을 수정. 혼합 계약 2대는 대시보드 차량 100원→엔진 차량 160원 순으로 정상 납품(누적 수입 460). 빈 재고 거절 확인. 현장 레버 52 게임초 정지·재출발 후 고용 납품과 혼합 계약 연속 입력 검사 모두 PASS. 이슈 02 종료.

### 첫 납품 성장 루프 — 구현·Unity 플레이 검증 완료 (2026-11-13)
- [결과·범위](개발관리/이슈/first-production-loop/01-playable-delivery.md) / [조작 안내](개발관리/이슈/first-production-loop/usage.md). GAME_DESIGN 최상단11-12 기준. 기존 공정 편집 튜닝과 메인 씬 파일을 보존하고 runtime으로 연결했다.
- 실제 새 세션: 0원→전체외장 세척100%→대시보드 슬롯집기/E부착/실제망치체결→대차 인수100원→터널 실제타격으로2번째차→세척/체결/인수100원→현장F/숫자2로 엔진 공정 해금. 최종 정상2/실패0/수입200/잔액0/opened2/outlet2. 돈·완료 플래그 주입 없음. 실제 레버 정지·저속을 선택해 두번째 작업 시간을 확보했다. 별도 미완료 통과0원도 확인했다.
- 첫차만 작업을 기다리고 이후차는 자동 대기하지 않는다. 첫 고용180/다음해금200/기본납품100은 FirstProductionSettings의 임시 기본값. 실제 구매 검증 선택은 해금이며 고용 후 NPC 전 과정은 이번 범위가 아니다.
- 외장 안정 목표5,444개, 시점 여유 검사PASS, Spray 워밍업 후200회 관리할당0B. 기존M2 PASS, 캐릭터·접촉59 PASS(NPC 제외), 피드백23 PASS, 씬 참조·휴머노이드 audit PASS.
- 반복 Play의 DontSave 납품 루트가 남아 생긴 분홍 화면을 수정. 일반 씬 수명/소유 리소스 해제로 반복 종료 루트·질의0, 재질누락0 확인. 최종 메인 Car_Factory3 Edit/dirtyfalse, 편집창dirtyfalse, CursorNone, LegacyChecks=false. 메인/프로필/NavMesh 해시 동일.
- 다음: 사용자 첫 루프 손맛·세척 마무리·레버 사용/가격 평가. 후속 공정 및 고용 후 작업, 다차량 중 해금·혼잡, 영구저장·자동투입·최종 검사/태블릿/새 Blender 아트 통합은 별도 범위다. Editor Play 검증이며 독립 빌드는 미검증.
- 증거 cwd first-production-2026-11-13/. 새 커밋·푸시·외부 게시 없음. 다른 아트 작업 내역과 사용자 미커밋 변경은 보존했다.

## 2026-11-12 공장 성장 구조 변경

GAME_DESIGN.md 첫 절의 공정 해금·중간 납품 설계가 현행 기준이다. 차량 세척·대시보드의 짧은 라인으로 시작해 고용·로봇화와 다음 공정 개방 사이에서 투자한다. 수밀 입구에서 체결을 마감하고 주행 테스트에서 미체결 부품이 옆으로 튄다. 마지막 체결 확인 스캔과 기존 파손 연출 재사용은 후순위다. 흔들기는 예비다. 납품 지점은 해금된 끝단을 따른다. 첫 세척·대시보드·중간 납품·다음 해금은11-13에 구현·플레이 검증했다. 후속 수밀/주행/최종 스캔은 아직 별도 구현 범위다.

## 2026-11-12 방향 변경 인수인계

현장 조립의 현실감과 디테일이 제작 기준이다. 관리 화면은 손에 든 태블릿으로 카메라가 이동하고 닫으면 직전 캐릭터 시점으로 돌아간다. 망치 체결은 유지하며 완성차 침수 연출은 교체 대상이다. 태블릿 원격 기능 범위는 미정이다. 설계 결정만 반영한 상태이며 씬·카메라·검사 로직의 구현 완료를 뜻하지 않는다. 다음 작업은 GAME_DESIGN.md, ART_DIRECTION.md, ASSET_GENERATION_PROMPTS.md의 11월 12일 결정부터 읽는다. 작업자의 포즈·그립·배치 세부 튜닝은 제작자가 진행한다.

> Claude와 Codex가 다음 세션에서 **가장 먼저 읽는 문서**. 항상 최신 상태 하나만 유지한다(과거 내용은 `DEV_HISTORY_LOG.md`로).
> 최종 업데이트: 2026-11-13

### 첨부 대비 v04 세부 보완 (2026-11-12~13 최신)
- [대조표·검증·배치변경](개발관리/이슈/factory-environment/05-reference-detail-pass.md). 사용자 첨부2장과 비교해 v03의 누락을 실제 Blender v04로 보완. 사진과 동일한 최종 완성품으로 표시하지 않는다.
- ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-12_v04/Factory_ReferenceDetail_v04.blend / 활성씬 동명.7,132오브젝트.104펜스,flow랙/HMI/카트6/팔레트트럭2/지게차1/후면9설비뱅크·공조기2·천창2/콘크리트사진PBR/27분사볼륨·1944물방울·펌프계기·검사조명. 실제5뷰PNG.
- 중요: Blender 종단26.07m연장·부스+25mX(중심5,-22.5). Unity경로변경아님. 향후도입검토필요. 차량기하/원본파일보존. 모델링된보급자·분사는정적,이동/파지/런타임VFX·판정은별도.
- 바닥표시165개·고립상자3개·창고통로침범/카메라수정. 주통로1.8m영역 정적메시AABB침범0,4면벽14m/팔26/실제부품26원본기하유지,별도재오픈PASS.독립검토후수정.잔여사진수준재질/세부밀도·실제동작은완료라고하지않는다.무료PBR출처는Textures/source-license.json.
- Unity미도입/유료호출/커밋/푸시/외부게시없음. 자세한참고대조표는위이슈,모델편집은v04파일에서이어간다.

### 사실적 공장v03 · 양측 작업/보급통로 1차 제작 (2026-11-12 최신)
- [진행·검증](개발관리/이슈/factory-environment/04-realistic-two-sided-layout.md). 사용자가 컨셉2장 승인·Blender 제작 지시. v03 구조/배치/기본 재질까지 제작. **컨셉 수준의 상세 밀도·수밀분사VFX 추가 보완이 남아 완료 이슈로 닫지 않는다.** Unity미적용.
- ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-12_v03/Factory_Realistic_v03.blend. 활성씬동명. 4면벽14m·지붕최고16m,26팔/13쌍,실제26부품/Kyle9,4001오브젝트. 받침대 사이 정적폭최소2.13m/표시통로1.8m. U턴을 피하려고 일부 통로는 좌측·전면으로 돌아 우측 창고에 연결한다. 실제로봇가동·NavMesh·카트회전 검증과 구분.
- 실렌더4장과 별도 Blender 재오픈 PASS. 차량기하/Unity/기존파일보존. 기존 완성차 참고 복사1개는 부스안 배치만 조정. 다음은 현재실렌더에 대한 디테일·분사표현 보완. 차량제작/Unity전환은 별도.

### 현실적 공장 컨셉 이미지 검토 (2026-11-12 최신)
- [컨셉 원장](개발관리/이슈/factory-environment/03-realistic-concept-review.md). 사용자가 공장 아트 방향을 현실적/디테일 중심으로 변경하고 **Blender 즉시 제작 대신 위쪽/1인칭 이미지2장**을 요청했다. 두 장 생성·보관 후 사용자 승인, 위 v03 제작으로 진행. 기존 Blender v02를 새 아트 방향 완료물로 간주하지 않는다.
- 4면 벽/높은 천장/설비 밀도/우측 부품창고·보급 동선/물 분사식 차량 수밀 부스. 천장14m는 시안 제안값. 최신 공장 방향은 ART_DIRECTION 상단 개정을 따른다. 차량·작업자 새 에셋 변경은 없다.
- 산출물 ArtSource/Environments/FactoryInterior/Concepts/2026-11-12_Realistic_v01/. 이번에는 Blender/Unity/차량 모델 변경 없음.

### 메인 공장 환경 v02 — 실측·실제 부품·RobotKyle (2026-11-12)
- [원장·검증·사용법](개발관리/이슈/factory-environment/02-main-layout-real-assets.md). 사용자 피드백으로 임의 부품/블록 로봇을 새 작업씬에서 배제했다. **Unity 도입은 추가 승인 전이며 미적용.**
- ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-12_v02/Factory_MainLayout_v02.blend. 실제 바닥70×65m/굽은 메인라인·301중심샘플/실제 로봇팔26개, 메인 재고26부품/RobotKyle 정적복사9개. 16컬렉션/2,138오브젝트. 활성씬 Factory_MainLayout_v02가 최신이며 다른 비교씬은 이전 초안이다.
- 물류/부품별랙/정비/검사·포장/출고/입고도크/유틸리티로 다양화. 실제 부품은 기존 메인 Car_Factory 모델이며 Tripo 차량 분리/실내는 별도 차량 창에서 재개했다(아래 차량 트랙 참조). 210m는 라인 경로 길이로 건물 길이가 아니다.
- 렌더4장, 부품26종 원본좌표·면수/UV존재·배치 PASS(최대좌표차5.94e-8m), 별도 Blender 재오픈 PASS. 최종 Unity Car_Factory 3 edit/dirty=false. 아래 v01은 초기 공간 시안으로 보존했다. Unity 성능/충돌/게임 기능/도입은 별도. 유료호출/커밋/푸시/외부게시 없음.

### 공장 외형 Blender 초안 v01 (2026-11-11~12)
- [원장·검증·사용법](개발관리/이슈/factory-environment/01-blender-environment.md). 사용자 생성 시안 승인, 식물 제외, Blender 제작만 지시. **Unity 도입은 추가 승인 전까지 금지.** 차량 후속 작업은 별도 창에서 진행한다(아래 차량 트랙 참조).
- `ArtSource/Environments/FactoryInterior/FactoryInterior_2026-11-11/Factory_Interior_v01.blend`. 36×64m 공간 초안, 12컬렉션/2,269오브젝트. 철골/천장설비/컨베이어/공정설비/부품별랙/창고/안전표시. 기존 차 복사본·단순 로봇은 크기 참고용. 210m급 메인 라인 치수 대응과 세부 게임 기능은 별도다.
- 실제 Overview/Aisle/Parts PNG 3장 확인, 표지판 지지대·실내 천장·터널·셔터 보완. 저장 파일 별도 Blender 재오픈 PASS. 식물0/빈메시0/잘못된스케일0, 기존 차량원본 SHA256 동일. 공장 파일은 현재 Blender에 열려 있다. 기본은 지붕 숨김 조감도이며 실내 지붕/카메라 전환법은 원장 참조.
- 다음은 사용자 외형 피드백 반영. Unity 씬/Assets 미변경, 유료 호출/내보내기/커밋/푸시/외부게시 없음.

### 차량원본 Blender — 별도 창·투명 유리·실차 참고 실내 v04 (2026-11-12)
- [진행·검증·사용법](개발관리/이슈/vehicle-blender/issues/02-unity-reference-full-split.md). 사용자 재개/실내 품질 피드백을 반영했다. **이 차량 작업은 공장 창을 조작하지 않는다.** 공장9876(PID27712), 차량9877(PID11656). 공장에서는 사용자가 메인 배치를 계속 작업할 수 있다.
- 최신 `ArtSource/Models/Vehicles/Car_Original/BlenderStudy_2026-11-10/Car_Original_Parts_v04.blend`. 원본 Imported/Study/Trial은 보존. 현재 차량 창 `Review_Interior`, 다른 검토씬 `Review_Dashboard`/`Review_Engine`; 같은 부품 데이터를 공유. 전체 차는`Vehicle_Parts_Workshop`, frame1/40/80=조립/분해/재조립. 이전15그룹 시험파일과 혼동하지 않는다.
- 헤드램프 흰 내부+검정테두리 편집 단위, 원형 개구부·막힘 면 제거. 문4/후드/트렁크 및 유리6을 분리. 유리는 사용자 요청으로 투명 재질. 기존 Unity에 없다는 이유로 부품 합치지 않음.
- 박스 실내와 v03의 과장된 가로쿠션을 교체했다. v04는 실차 PAO/공식Renault·Golf 참고 후 연속 패브릭 시트·얇은 대시/매립 계기·수동 창문 핸들/도어 트림·변속/페달/매트·접힌 바이저/미러와 엔진룸 세부 제작. [참고 조사](임시/VEHICLE_INTERIOR_REFERENCES_2026-11-12.md). 최신 PNG4장 같은 폴더.
- 검증: 좌우 원형구멍 각105ray 차단0, 유리6 연결, 빈메시/비정상좌표0, 원본 파일해시 보존. 작업 차는42 Part루트/250mesh/수정자 전49,578tri. **외장 절단면 최종 마감·두께/게임 크기·피벗·콜라이더/UV베이크·Unity 재질/통합은 미완료**. v04를 게임 적용 완료로 표시하지 않는다. 추가 유료생성/커밋/푸시/외부게시 없음.

### Blender 최신 버전·MCP 설치 (2026-11-10)
- 사용자 요청으로 기존 Blender2.93.0 정상 제거, 공식 Blender5.2.3LTS 설치. 설치 파일 SHA256·디지털서명 검증, 최신exe실행/구버전exe제거확인. Unity코드/현재씬은 이번설치에서 수정하지 않음.
- MCP for Blender2.2.7 사용자uv tool 설치, Blender5.2 애드온활성·자동시작·preferences저장. Codex config.toml에 blender STDIO서버 추가(절대경로 C:/Users/sky/.local/bin/mcp-for-blender.exe, host127.0.0.1). 기존config 백업은 config.toml.before-blender-2026-11-10.bak.
- 실제 MCP initialize/list_tools9개/get_scene_info 성공. 신규Blender기본씬으로 확인했고 테스트용숨김프로세스만종료. 증거는 cwd blender-setup/setup-complete.json.
- 다음: 사용자가 Blender를 열고 Codex를완전히재시작하면 현재채팅에서도새MCP도구노출확인. 그후 Tripo원본복사본을Blender에서메시/리깅수정→Unity검증. 아직게임모델을수정한것은아님.

### 재고 편집 무입력 좌표 드리프트 수정 (2026-11-09 후속)
- [이슈·검증](개발관리/이슈/process-authoring/issues/07-idle-coordinate-drift.md). 재고 UI가 입력이 없어도 world→frame 역변환을 재대입해 소수점 누적. 실제1000회 왕복에서 시작X+.000953674m/끝X+.000715256m 재현.
- 시작끝/제어점/전체·행·층offset/회전 필드마다 change check를 적용해 실제입력때만 역변환. 무입력은 원본 Vector3 그대로 유지.
- 실제 Edit200회·Play200회 update/repaint 전후 stockJSON 전체완전동일 PASS, Error0. 현재값 반올림/과거배치복원 안함. 변경전전체초안 cwd stock-drift-backup-2026-11-09.json.
- 종료 Play/Idle/재고배치탭·사용자초안 보존, 미커밋/외부게시 없음.

### 부품·작업자 독립 회전·월드 재고 배치 (2026-11-09)
- [이슈·검증](개발관리/이슈/process-authoring/issues/06-independent-parts-stock-layout.md), [사용법](개발관리/이슈/process-authoring/usage.md). 사용자 확정: 끝점은 방향기준/간격·개수우선(끝초과허용), ready는처음재고방향공유/별도회전가능.
- 잡기: 리깅 부품 W/E→실제ready 저장, workerpose별도고정/수동회전유지, 자식클릭루팅. ‘반대 면에서 잡기’는 접촉경계·양손·접근·서기 반전. 기존운반회전은 ‘들고 걸을 때 부품 방향’으로 설명.
- **재고 배치 탭** opt-in: 대표부품 회전/이동, 월드실제메시크기 기준 행열높이/빈간격 또는중심간격/전체·행·층offset, start/end/C1/C2 핸들·선택Bezier·거리샘플·끝접선연장. 기존pool/count/readyAPI유지, layout재계산외 steady소모할당0.
- PASS: Edit/Play12개6x2/짧거나긴끝/offset/회전두께/root기울기/같은poolID·수량/ready소모1·1초refill,100회GC0, 독립part65°/worker180°유지/반대면180°/child루팅, 기존core20배·반복·재고0, Error0. 독립검토 중요지적없음.
- 현재 문초안: 눕힌재고 월드크기(1.30,.35,1.44)m, 층간.3663m,6묶음2층/ready1개별도. ready손중점 높이를 보존해 위치보정. 잘못된zero작업위치는 임시프로필로검증 후 auto(-1.390,-.405,.389)로 초안반영. **flat ready집기→완전체결·재고1 PASS**. bodySupport=false/다른공정 보존.
- 이전 전체미저장값은 cwd stock-edit-backup-2026-11-09.json. 종료 **Play/Idle/오른쪽문/재고배치탭**, 미저장초안. 원본프로필·메인저장/커밋/푸시/외부게시 없음. 실제씬수치 저장은 사용자 버튼. 전체23공정/새차종·비평면손접촉미세튜닝·사용자자연스러움평가는 별도.

### 이동 가능한 리깅 작업자·양팔 기본 자세·체결 재생 (2026-11-08 후속)
- [이슈·검증](개발관리/이슈/process-authoring/issues/05-movable-rig-replay.md), [사용법](개발관리/이슈/process-authoring/usage.md). 이전 고정 모델의 비스듬한 서기와 Idle clip어깨 비틀림 때문에 왼팔93°/오른팔19°로 달랐음. 실제 어깨/양손축 기준 서기+모델 손 본 자동정렬을 구현.
- 잡기 탭 **양팔 앞으로 · 기본 집기 자세 (접촉점 유지)**, **Scene에서 리깅 작업자 이동/회전**. 기본 손목euler0은 모델축 교정 후 추가보정0. root이동은 공정별 별도preview pose, 먼거리Idle/가까우면집기. **Idle는 리깅 기본집기 위치/팔뻗기**, 실제작업자일반대기·차량정차. Retry/실행에서는 모델이 실제 본·부품을 옆에 함께 재생, 추가Worker/재고소모 없음.
- 사용자 접촉점·다른공정 보존. 현재 초안 기본팔 적용, 이전 전체 미저장값은 cwd pose-edit-backup-2026-11-08.json 백업. source/main저장은 강제하지 않았고 미커밋.
- PASS: 팔꿈치23.61°/24.64°, 손가락축dot>.99, 수동이동/Idle전환/프로필기록, 기존9pose+새검사. 실제재생620표본(보유316), 팔회전0°/손·부품오차1e-6m미만/재고1. core+robot/worker Retry PASS, Error0. 자세자연스러움 사용자평가는 별도.
- 독립검토의 Hits부품누락/다른actor강제자세2건 수정. 최종 replay618표본(보유312/해제후망치33/완료후출구271), 본회전0°/손.000000546m/부품.000005960m·재고1 PASS, ForceReachScope PASS. 추가중요지적없음. 종료는 사용자요청편집을 이어가도록 **Play/Idle/문/잡기/리깅root Move선택**.

### 공정 지점 표시·두 작업자 자세 편집·Idle (2026-11-08)
- [이슈·검증](개발관리/이슈/process-authoring/issues/04-pose-preview-markers-idle.md), [사용법](개발관리/이슈/process-authoring/usage.md). 역할별 이름/색상 기즈모, 경로 UI 간격·신규 기본활성/기존 전체켜기, 고정 리깅 작업자+실제 작업자, 공유 손목/팔꿈치, 실측 팔 도달 범위와 Idle를 구현했다.
- 잡기 탭의 고정 복사본은 EditorOnly/DontSave, 실제 Worker·재고·물리와 분리. W 접촉이동/E 손목회전/팔꿈치 보조점을 편집. 녹색 손끝방향은 손목·손바닥 접근 기준이며 손가락 관절 편집은 아니다.
- Idle는 차량을 정차점, 작업자를 일반 대기에 놓고 자동작업을 억제한다. 편집모드에서 런타임 서비스 생성 없이 동작, 임시 자세가 저작값을 덮지 않는다. 미저장 초안을 Play 시작부터 적용하고 실행/재시도 전에 저장을 강제하지 않는다.
- 오른쪽 문의 기존 직접 작업 위치(0,0,0)는 도달불가였음. 자동 작업위치 초기화/재계산 버튼을 추가. 현재 검증 초안 work 약(-1.390,-.405,2.247), 기존 상체 보정 활성. **초안은 미저장**이며 설정 저장/메인 적용은 사용자가 확인 후 버튼으로 한다. 저장된 원본값과 구분.
- Edit 최종9검사 PASS(기본API/도달여유/복사본/소유권/미러손목/Idle보존/고정복사본/원본물리보존). 최종20배 8조합 matrix 및 core(반복/재고0/재시도/배속복원/리깅) PASS. 전체23공정·새차종·1배속 자연스러움은 여전히 개별 튜닝 대상.
- 대표 grip 최종: 작업자330표본 최대 손목 .09200566m/로봇81표본 접촉 .00000106624m, 각각 재고1·슬롯 refill PASS. 공정 선택 snapshot 초기화 수정 후 robot/worker Retry 전체 PASS. Play→Edit 복사본 참조도 보정 후 Edit9 PASS. Console Error0.
- 로컬 미커밋·외부게시 없음. 다른 아트/씬/설정 변경과 전체 stage하지 않는다.

### 체결 재시도 즉시 선집기 (2026-11-06)
- [이슈·검증](개발관리/이슈/process-authoring/issues/03-retry-immediate-pickup.md). 편집 씬 Retry는 일반 대기 복귀/차량 감지를 기다리지 않고 로봇팔·작업자가 즉시 슬롯으로 향해 집는다. 첫 집기 완료 후 차량 출발, 실제 감지 전에는 부품을 들고 대기하며 체결하지 않는다.
- robot/worker 감지 전 집기·보유·반복Retry 재고복원·진입후완료/각재고1 PASS. 기존 core 회귀 PASS, 재고0 Retry도 통과/미완료·Gate false. 독립검토 Important/Critical 없음. 메인 감지 규칙·기본1회실행·주유 흐름은 유지.
- 로컬 미커밋, 외부게시 없음. 편집씬/Edit 상태로 정리.

### 실행 중 편집·부품 잡기 위치 (2026-11-05, 구현·대표 검증 완료)
- [실행 편집 이슈](개발관리/이슈/process-authoring/issues/01-live-edit-save.md), [잡기 이슈](개발관리/이슈/process-authoring/issues/02-actor-grip-targets.md), [검증 원장](개발관리/이슈/process-authoring/live-grip-plan-2026-11-05.md), [사용법](개발관리/이슈/process-authoring/usage.md). 사용자 ‘작업진행해’ 지시로 보류 해제 후 구현했다.
- **Play 실행 중에도 수치/Scene 드래그 편집·저장 가능. 일시정지·재로드는 필수가 아니다.** 정적 재고는 실제 Transform, 움직이는 주체는 초기 배치 기준점으로 편집해 자동 모션을 저장하지 않는다. 재시도는 처음부터 동작을 다시 볼 때 선택한다.
- **잡기 탭**: ready부품에만 작업자 명시적 왼손/오른손 또는 로봇팔 접촉1점 기즈모. 부품 로컬 수치·드래그·손가락방향·부품별 운반회전. 초기화는 ‘현재 부품에서 잡기 위치 만들기’. 공정 부품 공통 설정이며 기존 차종 그립보다 우선, 해제 시 기존값 복원. 더미/빈슬롯에는 표시하지 않는다.
- 작업자는 슬롯 앞에서 양손 접촉 확인 후 집는다. .3초 이상/양손 wrist목표 각각 .12m 이내,2초 도달불가 시 재고 소모 없이 취소. .35초 운반 전환. 슬롯과 차량 부품의 미러 스케일 차이를 접촉점 좌표에 반영한다. 로봇은 .04m 접근 후 팔끝 접촉점을 유지해 운반한다.
- 기술 PASS: 최종 오른쪽 문5배속 작업자726표본 wrist최대.1127234m/로봇178표본 접촉최대.00000106624m·각재고1/슬롯비움·재충전. 8조합20배 matrix(저장된 새 문잡기 포함), core retry/반복/재고0, live/paused 양방향·Undo·marker·프로필소유권·idle100회·카메라검사 PASS, Console Error0.
- 기존 손 IK 유지. package solver를 켜기만 해서는 도달범위/운반방향 문제를 해결하지 못해 접촉·운반 기하를 수정했다. **전체23공정·새 차종·기본 엔진 자세와 사용자 자연스러움 평가는 미완료**. 아래 과거 엔진 오차 기록을 이번 문 검증으로 대체하지 않는다.
- 종료: ProcessAuthoringScene 단독/Edit/오른쪽 문/작업자/잡기 탭. 오른쪽 문 기본 잡기 값을 공유 프로필에 저장했고 Scene카메라를 ready에 맞췄다. 편집모드/창종료 시 저장 프로필 참조를 보존한다. 이번 코드는 로컬 미커밋·외부게시 없음. 렉 자동보급은 여전히 IDEA_MEMO의 아이디어만 유지한다.

### 공정 편집 조작·가독성 피드백 수정 (2026-11-05)
- [작업·검증 기록](개발관리/이슈/process-authoring/editor-feedback-2026-11-05.md), [최신 사용법](개발관리/이슈/process-authoring/usage.md). 이번4개 피드백은 수정·검증 완료. 아래 엔진 자세 튜닝은 별도 미완료 상태 그대로다.
- **Scene=배치, Game=Play 관찰, 공정 편집 창=같은 설정의 수치·저장·실행**. 창을 연 상태에서 실제 재고/주체 Transform 또는 `편집 기준점`의 집기/대기/정차점을 W/E로 드래그하면 초안 수치가 갱신된다. 숫자도 즉시 실제 배치에 적용된다. 초기 구현은 일시정지 편집이었으나 위 후속 개정에서 실행 중 편집을 지원했다. 자동 움직임은 설정으로 캡처하지 않는다.
- Game 관찰 카메라: 우클릭+마우스 회전/WASD이동/QE상하/Shift가속/휠앞뒤, unscaled. 커서None/visible 유지. 비활성 StarterAssetsInputs의 OnApplicationFocus가 Locked로 바꾸던 원인을 메인·편집씬 NPC에서 제거했다(플레이어·원본프리팹 보존).
- 메뉴는 선택·실행·저장을 고정하고 배치/동선·IK/차종/공통4탭으로 정리. Scene 핸들은 선택대상만 표시한다. 라인 로컬 X/Y/Z와 실제 월드 위치를 안내한다. ReadyDisplay를 직접 선택하면 뒤 더미 대신 집기 기준점을 선택한다.
- 기술 PASS: edit/paused 양방향/슬롯/stock·worker Undo/미저장 공정왕복/idle100회/카메라포커스·unscaled·freecursor, 실제 domain reload 초안/Scene 오차0. 실제 CUA Game→Hierarchy 클릭(Esc없이)/Move핸들드래그.74m→수치갱신/CtrlZ오차0. 기존 프리뷰/8조합20배·재고/메인 Character 회귀 PASS·콘솔0.
- 종료: ProcessAuthoringScene 단독·편집모드·시간1·공정0·재고더미선택·공정편집창 열림. 새 씬 연결은 씬 전환/재로드 시 갱신한다. 이번 수정도 로컬 미커밋이며 외부게시 없음.

### 공정 편집 도구·작업자 정차 체결 (2026-11-04, 기능 구현·기술 회귀 완료 / 자세 튜닝 미완료)
- 진입점: [명세](개발관리/이슈/process-authoring/spec.md), [계획·검증 원장](개발관리/이슈/process-authoring/plan.md), [사용법](개발관리/이슈/process-authoring/usage.md).
- 씬 `Assets/@Scene/ProcessAuthoringScene.unity`, 메뉴 `Tools > CarFactory > Process Authoring > Open Workbench`. 기존 TestPartsScene·WorkerInteractionLab 보존. 편집 씬 하나만 단독으로 Play한다. 메인 게임은 `Assets/Car_Factory/DemoScene/Car_Factory 3.unity`를 단독으로 연다.
- 적용: 현재 카메라 yaw 기준 이동·우클릭 빠른 회전. 메인/편집 씬 공정 작업자24명과 고용 주유원 RobotKyle, 원본FBX/캐릭터프리팹 보존. 실제 skeleton Animator에 손·IK·이벤트 연결, 데모컨트롤러 제거. 구 외형과 미참조 범퍼재고1개는 비활성 Retired 그룹으로 보관했다.
- 공유 프로필:23공정·50주체/실제 레일폭2m/재고·집기슬롯/공통거리/개별대기·작업·로봇목표/감지박스/정차점/바퀴설비/주체별경로/차종별부착점·그립·주유구. 편집 핸들·저장/재로드/Undo·메인적용·차종준비 제공. 작업자 공정만 작업 가능할 때 정차하며 취소·완료에 해제한다. 로봇은 이동 중 체결을 유지한다.
- 기술 검증 PASS: 엔진·문·바퀴·주유×작업자/로봇8조합20배, 바퀴4개/재고4소모, 곡선+리깅/자동반복/재고0/중간재시도/일시정지/.1배/시간복원. 메인 Gate/M2/Character/Services/Feedback 회귀 PASS·콘솔0. 슬롯100회 관리힙0bytes. 에디터 설정보정해제/차종교체·Undo/기존메인dirty보존/저장pose/창재열기 선택복원 PASS. 상세와 최종 carry 수정 뒤의 재검증은 원장 참조.
- 독립검토 Important6건 수정: 도달성·저장Retry·메인주유구·차종프리팹교체·창종료배속·메인dirty저장. 추가로 바퀴부모배율·조기방출, 대기/작업혼용, 엔진앞접근, 운반그립중심 누락(0.5809m→1mm이내)을 실제 검사로 수정했다. Source 아트/설정의 기존 dirty 변경은 이번 완료 범위가 아니다.
- **시각 품질 제한**: package rig는 기본 비활성. 엔진 기본자동그립은 수정 후에도 부착 표본 손목오차약0.892m로 튜닝 필요. 문 표본약0.081m, 주유RobotKyle 약0.109m. 이 값은 특정프레임 관측이며 전체모션 평균/최대나 자연스러움 승인이 아니다. 편집 창이 손목오차를 표시하고15cm초과 경고한다. 그립/작업위치/경로를 도구로 조정한 뒤 전신IK 필요성을 판단한다. 전면 리깅 채택·유료솔버 도입 안함.
- 다음: 사용자 시각평가·공정별 저작 배치/그립 튜닝. 전체23공정/새세단/장시간부하/발미끄러짐 정량검증은 대표공정PASS로 대체하지 않는다. 미커밋 상태이며 이번 착수 범위의 새 커밋·푸시·Notion 게시를 하지 않았다. 기존 아트/설정과 함께 전체 stage하지 않는다.

### 로컬 개발관리 설정·이슈 등록 (2026-11-03)
- 사용자가 설정 적용과 실제 남은 작업 선별·등록을 승인했다. [로컬 이슈 목록](개발관리/이슈/INDEX.md)이 개별 작업의 진입점이며 상세 상태 원본은 각 이슈다. HANDOFF는 현재 진행 위치와 핵심 차단 사항을 연결한다.
- 우선 기술 확인: [worker-avatar/01](개발관리/이슈/worker-avatar/issues/01-helmet-scale.md). 원본 프리팹 읽기 전용 조회에서 Base humanScale0.9779493/Helmet97.80041 차이를 확인했다. 현재 메인 씬 런타임 재현은 미실시이며 원인/수정 완료로 기록하지 않았다.
- 나머지 후보를 기록/코드와 대조해 [모션 채택 판단](개발관리/이슈/worker-interaction/issues/01-adoption-review.md), [저우선순위 재고 배치](개발관리/이슈/part-layout/issues/01-dashboard-trunk.md), [새 세단 Unity 검증·통합 준비](개발관리/이슈/sedan-integration/issues/01-validation-plan.md)를 등록했다. 이슈 등록은 구현 착수 승인과 구분한다.
- 스킬 설정3개는 `개발관리/설정/`, 진입 규칙과 좁은 MD 경로 예외는 AGENTS.md에 반영. CLAUDE.md의 기존 참조와 여섯 상시 문서 역할은 유지한다. Notion은 개발 완료 내역 요약용이며 진행 원본은 로컬이다.
- 이번 작업은 문서/설정과 읽기 전용 확인이다. 기존 코드·씬·에셋 수정, Notion 게시, 커밋·푸시는 하지 않았다. 아래 이전 인계의 당시 검증/미커밋 표현은 이력 맥락으로 읽고 새 이슈와 중복 개발하지 않는다.

### 작업자 상호작용 A/B 테스트 씬 (2026-11-03, 비교용 spike·미커밋)
- 사용자 요청으로 `Assets/Experiments/WorkerInteraction/WorkerInteractionLab.unity` 생성. 메뉴 `Tools/CarFactory/Experiments/Open Worker Interaction Lab`. 기존 공장 씬의 unsaved 상태를 보존하려고 additive로 열며 Play에서만 다른 씬 root를 비활성화한다. 편집 모드 복귀/테스트 씬 활성 상태.
- 동일 차량 앞문·고정슬롯·손잡이·속도의 A(기존 WorkerHandIK)/B(Animation Rigging TwoBoneIK + 사전Reach/부드러운Lift·Place). 3회 자동 NPC 시간제3타 반복. Pause/Restart/관찰카메라 및 Reach/Carry/Place 단계 정지 버튼. 프로덕션 코드/씬/프리팹 채택은 하지 않았다.
- 최종 실제실행 PASS: A/B각3부품완료,각재고4→1/소모3/슬롯비움·재충전,카메라1/AudioListener1,오류·경고0. 전체1323개 수집프레임에서 손목오차A약0/B평균약5mm·최대15mm,팔길이102%초과목표A12/B247. 기술완료가 시각적 자연스러움 우위는 아니다. 기존IK 정확도가 이미 좋으며 새패키지 전면교체의 이득은 미확인; 사전손뻗기와 집기/놓기 전환을 기존IK에도 적용할 가치가 있다. 상체·발·손가락/전부품 일반화 미실시.
- **발견한 원본 Avatar 문제**: 현재 Worker_Helmet Avatar humanScale97.80041 vs 실제뼈 크기. 재생시 손이 약89m 높이로 가는 스케일 불일치. 테스트복사본의 실제local skeleton으로 별도 `TestWorkerAvatar.asset`을 만들어0.9618158로 보정. 원본 FBX/importer/prefab은 건드리지 않았다. 원본 Avatar 재검증은 후속 중요사항(이전 isHuman/isValid 통과만으로 정합 보장 못함).
- 실험 한정 이슈 수정: 낮고 먼 손잡이/운반/작업거리의 도달범위 조정, 동일부모 WristTarget/ElbowHint 중복이름을 Left/Right 고유경로로 수정. Start에서 씬 격리 보강, 애니메이션 발소리 이벤트 리시버 추가. 최종본 새Play로3회 재검증.
- 상세: `임시/WORKER_INTERACTION_SPIKE_2026-11-03.md`. 캡처는 로컬Temp에만 저장. 새커밋·푸시·Notion기록은 하지 않음. 사용자 시각평가 후 실제게임 채택여부 판단.

### 플레이 피드백 + 차량 외피·대기 슬롯·공정 번호 (2026-11-03 구현·검증)
- 저장소 `C:/Users/sky/Desktop/GitClone/CarFactoryTycoon`, 브랜치 `codex/play-feedback-2026-11-02`. 사용자 요청으로 이 채팅의 게임플레이 변경과 문서를 커밋·푸시하고 Notion 개발진행에 기록한다. 정확한 커밋/원격 상태는 Git과 해당 날짜 Notion 기록을 따른다. 외부 아트 FBX·프리팹·텍스처·참고이미지·설정·복구폴더는 변경을 보존하고 이번 코드 커밋에서 제외한다.
- **최신 차량 물리**: 단계형 복합 박스를 폐쇄된 32정점/60삼각형 Convex MeshCollider 하나로 교체. 앞뒤 범퍼 경사 최대40.4도, 엔진룸·캐빈 충돌 내부 채움. 원본 아트/망치 표면은 그대로. 공유 메시를 초기화 때 한 번 bake하고 CarBody11/별도 kinematic body 유지. 원본 삼각 메시 직접 사용이나 외부 패키지 도입 없음. 차량 위 이동·회전 동반 및 점프/텔레포트/풀 생명주기 해제 유지.
- **고정 집기 슬롯**: 26개 재고에 작은 받침대와 대기1개, 뒤에 나머지 재고. 사용자 확정대로 플레이어도 슬롯에서만 집는다. Count는 대기 포함 전체재고, 예약 때0/실제집기 때1차감. 손·그리퍼가 집기 접점에서0.5m 움직이거나 최대1초면 재충전. 체결 완료/콜라이더 이탈에 의존하지 않는다. 리그 손 오프셋은 집기 순간 위치로 보정한다. 재고0 유지/Add 보급 복구.
- 기존 TryConsume/TryTakePortable/Add·표시 인스턴스 SetActive·순위 계약 유지. 운반 부품도 초기 capacity만큼 고정 풀을 준비하고 실제집기/투척/회수/만료 때 재사용. 풀 소진은 집기실패/재고불변. 예약취소/비활성·파괴 대상 해제, 소모후 기존환불/미완료보존 계약 유지. CarController의 부품별 렌더러 배열을 초기 캐시해 작업 배정 때 할당 제거.
- 사용처 확인: PrototypeProcessCrew, Worker/WorkerStation, WheelStation, SupplyManager/SupplyWorker, PlayerAssemblyInteractor, InputManager, FactoryAssemblyM2Checks/FactoryCharacterChecks. 보급은 기존 Count/IsFull/Add 계약을 쓰며 InputManager의 프로토타입 비활성 경로는 부모 PartStack 해석을 유지한다.
- **공정 번호**: 23개 Index TextMesh만 전용 깊이 검사 셰이더/폰트별 공유 재질을 적용. 캐릭터에 가려지며 공유 폰트/HUD 원본은 변경하지 않는다.
- **이전13개 반영**: 우클릭 자유시점과 이동 시작 기준 고정, 몸/운반/손 정렬, 기존 Kyle 걷기·달리기·점프. 망치1초/연타 재시작/UI차단/실제접촉, 레버·터널 접촉 조작 및 full 불규칙 흔들림, RuntimeQueries 그룹·재사용. UI 공통배율/관리자접힘, 실제10초 자동정산. 보급 양손PARTS상자, 가까운 노즐 집기→운반→주유구연결→E유지→반납. 창고 데스크 통로 위치 보정. 새 meta ignore 유지(이미 추적한 meta는 별도).
- **최종 검증**: FactoryPickupSlotChecks 기본/Legacy/PlayerPool PASS, RunCoreGc 100회 0bytes. 실제 첫 공정 사람12→11/로봇11→10 각각 빈슬롯→재충전·완료, 파괴대상 예약해제·재고0/Add PASS. 26슬롯/받침대 중심 오차0/자기 뒤 더미와 교차0.
- FactoryVehicleCollisionChecks PASS: 폐쇄/방향/기하 예산, 앞뒤 경사로 지붕 도달, 엔진룸 착지, 지지 이동/회전/점프, 회전25도 NPC 중앙/옆/앞 겹침 탈출.
- FactoryWorldTextDepthChecks PASS: 실제 Worker_Base 렌더로 텍스트4509→4129픽셀, 남은 텍스트 가시. FactoryAssemblyM2Checks PASS: 실제26슬롯 집기·부착, 도메인77타격/3타·2타·중복금지, 검사/수리/마감/초기화. 물리 타격은 별도 Character/Feedback 검사로 확인.
- FactoryCharacterChecks(true,true) PASS: 누락스크립트0/깨진참조0/Humanoid29,16방향, 점프3상태·1.176m, 노출 앞문 실제타격0→5/허공0/고정그립, NPC실제망치모션·3타·완료1. FactoryPrototypeServicesChecks PASS: 실제보급 이동·하역·예약/양손상자, 수동·고용·자동주유3개경로, 임금/부채/다음날/음향.
- FactoryFeedbackNov2Checks 23항목 PASS 및 FactoryResponsiveChecks 3해상도/실제10초 정산 PASS. 일부 fixture 배치/시간/도메인 API를 사용했다. 전 공정 고속 장시간 자연 플레이·새 빌드 부하 측정 및 주관적 동작 자연스러움은 미검증. 원본 모든 굴곡과 일치하는 콜라이더가 아니라 안전하게 올라설 수 있는 저해상도 외피다.
- 독립 최종검토 Critical/Important 없음. 테스트 후 편집 모드 복귀. 남은 저우선순위: 재고 더미끼리의 대시보드Y90도/트렁크 등 전체 미술 배치, 사용자 손맛·동작 평가. 슬롯과 자체 뒤 재고 분리까지는 이번에 해결했다.
- 설계·계획: `임시/PLAY_FEEDBACK_DESIGN_2026-11-02.md`, `임시/PLAY_FEEDBACK_PLAN_2026-11-02.md`, `임시/PICKUP_COLLISION_PLAN_2026-11-03.md`.

### 아트 — 작업자 A포즈 재생성 (2026-11-03, Claude, 미커밋)
- 이유: 11-02 메시 수술본도 뒷모습 겨드랑이·장갑-엉덩이 메움 면이 어색함(원인: 입력 이미지에서 팔이 몸에 붙음). 상세 ART_DIRECTION.md §9.
- **헬멧 없는 기본 몸 1종만** 생성(커스텀 = 맨머리 몸 + 모자 소품). GPT A포즈 3면도(`AIGen/_Reference/StyleAnchor_v1_Worker/Worker_{Base,Helmet}_APose_Sheet.png`, 입력 `TripoInput/APoseBase_*`) → Tripo 멀티뷰 H3.1(PBR 끔, 50) → 쿼드 리토폴 1만(40) → 자동 리깅 Mixamo 프리셋(20) → FBX(Mixamo, 2k). 110크레딧, 잔액 2,785. Tripo: `studio.tripo3d.ai/ko/workspace/rigging/18cfad97-c86e-411b-b107-10a5f4396335`.
- Blender 검증: 뼈 65개 `mixamorig:*` 이름·계층 동일, 팔 34°, 장갑-엉덩이 간격 6.5cm·연결 면 0, 손/다리 웨이트 혼합 0, 모든 자세에서 바지 끌림·거미줄 없음.
- Unity: `@Resource/Models/Characters/Worker/Worker_Base_APose.fbx` **새 파일**로 임포트(Humanoid, Scale 1.7872, 애니메이션 임포트 끔). Avatar 유효, 키 1.746m, 미매핑은 Eye/Jaw뿐. 씬·프리팹·스크립트 변경 없음.
- **교체 완료 (사용자 승인)**: `Worker_Base.fbx`·`Worker_Helmet.fbx` 내용을 새 모델로 교체(GUID·.meta 유지, Avatar는 새 모델 humanDescription으로 재생성, Scale 1.7872). `Worker_*_BaseColor.png`도 새 텍스처로 교체. 기존 머티리얼(URP Lit, Metallic/Smoothness 0, 노멀 없음) 재연결. 씬 파일은 수정하지 않음(프리팹으로 전파).
- **안전모 소품**: 옛 헬멧 모델에서 잘라낸 `Models/Characters/Worker/Worker_HardHat.fbx`(328면, 크레딧 0) + `Worker_HardHat_BaseColor.png` + `Materials/.../Worker_HardHat.mat`. `Worker_Helmet.prefab`의 `mixamorig:Head` 자식으로 부착(localPos (0.00056,0.08729,0.00404), rot quat (-0.057543,-0.764650,-0.068948,0.638158)). 콜라이더 없음.
- 검증: AuditScene 누락0·깨진 참조0·휴머노이드29, FactoryCharacterChecks(contacts=true,npc=true) PASS(실제 망치 접촉 0→5, NPC Mixamo 망치 재생·자동3타·완료1), 런타임 오류0. 플레이어 앞·뒤, NPC 3방향 캡처 확인.
- 백업: 11-02 메시 수정본은 세션 임시 폴더(`backup_v2_meshfix`)뿐이다. 원래 Tripo 원본은 git HEAD에 있다.
- 남은 것: `Worker_Base_APose.fbx`(임포트 확인용 중복본) 삭제는 사용자 확인 후. 안전모는 옛 Tripo 모양(윗면 돌기 2개 유지)이며 단면 쉘이다. 실제 플레이 손맛·발 자세는 사용자 확인.

---

### 진행 중 — 차량 부품 트랙 (아트, 2026-10-29~11-01)

**한 줄 상태**: 새 세단(`Car_Sedan`, 길이 3.8m)의 SplitV5 분해와 Tripo 부품 대응표는 완료 기록이 있다. 남은 Unity 검증·게임 통합 준비는 [sedan-integration/01](개발관리/이슈/sedan-integration/issues/01-validation-plan.md)에서 관리한다. 대응표를 다시 작성하지 않는다. 현재 차량 풀은 기존 `CarModel_Origin`을 사용한다.

#### 사용자가 확정한 결정
- **차량 앵커**: "통통 세단" 3면도(크림 지붕 + 뮤트 블루 하부) → Tripo 멀티뷰 H3.1 → 쿼드 리토폴 6,282면 → FBX(텍스처 2k). 테일램프 빨강은 승인된 예외. **세단을 다시 생성하지 않는다.**
- **크기**: 원본 크기(길이 3.8m, 높이 2.03m)를 쓴다. 기존 차(4.78m)에 맞춰 키우지 않는다. 대신 대차·흔들기·방수 테스트를 새 차에 맞춘다.
- **`Frame_1` = 터널에서 들어오는 빈 차체 껍데기**(문·후드·트렁크·램프·미러·그릴·유리·범퍼가 모두 빠진 상태). 바닥 차대가 아니다. 작업자가 엔진부터 부품을 붙여 나간다.
- **프레임에서 떼어낸 것은 모두 별도 부품**이어야 한다. 프레임 속은 비어 있어야 한다(엔진룸 포함). 속 채움 판은 쓰지 않는다.
- **뒷문도 별도 부품**(문 4개). **헤드램프 사이(그릴)도 뚫고 그릴은 부품**으로 둔다.
- **부품 종류·개수는 기존 `PartType` 27종에 묶이지 않는다.**
- **도색 부스는 임시 세팅**이다. 이후 새 프레임은 회색 먼지를 벗겨 현재 색으로 바뀌는 연출로 간다. 텍스처에 구워진 투톤 색은 걱정하지 않는다.
- **내부 부품 디자인**: 시트·엔진·대시보드·바퀴·엔진 덮개는 프라모델 시트(`Car_PartsSheet_v4_Plamodel.png`) 디자인을 사용자가 선호한다. **시트는 팔레트 밖이어도 갈색 유지.** 하체는 `Part_Underbody_v1.png`(차축 + 배기관·머플러)를 채택했다.
- 차를 높이 올리고 작업자가 밑에서 위를 보며 망치질하는 작업 아이디어가 있다. 그래서 하체 부품을 유지한다.

#### 현재 결과물 (경로는 `CarFactoryTycoon/Assets/` 기준)
- **모델**: `@Resource/Models/Vehicles/Car_Sedan.fbx`, `@Resource/Textures/Vehicles/`, `@Resource/Materials/Vehicles/Car_Sedan.mat`, `@Resource/Prefabs/Vehicles/Car_Sedan.prefab`. 임포트 툴은 `@Scripts/Editor/CarModelSetupTool.cs`(Tools ▸ CarFactory ▸ Vehicles ▸ Setup Car Models)이다.
- **분할 툴**: `@Scripts/Editor/SedanPartSplitter.cs` + `@Scripts/Editor/Data/SedanSplitDefinition.json`. 메뉴는 Split Sedan Parts / … - Verify Screenshots이다. `SedanSplitDefinition_Stage3Test.json`은 구버전 시험 설정이라 참고용이다. `CarPartSplitPoC.cs`와 `Vehicles/Experiments/` 폴더는 첫 개념 증명(속 채움 방식)이라 **쓰지 않는다.**
- **분할 결과**: `@Resource/Models/Vehicles/SedanParts/`
  - `Car_Sedan_Frame`과 부품 17개: Door_FL/FR/RL/RR, Hood, Trunk, Bumper_F/R, Windshield, RearWindow, Headlight_L/R, Mirror_L/R, Grille, Taillight_L/R.
  - `Car_Sedan_SplitParts.json`에 부품별 assembledPos(차량 루트 로컬)·힌지축·보정 평면이 들어 있다.
  - 프리팹: `@Resource/Prefabs/Vehicles/SedanParts/Car_Sedan_Assembled.prefab`, `Car_Sedan_Exploded.prefab`. 내장 재질: `@Resource/Materials/Vehicles/SedanParts/Car_Sedan_Interior.mat`.
  - 조립 상태 외관은 원본 대비 화소 차이 0.0047%(허용 0.1%)이다. 새 부품 7개는 열린 모서리 0이다.
- **참고 이미지**: `@Resource/Models/AIGen/_Reference/StyleAnchor_v1_Car/`
  - 3면도, 4종 시안, `TripoInput/`.
  - `Parts/`: GPT 부품 시트 v1~v3, 프라모델 시트 v4, 1차 개별 부품 이미지 5장(`Part_*_v1`), 하체, 목표 빈 프레임(`Target_EmptyFrame.png`).
  - `Parts/Crops/`: 프라모델 시트에서 자른 5장.
  - `Parts/`는 Unity가 꺼진 상태에서 넣어서 `.meta`가 없다. Unity를 열면 생성되므로 그때 커밋한다.
- **가이드 문서**: `에이전트문서/임시/VEHICLE_PART_SPLIT_GUIDE_2026-10-29.md` — 평면 클리핑 원리, 다른 차량 적용 절차, 확인된 함정(정점 7.4mm 격자, 텍스처 보정 실패 위치, 원형 램프 다각형, 경계 평면 공유 금지 등).

#### 알려진 문제 (미해결)
- **바퀴 미분리**: 프레임에 원래 바퀴가 그대로 있다. 평면 절단은 휠하우스와 이어져 있어 비권장으로 판정됐다(열린 모서리 24~38개).
- **사이드미러**:
  - 떼면 문 창틀 앞모서리에 약 3×4cm 구멍과 유리 모서리 띠가 드러난다(마개판 필요).
  - 미러 부품 뒷면이 지저분하다.
- **테일램프**: 떼면 트렁크 쪽에 작은 빨간 조각이 남는다. 바깥쪽에 차체 옆면 플랜지가 1.8cm 붙어 있다.
- **그릴·램프 두께**: 그릴과 헤드·테일램프는 두께 약 10cm의 꽉 찬 덩어리다(뒷판 방식).
- **프레임 실내**:
  - 바닥 가운데에 둥근 융기가 있고, 트렁크 바닥에 주름이 있다.
  - 뒤 휠하우스가 시트 등받이처럼 보인다.
  - 비다양체 341개(아치 양면). **프레임에 MeshCollider를 쓰지 말고 박스 콜라이더를 쓴다.**
- **원본 FBX Read/Write 꺼짐**: 플레이 중에는 툴이 원본을 못 읽는다. 툴은 편집 모드에서 실행한다.

#### 다음 할 일 (순서대로)
0. **[완료 2026-11-03] 부품 대응표** — `임시/VEHICLE_PART_SPLIT_GUIDE_2026-10-29.md` 끝 "Tripo 분할 대응표" 섹션. 결론:
   - 바퀴 4개는 Tripo 조각을 그대로 쓸 수 있다(RR은 2조각 병합).
   - 앞유리·뒷유리·헤드램프·그릴은 그대로 쓰거나 병합만 하면 된다.
   - 문·후드·트렁크·범퍼·Taillight_R은 Tripo로도 이음선이 맞지 않는다 → **현재 평면 절단을 유지**한다.
   - 미러 구멍은 Tripo로도 남는다 → 마개판이 필요하다.
   - GLB에는 UV·텍스처가 없다(색을 다시 구워야 함).
   - 권장 경로는 **0크레딧**이다:
     - 바퀴 1개를 Blender에서 1~1.5k로 줄이고 BaseColor를 구운 뒤 4개로 복제한다.
     - 조각 번호를 옮겨 프레임에서 바퀴 면을 제거한다.
     - Taillight_L 평면을 조각 39 경계에 맞춘다.
   - 따라서 아래 1·2번(Tripo 브러시·리토폴 약 800크레딧)은 **하지 않는다.**
   - 정합: `p_unity = 3.880 × p_gltf + (-1.2, 13.1, -2.3)mm`. GLB 원본은 Downloads의 `Car_Sedan_TripoSegParts.glb`이다.
   - **베이크 시험 성공 (11-03)**: Tripo 조각을 정합 → 톱니 정리 → 면 수 축소 → Smart UV → Car_Sedan BaseColor를 Cycles로 베이크(케이지 3cm). 바퀴 5k는 바로 쓸 수 있고, 1.5k는 휠캡이 각져 보인다. 헤드램프는 깨끗하지만 조각 35에 붙은 차체 살을 먼저 잘라내야 한다. 산출물은 세션 임시 폴더 `carseg/bake_out/`(Unity 미확인)이다. 위험도별 부품 분류는 `VEHICLE_PART_SPLIT_GUIDE` 대응표에 있다. 저위험 부품 전체는 약 반나절, 0크레딧. 주의: `Car_Sedan.fbx` 머티리얼의 텍스처 경로가 깨져 있어 `Car_Sedan_BaseColor.png`를 직접 지정했다.
1. ~~**Tripo 분할 결과 → 부품 대응표**~~ (위 0번으로 대체)
   - 주소: `https://studio.tripo3d.ai/ko/workspace/segmentation/ca07f7ab-6690-4961-8552-dbaad57ba22d` (사용자 계정, Pro 플랜)
   - 정밀 모드 결과: 62조각, 180,025면. **세단과 같은 생성 결과의 고해상도 원본이라 위치가 우리 차와 겹친다.**
   - 시험 때 확인된 분리 상태:
     - 깔끔하게 분리: 바퀴 4개 각각, 유리, 미러, 헤드·테일램프, 뒤 범퍼.
     - 쓸 수 없음: 문·후드·트렁크·지붕이 **색 띠(크림 위/파랑 아래)**로 갈렸다.
     - 병합 필요: 앞 범퍼가 좌우 두 조각이다.
   - 화면 도구:
     - 하단: **브러시**(경계 칠하기), **병합**(조각 2개 이상 선택 시 활성), **무료 재시도 ×3**, 저장.
     - 조각 메뉴(…): 삭제만 있다.
     - 왼쪽 **파트 보완**: "빠른 막기"(열린 부분을 막음) / "AI 보완"(Beta, 구독 기능, 가려진 면까지 닫힌 메쉬로 보완). 둘 다 비용 미확인.
   - 할 일: 조각을 하나씩 선택해 부품 대응표를 만든다. 병합·브러시로 문·후드·트렁크를 패널 이음선 기준으로 다시 나눌 수 있는지 판단한다.
   - **"분할 시작"(40 크레딧)·파트 보완·저장 버튼은 누르지 않는다. 비용을 확인해 사용자에게 먼저 보고한다.**
   - Chrome 창을 최대화해야 한다(좁으면 3D 화면 오른쪽이 잘려 캡처 불가). Claude 확장과 Tripo 로그인이 필요하다.
2. **사용자 승인 후 파트 보완 + 리토폴**: 리토폴은 부품당 약 40 크레딧이라, 약 20개면 약 800 + 보완 비용이다. 10-29 기준 잔액은 2,695.
3. **Unity 통합**
   - Tripo 부품 경계에 맞춰 프레임 구멍을 다시 정의한다. 분할 경계를 우리 메쉬로 옮겨 그 영역을 지운다.
   - 기존 안쪽 벽·휠하우스 아치·가림판은 유지하고 화소 비교로 검증한다.
   - Tripo로 안 되는 부품은 현재 평면 절단 결과를 유지한다.
4. **내부 부품**
   - 시트·엔진·대시보드·바퀴·엔진 덮개를 프라모델 시트 디자인으로 GPT에 다시 그리게 한다. 조건: 모양 유지, 무광(하이라이트·금속 반사 제거, 은색은 회색), 단일 오브젝트, 1024².
   - GPT는 한 요청에 여러 장을 안정적으로 못 만든다. 한 대화에서 부품별로 순차 요청한다(입력은 `Parts/Crops/`).
   - 그다음 Tripo 이미지-3D로 만든다. **엔진 1개 먼저 시험**(약 50 크레딧, 승인 필요).
   - Claude가 ChatGPT를 조작하려면 사용자가 Chrome에서 로그인해 둬야 한다.
5. **게임 적용 (사용자 확인 후)**
   - 새 차 프리팹: Car_Sedan + 대차 복사(x 약 0.88배, z 약 0.80배) + CarController/Rigidbody/루트 트리거(약 2.1×2.6×4.1).
   - 새 PartType·AssemblyPartDataSO(부품 종류 증가).
   - `CarPool.cs:11` 하드코딩 경로를 직렬화 필드로 바꾼다.
   - `WaterInspectionFeedback.cs:243-250` 하드코딩 아크 범위를 루트 콜라이더 기준으로 바꾼다.
   - 흔들기 WheelPad/Piston ×4를 새 바퀴 좌표로 옮기고 `InspectionLineSetup.cs:45`를 맞춘다.
   - 방수 수조 깊이와 VFX 범위(약 0.8배)를 맞추고, 지붕 높이 2.03m가 수면 아래로 들어가는지 확인한다.
   - Car 태그를 확인한다.
6. **정리**: `Assets/Screenshots/`(SplitV2~V5 캡처·분석용), `Assets/Scenes/CarCompareTemp.unity`, `Vehicles/Experiments/`는 사용자 확인 후 삭제한다. 커밋하지 않는다.

#### 잘못 판단하기 쉬운 것
- `Frame_1`을 바닥 차대로 해석하지 말 것. 빈 차체 껍데기다.
- **원본 Tripo 메쉬는 속이 빈 껍데기**다. 예전 실내에 보이던 시트·엔진 같은 덩어리는 우리가 만든 안쪽 벽 오프셋의 산물이었다(10-29 확인, 정리 완료).
- Tripo 분할을 처음부터 다시 돌리지 말 것. 기존 결과를 브러시·병합으로 편집한다. 다시 돌리면 40 크레딧이 든다.
- GPT 부품 시트의 껍데기·문은 차 모양이 달라 쓰지 않는다. 프라모델 시트(v4)는 해치백형이라 외장은 안 맞고 **내부 부품 디자인만** 쓴다.
- 색은 이미지 단계에서 정한다. Tripo 재텍스처는 쓰지 않고, Unity 틴트는 약간의 조정만 한다.
- 이 트랙의 결정은 아트 작업이며, 프로토타입 마일스톤(M1~M4)의 조작감 피드백 작업과 별개다.

### 최신 완료 — 2026-10-29 새 작업자·Mixamo 연결

- 플레이어 Worker_Base, 공정26명+보급1명+주유1명 Worker_Helmet. 루트 유지/본·IK·Avatar 재연결/레이어10·8, 필수 에셋 포함. WorkerModelSetupTool 및 새 모델 임포트 변경 금지 유지.
- 모션13개, 방향별 이동/달리기·접지 점프3단계·오른손 고정 망치. 소스 XBot Avatar→Humanoid→캐릭터의 새 Avatar 방식으로 리타겟(사용자 승인). 플레이어 실제 접촉, NPC 기존 자동3타 유지.
- 관리자 패널 C/1/2/+1000, Esc 커서 해제. 연기·스파크·투척 부품 벨트 이동·NPC 차량 충돌·근접 배지·분산 파손·대차 동반 하강 적용.
- 기술 검사 통과, 깨진 참조/누락0·29 Humanoid·실행 오류/경고0. 세부 수치/모션/한계는 `임시/WORKER_MODEL_ANIMATION_REPORT_2026-10-29.md`.
- 다음: 사용자 손맛·미세 포즈 피드백. 전체 자연 완주, 모든 부품별 작업자 포즈, 실제 빌드 목표 해상도/다수 차량 인원 성능은 미확인. 편집기 빈 라인 약30FPS이며 배칭 병목 단정 금지. 검증 전 게임 방향 표기는 유지.

## 1. 현재 상태 — 2026-10-27 방향 전환

- **게임 방향이 바뀌었다.** 탑다운 "사람 관리 → 전 라인 로봇화 엔딩" 타이쿤에서
  **1인칭(또는 근접 3인칭) 작업자로 혼자 시작해 고용·자동화로 하루 처리량을 끌어올리는 B급 공장 게임**으로 전환.
  - 확정 설계 전체: **`GAME_DESIGN.md`** (규칙·결정 이력 20건·프로토타입 사양·미결 항목)
  - 전환 경위·근거 자료: `과거논의사항/` (Codex·Claude 분석과 비교 문서)
- **M1~M4 구현 및 기술 확인 완료.** M1 `4c5538a`, M2 `b3f5d84`, M3 `e116f45`는 main에 푸시했다. M4는 미체결 붉은 표시·카운터, 바닥 부품 수명/손실, 08~22시 하루·선택 특근·정산·하루 미션과 임시 업그레이드 구매를 연결했다. 자연스러운 직접 플레이와 손맛은 사용자 피드백으로 반복할 단계다.
- 상태: **M1~M4에 누락됐던 보급자 고용/운반·주유 플레이 연결·임시 작업음을 추가 구현하고 통합 확인했다(2026-10-28). 조작감은 기능 구현 이후 사용자 플레이로 확인하며, 방향 확정·2단계 그릴미는 아직 진행하지 않는다.**
- **아트 방향 확정 (2026-10-28)**: "따뜻한 그림책 같은 공장(Cozy Industrial)". 근접 시점 + AI 에셋 통일성 + B급 톤이 근거이며 빨강은 미체결 표시 전용이다. 프로토타입 범위(새 에셋 없음)는 그대로다. 상세는 `GAME_DESIGN.md` 3-1, `ART_DIRECTION.md`, `ASSET_GENERATION_PROMPTS.md`(둘 다 상시 문서로 승격됨). 셰이더 결정(2026-10-28 사용자 확정)은 Flat Kit 구매, 아웃라인은 유료 추가 없이 Flat Kit 내장 Outline vs Bill-SSOutline(MIT)을 룩데브에서 비교해 택1, Linework는 구매 안 함이다. 셰이더 세부 튜닝은 에셋 생성 후이며, All In 1 3D-Shader는 라이선스 확인 전 사용 금지다.
- **그릴미 1단계 완료 (2026-10-27)**: 프로토타입 착수에 필요한 결정을 모두 확정(`GAME_DESIGN.md` 6장 21~35, 2장 세부 수치, 7장 사양·작동 확인 표). 튜닝 수치는 프로토타입 후 2단계 그릴미(`AGENTS.md` "설계 결정 2단계 원칙", `GAME_DESIGN.md` 8장 12개).
  - 프로토타입 = **라인 전체 + 기존 23공정 그대로 + 작업자·로봇은 고용 시 배치**. 현재 씬 수치는 구 방향 배치라 전제가 아니며, 레이아웃은 프로토타입 후 씬을 보고 판단.
  - 판정 질문·재미 로그는 폐기. 프로토타입은 "설계한 상황이 만들어지는가"를 작동 확인 표로 확인.

## 2. 다음 할 일 — 프로토타입 마일스톤 (순서대로)

> 진행법: 세션 시작 시 "HANDOFF.md 읽고 M?진행". 프로토타입 각 단계의 구현·필요한 기술 검증 완료 후 차단 문제가 없으면 문서 갱신 → 커밋·푸시 → Notion 정리까지 별도 확인 없이 진행한다(2026-10-27 사용자 상시 승인). 손맛 피드백은 사용자 플레이로 반복한다.
> **브랜치는 새로 만들지 않는다. 현재 브랜치(`main`)에서 그대로 작업한다(사용자 결정 2026-10-27).**

| 단계 | 내용 | 완료 확인 |
|---|---|---|
| **M1 라인 (구현·기술 확인·커밋/푸시 완료)** | 빌드 설정 첫 항목에 메인 씬 등록, 라인 전체 복원, 시작 시 작업자·로봇 없음, 사람 공정 정차 게이트 제거(흐름형), 바퀴 흐름형, 터널 대기열 투입(상한 5), 레버(정지·저속·고속), 작업 구간 6m, 흔들기 마감, 밸런스 수치 SO 분리 | 탑다운 카메라로 차가 흐르고 미체결 차가 흔들기에서 폐기 |
| **M2 플레이어 (구현·기술 확인 완료)** | 캐릭터 이동·달리기·점프, 시점 2개(Cinemachine), 벨트 상대 운동, 들기 1개·던지기·줍기, 충돌 레이어(2-6 E-2), 부착 + 클릭 망치질 | 혼자 1대 출고 가능 (**손맛 피드백 반복 구간**) |
| **M3 고용 (구현·기술 확인 완료)** | 공정 현장 클릭 NPC 고용, 피로 공식(2-7), 로봇 구매 1,000 + 스파크 3회 | 몰아 넣으면 NPC가 놓치고 플레이어가 수리 가능 |
| **M4 하루 사이클 (구현·기술 확인 완료)** | 붉은 표시, 미체결 카운터, 바닥 부품 수명·깜빡임·손실, 10분 하루, 정산, 미션, 임시 경제 | `GAME_DESIGN.md` 7장 작동 확인 표 전체 |

끝나면 사용자 방향 확정 → `AGENTS.md` '검증 전' 표기 제거 → **2단계 그릴미**(`GAME_DESIGN.md` 8장).
- **2단계 그릴미 프롬프트**: `에이전트문서/임시/GRILL_ME_PHASE2_PROMPT_2026-10-27.md` — M4 완료·사용자 방향 확정 후 본문을 그대로 붙여 넣어 시작한다.

**다음 진행**: 2026-10-28 사용자 플레이 피드백(레버·망치·E 유지 부착·터널 피드백·설비 충돌·횡단·물리 파손)을 구현/기술 확인했다. 수정본의 조작감 피드백을 받고, 방향 확정 뒤 2단계 그릴미로 넘어간다. 검증 전 표기는 유지한다.
- 실행: `Car_Factory 3` Play. 첫 공정 통로에서 근접 3인칭 시작. WASD 이동 / Shift 달리기 / Space 점프 / 마우스 시선 / C 1·3인칭 / Tab 지도 / Esc 커서 해제, 클릭으로 복귀.
- 작업: 조준 후 E로 스택에서 1개 집기·바닥 부품 줍기·차량에 부착(조준 + E 유지 2초). 빈손 좌클릭으로 자유 휘두르기, 실제 망치 접촉으로3단계 체결(강화는2＋1). G 던지기. 터널/레버도 가까이서 조준 후 E. 지도에는 M1 임시 투입·속도 패널 유지.
- 시작 위치는 첫 NPC의 통로 위치이며 벨트 위가 아니다. 밸런스/이동 임시값은 `Assets/@Scripts/Data/PrototypeBalanceSettings.asset`. 공정 고용/로봇 UI는 M3 구현. 망치 3→2타·라인 최대 속도 구매는 같은 현장 창에 연결했다. 가격과 증가 곡선은 M4 SO 임시값이며 최종 확정 전이다.
- 차량 수리 기한은 흔들기 캡처, 이후 수리 불가. 주유는 출고 전 게이트에서 차량을 멈추고 빈손 E 유지로 직접 처리하거나 현장 F로 고용/자동화한다. 방수 구형 보너스는 0이며 출고 1대 수입은 SO의 100이다.
- 기술 확인: 실제 재고 26부품·77회 타격, 2/3타·연타 제한·부분 체결 수리·마감/재사용, 벨트 상대 운동·점프·지도와 두 시점·물리 접촉 확인. API 검증 중 이동은 Teleport했고, 검사 앞 배치 후 흔들기→방수→출고 흐름을 확인했다. 자연 보행으로 1대 완주하는 사용자 플레이는 미확인.
- M1의 Play 종료 매니저 재생성 경고와 PaintBooth 레이어 자동 보정 경고를 M2에서 수정하고 최종 Play 종료 오류·경고 0 확인. 기존 일부 구 코드/외부 패키지의 사용 중단 API 컴파일 경고는 유지.
- 원격/구 방향 UI·계약 납품·단계적 공장 확장 작업을 이어서 완성하지 않는다. 구 저장 데이터를 삭제하지 않고 프로토타입에서 읽기·쓰기를 우회한다.
- 아래 4장 "직전 인계(구 방향)"는 참고용이며 할 일이 아니다.


### M3 현장 고용·자동 체결 인계

- 각 공정 통로의 번호 표지판에 가까이 가서 조준 후 **F**로 고용 창을 연다. 고용 순서 자유, 사람 고용비 0 / 로봇 1,000(SO 임시값). 작업 중 전환·중복 구매·자금 부족 구매는 차단한다. 사람 선행/`experienced` 제한은 2단계 판단 전까지 적용하지 않는다. 매 Play 시작은 23공정 모두 미고용·저장 우회·시작 자금 0이다.
- `PrototypeProcessCrew`가 M2 부착/부분 체결 상태와 실재고를 사용한다. 기존 WorkerStation/WheelStation의 정차·연속 작업과 StationController 자동 작업을 꺼 중복 실행을 막고 로봇 IK/바퀴 하드웨어는 유지한다.
- 사람은 재고 왕복 → 부착 1초 → 망치 3타. 간격 `0.5×(2−컨디션/100)`, 부품 완료마다 −25, 차량 없는 구간에서 초당 +5. 컨디션 0도 느리게 계속 작업하며 구형 강제 휴식/품질값은 사용하지 않는다. 특근/근무 종료 연결점 `SetDutyStatus`를 M4 하루 시계에 연결했다.
- NPC/로봇은 공정부터 6m 이내에서만 작업한다. 부착 전 놓치면 임시 부품을 취소하고 재고 반환, 부착 후 놓치면 진행도를 남겨 흔들기 캡처 전까지 플레이어가 수리한다. 로봇은 실제 팔끝이 부품 표면에 닿아야 스파크 3회 진행. 부착 0.6초/스파크 간격 0.25초는 SO 임시값이다.
- 바퀴는 정차/리프트 없이 사람 2명 또는 로봇 4대가 4부품을 처리한다. 기존 로봇 위치/관절 설정은 이동하지 않았다.
- 기술 확인: `FactoryCrewM3Checks` 통과 — 자유 순서/무료 고용, 로봇 차감/중복/자금 부족/작업 중 전환 차단, 피로 100/50/0 공식, 3타·−25, 2/3타 이탈 후 플레이어 수리, 빈 구간 회복, 실제 로봇 접촉·3스파크, 사람 2명 바퀴4개·12타·각 컨디션50, 근거리/지도/원거리 UI·입력 복귀. 별도 실제 이동에서 저속 정상 체결/고속 피로 놓침, 바퀴 로봇4대·12스파크 완료를 확인했다. 실행·종료 오류/경고0. 진단 차량 배치와 플레이어 이동은 API를 사용했으며 자연 보행 완주는 미확인이다.
- 신규 주요 파일: `PrototypeProcessCrew`, `PrototypeAssemblyEffects`, `PrototypeCrewHandIK`, `FactoryHiringUI`, `FactoryHiringSetup`, `FactoryCrewM3Checks`. 수정: ProductionProgression/Worker/StationController/AssemblyPart/FactoryPlayerController/PrototypeBalanceSettings 및 메인 씬 표지판23개.
- 보급은 2026-10-28 보완으로 연결했다. 시작 보급자 0명, 창고 F로 고용한 인원이 기존 NavMover/창고/실재고 보급을 담당한다. 꺼진 구형 WorkerStation과 무관하게 플레이어 전용·로봇·바퀴 재고도 대상이다. 아래 보완 인계 참고.
- 담당: Sol 핵심 체결/피로/IK·통합·검증·기록, Luna(`gpt-6-luna`, high) 자유 고용 API·현장 UI/표지판·검증 도구. Astra 호출 없음.

### M4 하루·경제·표시 인계

- `PrototypeDayCycle`: 기본600초가08~22시. O키 또는 지도 HUD 버튼으로 당일 특근ON/OFF. 기본OFF라20시 사람 작업 중단, 로봇/플레이어는 계속 작업한다. 특근ON이면22시까지 사람 작업·완료 부품당컨디션−50. 다음 날 특근OFF로 초기화.
- 실제 사람 배치 시간에 비례해 정규/특근 급여 누적(12시간전체30, 특근시간분1.5배), 바퀴 공정2명은2명분. 22시 정규/특근액 각각 올림해 차감. 로봇 전환 전까지 누적한 급여는 유지한다. 선택 창·배속 UI·라인 입력이 정산 정지를 풀지 못하도록 연결했다.
- 우측 상단 DAY/가상시각/잔액/미체결/하루3대미션 표시. 정상 출고만 실제 SellCar 이벤트로 집계하여100씩 수입, 목표 도달 시+300 하루1회. 일반 Earn은 미션 대수에 포함하지 않는다. `EconomyManager.Charge`는 급여/손실을 음수까지 차감, TrySpend는 잔액 부족/음수 비용 거절. 적자면 무료 고용도 차단하고 다음 출고 수입으로 회복.
- 22시 정산: 출고·미션 수입, 정규/특근 급여, 손실, 구매, 순수입·잔액. 정산 중 시뮬레이션 정지, 다음날 버튼으로08시 재개. 차량/재고/대기열/부분 체결/고용/컨디션/업그레이드 유지, 하루 장부만 초기화한다. 야간 진행·주간/월간·저장은 범위 밖.
- 미체결 붉은 메시/카운터는 해당 공정6m창을 지나고 흔들기 캡처 전인 차만 표시. 미래 공정은 표시하지 않는다. 원본 부품 활성/체결/재고 상태는 바꾸지 않는 메시 프록시라 부착/수리를 방해하지 않는다. 수리·풀 반환·마감 때 해제.
- 던진 바닥 부품 누적300초 수명, 마지막30초점멸. 들고 있으면 누적시간 멈춤/표시 복원, 재투척 시 남은 수명부터 계속. 만료 시손실10 한 번만 차감. 정상 체결 소비/일반 파괴/Play종료는 차감 안 함. SO로 시험 수명 조정 가능.
- 현장 F창에서 망치3→2타100(1회), 라인 최고속도×1.25 첫150/후속가격×1.6(올림) 구매. 비용은 SO 임시값이며2단계에서 확정한다. 작업자·로봇은3타 유지.
- 통합 검증 `FactoryDayM4Checks.Run()` 통과: 실제 정상차3대 출고/중복완료 차단/미션1회, 업그레이드 비용과 효과, 경고점멸/줍기중지/재투척/만료 중복차감없음, 프록시 비파괴/카운터/수리/마감/풀반환,20시퇴근/특근/급여정산/다음날/적자회복. 실제 사람 특근 작업3타에서컨디션100→50, 정산 중 SetScale/StepUp/StepDown 차단과 재개1배 별도 확인.
- 제한된 속도 샘플 `FactoryLineM4SpacingChecks`: 차량4대·1/5.96/35.53m/s·각2게임초에서 경로상 최소간격6.400m, 인접CarBody 박스 관통0.0000m. 고속 절대 한계와 투척물 관통 한계까지 검증한 것은 아니다.
- 모델 분담: Sol 하루/경제/급여/임시업그레이드·UI연결·검증/기록, Luna(gpt-6-luna/high) 바닥 부품 수명, 별도 Luna(gpt-6-luna/high) 미체결 표시. Astra 호출 없음.
- **조작감 확인은 전체 프로토타입 구현 이후 사용자 플레이로 한다(최신 지시).** 기술 테스트의 차량 배치·시각 진행은 API/진단용이며 자연 보행 완주·조작감·정식 UI 품질을 확인한 것은 아니다. 본편 가격·레이아웃·미션 페이싱·고속 물리 절대 상한은 후속 검토 대상이다.
### 프로토타입 누락 보완 — 2026-10-28

- 이전의 '프로토타입 모두 완료' 보고는 M1~M4 표만 보고 전체 설계와 대조하지 않아 보급·주유·임시음을 빠뜨린 것이었다. 이번에 아래 기능을 보완했다. 확인된 사실과 사용자 조작감 피드백을 구분한다.
- 창고의 SUPPLY 표지판을 조준하고 F: 보급자 1명씩 무료 고용(일당 적용). 비활성 템플릿은 인원에 포함하지 않는다. 처음은 혼자/보급자0/주유인력0/로봇0이다. 보급은 씬의 물리 재고 파일27개를 수집하며, 꺼진 구형 공정/바퀴/로봇/플레이어 전용 재고에도 적용된다. 부족한 재고 비율→창고 거리 우선, 파일마다 예약1명. 기존 운반량/이동/적재 시간은 임시값을 재사용한다.
- 보급자는 20시 퇴근/특근 선택/22시 정산/다음 날 근무를 따른다. 퇴근 시 예약을 해제하고 화물을 보존한다. 재개 시 같은 파일을 다시 예약해 배송하거나, 이미 가득 찬/다른 인원이 예약한 대상이면 무한 창고로 반납 처리 후 복귀한다. 바닥에 던진 부품은 줍지 않고 스택만 채운다.
- 주유 게이트를 활성화했다. 미고용/퇴근 시 차가 주유 대기하며, 포트 근처3.5m에서 빈손으로 E를 유지해 직접 주유한다. 손을 떼면 진행을 멈추고, 멀리 벗어나면 연결을 취소하여 대기로 돌아간다. 기존 노즐/호스/게이지를 사용한다. FUEL 표지판 F에서 작업자0원 또는 자동 주유1,000 구매. 작업 중 변경·중복·적자 구매 차단. 주유 시간은 SO 임시값 수동4.5초/자동2초(+연결/해제 시간), 조립 구간과 달리 기존 주유 정차 구조를 유지한다.
- 보급자와 고용한 주유 작업자도 일당/특근 장부 인원에 포함한다. 자동 주유는 사람 급여 누적 대상에서 제외한다. 주유의 구형 강제 휴식/컨디션 감소는 프로토타입에서 사용하지 않는다(조립3타 피로와 구분). 설비 가격은 기존 prototype robotPrice를 공유한다.
- PrototypeWorkAudio: 외부 에셋 없이 작은 임시 합성 타격/완료/강화 소리, NPC/로봇 Pulse와 플레이어 성공 타격에1회 연결. 공간 음원6개 풀, 클립 캐시/종료 정리. 2타 강화는 기존 망치 크기 변화에 더해 다른 음색/음량을 사용한다.
- 검증: FactoryPrototypeServicesChecks 통과. 현장/지도 제한, 실재고 수집, 실제 적재·운반·하역, 퇴근 화물 보존/예약 해제/재개, 두 보급자의 바퀴 재고 예약 충돌 방지, 직접/사람/자동 주유, 작업 중 변경 무차감, 고용/자동화 비용, 정규/특근 급여·다음 날·부채 차단/상환, 실제 NPC3타의 타격2/완료1음 호출 확인. 표지판 레이캐스트0/1, 6개3D음원·비영점 파형·리스너 음량1도 확인. 종료 오류/경고0. 차량/플레이어 배치와 일부 시간 진행은 진단 API를 사용했다.
- 주요 파일: PrototypeServicesInteraction, FactoryPrototypeServicesSetup/Checks, PrototypeWorkAudio 신규. SupplyManager/SupplyWorker/FuelStation/PrototypeDayCycle/PrototypeBalanceSettings 및 기존 타격 효과/메인 씬 수정.
- 분담: Sol 주유/현장 UI/급여·씬 통합/검증·기록, Luna(gpt-6-luna/high) 보급 백엔드, 별도 Luna(gpt-6-luna/high) 임시 작업음. 사용자 직접 플레이·장시간 운영·최종 튜닝/정식 UI/저장은 이번 기술 확인과 구분한다.
### 아트 트랙 (프로토타입 마일스톤과 별개, 2026-10-28)

1. **사용자**: 작업자(`CHAR_Worker`)·단순 차량(`CAR_Body` 1대) 앵커 컨셉 생성 → Tripo/Meshy A/B 비교(`ASSET_GENERATION_PROMPTS.md` §4 순서: 앵커 2종 → 차량 부품 파생 → P0 소품). 앵커 판단은 임시 확인 환경(URP Lit Metallic 0·Smoothness 0 + 따뜻한 조명 + 볼륨). Flat Kit($39.90, 4.9.9 이상)은 할인 시 구매로 보류(2026-10-28 개정 3), All In 1 3D-Shader 라이선스 확인은 선택(Package Manager > My Assets).
2. **이후 룩데브**: Flat Kit import 후 도입 직후 빌드 검증 → 조명/URP Volume으로 공정 1구간 구성 → 레퍼런스와 비교 후 `ART_DIRECTION.md` 수치 갱신. 아웃라인은 Flat Kit 내장 Outline vs Bill-SSOutline 비교로 택1(Linework 구매 안 함). 셰이더 세부 튜닝은 에셋 생성 후.
3. **완료**: 임시 문서 2개(`ART_DIRECTION.md`, `ASSET_GENERATION_PROMPTS.md`)를 `에이전트문서/` 상시 문서로 승격(2026-10-28 사용자 승인).


### 2026-10-28 플레이 피드백 반영

- 2026-10-28 추가: 부품 실제 메시 크기 기준 조준/표면 타격과 부착 손 IK 보정.26부품·78타/취소 통과, 엔진커버 중심에서0.835m 떨어진 가장자리 허용·미러 옆0.536m 빈 공간 거부 확인, 실행·종료 오류/경고0. 체결 보상과 상태별 표시도 승인 후 구현·확인했다(아래 인계). 경험치/레벨 효과는 미정이다.

- 터널 입구 왼쪽 레버, 조준+E 유지2초 부착/취소/게이지/팔 IK, 손바닥에 맞춘 망치, 터널 요청·굴뚝 연기·시각 흔들림, 도색 유휴 스캔 표시를 반영했다.
- 검사3구역은 난간+PlayerSafety(12, Player와만 충돌)로 접근 차단. 초기 횡단로8개는 아래 추가 피드백에서 제거했고 보급은 일반 NavMesh＋차량 회피로 대체했다. 사용자가 이동한 창고 건물은 보존하고 출입구에 적재점/고용표지를 연결했다.
- 파손은 비재사용 실제 메시 물리 잔해(최대40개/4.25초)로 표시. 반전 부품의 물리는 단위 스케일 루트로 분리했다.
- 새 검사 `FactoryPlayFeedbackChecks`:26개 실재고·78타,2초 이전 미완료/취소, 검사3구역 차단,6줄 보행, 실제 불량차9조각/수명 통과. 창고→27재고 경로와 실제4줄 보급0→12/복귀 확인. 마지막 실행 오류/경고0. API 위치 배치/CharacterController 보행 검사이며 자연 보행 첫차 완주·주관적 손맛은 미확인.
- 다음은 수정본 사용자 피드백. 새 아트 작업은 별도이며 기존 모델/아트 문서를 이 작업에서 변경하지 않는다. 상세 이력은 `DEV_HISTORY_LOG.md` 마지막 기록.


### 2026-10-28 실제 망치 접촉·단계 보상·이동 피드백

- 빈손 좌클릭은 어디서나 망치를 휘두르며 실제 머리/부품 메시 접촉 때만 체결한다. 클릭 직후나 빗나간 타격은0, 같은 휘두르기 중복 타격 없음. 망치 진행도는3단계, 기본1＋1＋1원/강화2＋1원. NPC/로봇도 단계별 지급, 출고/미션과 별도 정산. 기존 최종 체결당1원 규칙은 폐기했다.
- 코인은 실제 소액과 같은 개수(1원1개/2원2개), 즉시 약0.27초 이동. 큰 일괄 금액은 최대32개에 액면을 표시해 합계를 맞춘다.
- 올바른 부품을 들면 주변 구형 범위4m에 겹친 차량들의 부착 위치를 함께 미리 보여준다. E 조준/유지2초는 그대로다. 공정 이후 누락은 옅은 코너, 부착 미체결은 기존 색＋얇은 윤곽. 먼 부위 표시는 선 메시1개로 묶어 투명 부품600개 복제를 피했다.
- 재고0.25배 축소를 기본 경로에서 제거, 프리팹 실제 크기/두께 간격. C/화면 버튼으로 머리1인칭 전환하며 자기 몸만 숨김/복원. 차량 근처1은 마지막2개 제외 완성＋2개 초기화, 2는 전부 완성. 테스트 버튼은 좌하단, Esc로 커서 해제 후 클릭 가능, 직접 설정 보상0.
- 벨트는 레버 정지 프레임에 즉시 정지. 레버/자동 큐 진행은 터널을 흔들지 않으며 명시 요청만 흔들림/연기. PaintBooth는 입체 기둥/보/노즐＋유휴/통과 분사, 레이저 제거.
- 횡단보도/링크와 벨트 차단 볼륨 제거. 정상 NavMesh 굽기도 프로토타입에서 보행가능 벨트/step0.5m 유지. NavMover는 명시 코너 경로, 차량은 실제 속도 예측과 전체 모서리 우회, 좁은 차량 틈은 축 방향 출구로 탈출. 적재/하역 대기 중에도 접근 차량을 피한다. 차량 정지/밀기/순간이동 폴백 없음.
- 흔들기 초중반 동작은 유지, 미체결 부품은 진동 중 순차 낙하, 끝 회전/축소/폭발 제거. 잔해 최대40/4.25초.
- 검증: FactoryPhysicalFeedbackChecks의 실제 망치/단계 보상·코인·두 차량 표시·시점/테스트 제어, 레버/터널/도색/진동 중 탈락, 정지·이동 차량 우회·차간 탈출·실제 보급 왕복을 확인했다. 창고→27재고 경로도 Complete. 새 실행 오류/경고0. 세부 증거는 DEV_HISTORY_LOG 마지막 기록. 자연 보행 첫차 완주·주관적 손맛·대규모 부하 수치는 미확인이다.
- 분담: Sol 핵심 상호작용/보상/표시·통합·검증, 별도 Sol Medium 설비 연출, Luna High 재고/카메라/테스트 도구, Astra Low 이동 구조. 후속 좁은 틈 수정/통합은 Sol이 맡았다. 검증 전 표기/별도 아트 작업은 유지한다.

## 3. 미결 (2단계 — 프로토타입 후 그릴미)

`GAME_DESIGN.md` 8장 12개 — 본편 레이아웃, 미션 페이싱, 업그레이드 비용표, 경제 최종값, `experienced` 유지 여부, 인력 세부(휴식·출퇴근·해고·보급자), 자동 투입, 손맛 수치, UI 세부, 주·월·저장, 방수 병목, 카메라 기본값.

## 4. 직전 인계 (구 방향, 2026-10-26) — 참고용

> 아래는 방향 전환 직전 `GAME_DESIGN_PROGRESS.md`(현 `DEV_HISTORY_LOG.md`) 상단에 있던 인계 내용이다.
> **UI 시안·성장 규칙 항목은 새 방향에서 무효**이며, 배치·검증 사실만 참고한다.

- **성장 규칙 유지:** 사람 1명 시작, 현재 줄 전체 고용 후 다음 줄 개방, 다음 줄 첫 작업장만 제공. 4개 조립 줄/23작업장, 공정별 벨트·납품 종단 확장. 상세 원본 10-24.
- **최신 Unity 배치:** 최종 줄 간격 9m(Z 35/26/17/8/-1/-10), 창고 X80.6/Z14.35. 이전 16m 안은 사용자 피드백으로 폐기. 납품 부스는 깊이 4.825m, 이동거리 3.2m로 별도 단축. 로봇 로컬 관절·트리거 설정을 유지하며 행 전체/사람/재고/검사/주유/스플라인/바닥·벽·카메라를 함께 이동. 납품 반출축은 모든 방향에서 월드 -Z.
- **(구) 현재 우선순위:** Unity 실제 캡처 + 조작 가능한 HTML UI 승인. 시안 주소 https://carfactory-ui-review-1025.trueplume4.chatgpt.site (기존 비공개 유지).
- **(구) UI 결정 시안:** 작업자/보급자 개별 팝업, 아이콘 연결 연구 트리+오른쪽 상세 등.
- **미개방 구역:** 실제 설비 비활성화는 기존 성장 시스템 유지. HTML에서는 2D 차폐.
- **보류:** Unity 개인 강화·급여·관리 UI 통합, 지게차 실주행, 장시간 정체·처리량·전체 저장 통합/밸런스.
- **복원/검증:** Play 종료, 초기 사람1/로봇0, persistProgress=true, 씬 clean. 컴파일 성공. 전체 설비 포함 Nav 갱신 후 창고→23개 작업장 모두 PathComplete.
- **작업 방식:** 파일·설정·로그/API 우선. 캡처는 채팅 직접 표시. 변경은 미커밋이며 커밋/푸시는 요청 및 제목 승인 후 진행. 기존 TimeManager 수정 보존.
