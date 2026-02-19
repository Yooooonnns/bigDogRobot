# Contributing

## Branching

Use GitHub Flow:

- `feature/<short-description>`
- `fix/<short-description>`
- `chore/<short-description>`

Create pull requests into `main`.

## Pull Requests

Every PR must include:

- Clear scope and rationale
- Evidence of local build/test results
- Notes about robot protocol assumptions

## Code Quality

- Keep changes focused and minimal
- Avoid protocol magic strings outside contracts/services
- Use async/await for I/O paths
- Do not bypass telemetry/error logging in gateway
