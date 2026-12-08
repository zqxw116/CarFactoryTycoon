# Triage labels

| 스킬 역할 | 로컬 Status | 의미 |
| --- | --- | --- |
| needs-triage | needs-triage | 검토·재현·중복 확인 필요 |
| needs-info | needs-info | 필요한 정보가 부족함 |
| ready-for-agent | ready-for-agent | 범위와 완료 조건이 충분해 에이전트가 작업 가능 |
| ready-for-human | ready-for-human | 사람의 판단·직접 작업 필요 |
| wontfix | wontfix | 채택하지 않음 |

하나의 구현 이슈에는 하나의 Category(bug/enhancement)와 하나의 triage Status를 사용한다. 완료/종료는 issue-tracker의 State/Resolution으로 기록한다. Wayfinder 탐색 티켓의 claimed/resolved는 별도 워크플로 상태다. 로컬 트래커이므로 외부 서비스 라벨을 만들지 않는다.
