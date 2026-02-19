# Architecture

## Baseline Topology

Edge gateway model (dual NIC target):

- NIC 1: Corporate network
- NIC 2: Robot network (isolated)

The UI and future integrations communicate with the gateway only.

## Runtime Components

- `RobotTcpClientService`
  - Persistent TCP connection to robot
  - Reconnect loop and heartbeat
  - Polling (`get_state`) and command dispatch
- `RobotHub`
  - Real-time telemetry fan-out via SignalR
- HTTP command endpoints
  - `reach-point`
  - `charge`

## Protocol Notes

The following values must be validated against official Reeman firmware documents before production:

- Active robot TCP port
- Heartbeat payload and interval
- Canonical telemetry keys (`state` vs `status`)
- Error code mapping
