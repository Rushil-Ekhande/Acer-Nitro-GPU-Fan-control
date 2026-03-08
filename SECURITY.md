# Security Policy

## Supported scope

Security-sensitive changes include:

- any new hardware write path
- bypasses of the exact-model safety gate
- unsafe privilege behavior
- rollback failures after telemetry loss
- firmware or WMI interactions that can leave the system in an unsafe thermal state

## Reporting a vulnerability

Do not publish proof-of-concept details for unsafe hardware-control paths in a public issue.

If GitHub private vulnerability reporting is enabled for this repository, use that channel. Otherwise, contact the repository maintainer privately before opening a public issue.

Include:

- laptop model and BIOS version
- Windows version
- exact steps to reproduce
- whether administrator elevation was involved
- logs from `%LOCALAPPDATA%\NitroFanControl\session.log` if available

## Disclosure guidance

Public issues are appropriate for ordinary bugs. Use private reporting first for vulnerabilities that could cause hardware instability, bypass safety checks, or expose privileged control paths.
