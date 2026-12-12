# Agent Instructions

## 사용자 지정 작업 규칙

- 사용자가 변경을 지시하기 전까지 모든 작업은 `develop_haru2` 브랜치에서만 수행합니다. 작업 전 현재 브랜치를 확인합니다.
- `.loom/`은 로컬 전용이며 Git에서 추적하지 않습니다. 스테이징, 강제 추가, 커밋 대상에 포함하지 않습니다.
- 위 규칙은 사용자의 명시적 지시이며, `.loom/` 메타데이터를 커밋하라는 Loom 기본 지침보다 우선합니다.

<!-- loom:controlling-agent:start -->
## Loom 통제 에이전트

이 workspace의 작업은 Loom의 통제를 받습니다.

1. 계획하거나 행동하기 전에 `loom agent instructions --json`을 실행합니다.
2. `startup_notice`를 한 번 고지하고 반환된 필수 시작 명령을 실행합니다.
3. workflow 변경은 Loom 명령으로 수행하며 `.loom/` metadata를 직접 수정하지 않습니다.

정본 동작 계약은 `loom contract list`, `loom contract show <id>`, `loom contract path <id>`로 확인하며 `.loom/agent-rules.md`는 사람이 읽는 사본입니다.
<!-- loom:controlling-agent:end -->
