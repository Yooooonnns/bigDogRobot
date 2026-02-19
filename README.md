# BigDogRobot

BigDogRobot is a professional POC platform for integrating a Reeman Big Dog robot through a secure .NET middleware.

## Architecture

- Tier 1: Robot (TCP JSON endpoint)
- Tier 2: Gateway (`BigDog.Gateway`) using `BackgroundService` + SignalR
- Tier 3: UI (`BigDog.App`) using Blazor Server

## Solution Layout

- `src/BigDog.Contracts` shared DTOs and hub contracts
- `src/BigDog.Gateway` robot TCP integration and SignalR hub
- `src/BigDog.App` operator dashboard and command UI
- `tests/BigDog.Gateway.Tests` gateway unit tests

## Local Run

1. Run gateway:
   - `dotnet run --project src/BigDog.Gateway`
2. Run app:
   - `dotnet run --project src/BigDog.App`

Update endpoints in `src/BigDog.App/appsettings.json` and robot connection in `src/BigDog.Gateway/appsettings.json`.

## Standards

- Protected `main` branch with pull requests only
- CI required on all PRs
- Warnings treated as errors
- Structured logs for integration traceability
