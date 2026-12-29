# Test environments for pcoffee

Research date: 2026-12-27. Scope: where to run command-level and integration tests for a Windows tray/CLI utility without touching the working host.

## What needs testing

- `tests/TestRunner.cs` already covers time parsing, timer rules, localization, picker rules, and help layout without a running tray. `.github/workflows/tests.yml` runs it on `windows-latest`.
- Real CLI behavior adds process boundaries: `pc.exe` talks to the running tray over a per-user named pipe; `pc tray start/exit`, timers, status, language/theme, purge, scheduled wake task, Wake-on-LAN, display and power actions exercise OS services.
- The tray is a WinForms GUI process. Even when GUI appearance is out of scope, testable CLI timer commands need the tray process running in an interactive user session (auto-logon or an interactive test session). A bare headless WinRM/SSH session may not host tray UI correctly.
- Power actions (`sleep`, `hibernate`, `shutdown`, `restart`, `display off`, armed wake timer) must never run against the working host and may behave differently or be unsupported in virtual hardware.
- Main local test target: timer behavior — hold/sleep/awake scheduling, status, set/reset/cancel, and safe hold expiry. Shutdown/hibernate/restart mostly delegate to Windows built-in functionality and are secondary.
- SSH can be tested in the reverse direction: connect from Windows Sandbox (or WSL, a Mac, or a server) to a Windows host with OpenSSH Server and run `pc help`, `pc tray start`, and timer set/remove commands. Inbound SSH into the Sandbox is not required for this path.

## Chosen approach: Windows Sandbox

Decision (2026-12-27): use Windows Sandbox as the primary local environment for CLI, tray, and timer tests; keep GitHub Actions for unit tests and non-interactive checks.

- Windows Sandbox provides a normal Windows desktop in a window, so the WinForms tray, named-pipe IPC, and CLI timer commands can run without downloading a separate Windows ISO or installing a third-party hypervisor.
- Typical uses: clean disposable environment for testing unknown software, installers, experiments, and checking that changes do not pollute the host. Each launch is fresh; closing the window discards all guest changes.
- `.wsb` configuration supports mapped host folders and a logon command, so test files and a smoke script can be mounted and started automatically.
- Enable it on Windows Pro/Enterprise/Education through Windows Features or elevated PowerShell:
  `Enable-WindowsOptionalFeature -Online -FeatureName Containers-DisposableClientVM -All`
  A restart is required before first use. No separate Windows download is needed.
- Limits: one instance at a time, no snapshots/persistent guest, Windows Home unsupported, provider virtualization must be enabled. Virtual power behavior is not a substitute for hardware sleep/wake testing.

## Containers are not the main fit

- Windows containers share the host Windows kernel, require a Windows container host (Windows Server, or Windows Pro/Enterprise with the containers feature; Hyper-V is not available on Windows Home), and ship large Windows base images. Linux Docker/Wine cannot run the Win32/.NET Framework tray and power APIs reliably.
- A Windows Server Core container has no normal interactive desktop/tray session and is not a full Windows power-management environment: sleep/hibernate, display-off, wake timers, and tray UI are unsuitable. Containers are not a useful full E2E environment for pcoffee; they remain an option only for isolated CLI/build experiments, not for the full suite.

## VM and sandbox options

| Option | Isolation / lifecycle | Headless automation | Fit for pcoffee | Limits |
|---|---|---|---|---|
| **Windows Sandbox** (`.wsb`) | Disposable hypervisor-based Windows **desktop** VM; fresh on each launch; closing discards state | `.wsb` supports mapped folders and a logon command; runs a script automatically in the desktop session | Best lightweight local environment for safe CLI and UI/tray smoke tests; includes a normal Windows desktop, so WinForms/tray IPC can run without downloading a separate OS | Windows Pro/Enterprise/Education only, not Home; one instance at a time; no snapshots or persistent guest; closing discards state; power-state behavior is virtualized and not equivalent to physical hardware |
| **Hyper-V VM** | Full Windows VM with virtual disks and checkpoints | PowerShell Direct (`Invoke-Command -VMName`) or WinRM/OpenSSH; VM can run without console window | Best built-in full local E2E option on Windows Pro/Enterprise; snapshot before destructive tests | Admin required; Windows ISO/license needed; guest power states (S3/hibernate) depend on VM firmware and are not equivalent to physical hardware |
| **QEMU / Quickemu** (Linux/macOS host) | Full Windows VM with snapshots; Quickemu wraps QEMU and handles Windows 10/11, TPM 2.0 and configs | QEMU can run headless/SPICE; SSH port forwarding and guest agent supported | Good lightweight free option if the host is Linux/macOS; reproducible disposable VMs | Windows guest licensing; less convenient on a Windows-only workstation; same virtual power-state caveats |
| **VirtualBox / VMware headless** | Full VM with snapshots; `VBoxManage startvm --type headless` or `vmrun` | Guest control/SSH; snapshots revert quickly | Cross-platform option; useful if already installed | Heavier setup; Windows 11 requires TPM/Secure Boot configuration; power-state fidelity varies |
| **GitHub Actions `windows-latest`** | Ephemeral GitHub-hosted Windows VM per run | Already used by `tests.yml`; commands run directly in the job | Best for repeatable unit and non-destructive CLI/parser tests; free for public repos | Not an interactive desktop; do not test sleep/hibernate/display-off/reboot; not for persistent tray/UI sessions |
| **Cloud Windows VM** (Azure/AWS/etc.) | Full Windows VM with images/snapshots | Run command/PowerShell remoting or SSH | Useful when a clean Windows image is needed without local hypervisor | Cost/account and lifecycle management; still virtual power-state limits |

## Test matrix

| Test group | Windows Sandbox | GitHub Actions `windows-latest` | Full VM (Hyper-V/QEMU/VirtualBox/VMware) | Dedicated physical test PC |
|---|---|---|---|---|
| Unit tests (`TestRunner.cs`) | Yes | Yes (current CI) | Yes | Yes |
| Safe CLI (`help`, errors, parsing, `--dry-run`) | Yes | Yes | Yes | Yes |
| Tray + CLI IPC (timers, status, theme/language) | Yes — desktop session available | Not reliable — no interactive tray session | Yes — auto-logon interactive session | Yes |
| SSH control from another host | Reverse direction works (Sandbox/WSL/Mac → Windows host with OpenSSH Server); inbound SSH into Sandbox not recommended — no documented port forwarding and sshd is not enabled in fresh image | No — ephemeral runner, no inbound route | Yes — bridged/NAT port forwarding with OpenSSH Server | Yes |
| Wake-on-LAN send/dry-run | Yes for dry-run/local packet send | Yes for dry-run/local packet send | Yes for dry-run/local packet send | Yes |
| Real Wake-on-LAN wake | No — virtual NIC/wake is not faithful | No | Partial/unreliable — depends on virtual NIC and host sleep | Yes |
| Scheduled wake timer create/remove | Partial — task operations only; real wake from sleep is not faithful | No — do not touch runner power | Yes for task operations; real wake depends on VM sleep support (`powercfg /a`) | Yes |
| Display hold/release | Yes for command/state; visual monitor effect not meaningful | Partial | Yes for command/state; visual effect on VM console | Yes, including physical display |
| Display off | Not recommended — virtual display/UI behavior is not representative | No | Partial — command/exit only; visual off is VM-console dependent | Yes |
| Sleep/hibernate/shutdown/restart | No — sleep/hibernate/display behavior is not representative and may affect the sandbox session | No — destructive to the job VM | Partial — command/exit and reboot flows testable with snapshots; S3/S4 support depends on VM firmware | Yes — only on an isolated/disposable test machine |
| Clean portable/Scoop install | Yes — fresh disposable Windows | Partial — CI can test package/artifact steps | Yes — clean VM snapshots | Yes |

## Environment requirements

| Environment | Desktop/UI session | Separate Windows download | Snapshots/persistent state | Setup |
|---|---|---|---|---|
| Windows Sandbox | Yes, normal Windows desktop in a window | No — uses built-in Windows components (Pro/Enterprise/Education only) | No snapshots; fresh on each launch, one instance; reboot data persistence since Win11 22H2 | Enable `Containers-DisposableClientVM`, use a `.wsb` with mapped folder and logon script |
| GitHub Actions `windows-latest` | No interactive desktop for tray work | No — managed runner | No — ephemeral per run | Add workflow job; already used by `tests.yml` |
| Hyper-V VM | Yes with auto-logon/console; headless management via PowerShell Direct | Yes — Windows ISO/license (evaluation image works) | Yes — checkpoints | Hyper-V admin, VM creation and provisioning scripts |
| QEMU/Quickemu/VirtualBox/VMware | Yes with auto-logon or VM console | Yes — ISO/image; Quickemu downloads it automatically | Yes — snapshots | Install hypervisor/QEMU, provision VM and remote access |
| Azure/cloud Windows VM | Yes via console/RDP | No local download; provider image | Yes — image/snapshots | Cloud account and cost |
| Dedicated physical test PC | Yes | Existing Windows or clean install | Disk image/restore, no hypervisor snapshots | Separate hardware, isolated from daily work |

## Committed sandbox harness

- `tests/sandbox/start-sandbox.ps1` generates a `.wsb` under `.cache/sandbox/<timestamp>`, maps the repository read-only and the output directory writable, starts Windows Sandbox, waits for `DONE`, prints the guest log, closes the sandbox, and exits non-zero on failures.
- `tests/sandbox/sandbox-tests.ps1` runs inside the sandbox: copies `src/`, `scripts/`, and `tests/` to `C:\pcoffee-test`, builds the icon and executables, runs the built-in unit tests (release-notes tests are skipped when `git` is absent in the guest), then exercises CLI/tray smoke checks, version/help, autostart add/remove, theme/language/display, hold/sleep/awake timers with immediate reset, Wake-on-LAN dry-run, tray exit/restart, and purge.
- Run with:
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File tests\sandbox\start-sandbox.ps1
  ```
- Guest logs and `result.json` stay in `.cache/sandbox/<timestamp>`; `docs/research/private/` and `.cache/` remain gitignored. No admin rights, network, or extra packages are needed inside the guest; only the pre-enabled Windows Sandbox feature on the host is required.
- Validation status (2026-12-29): committed but not yet verified end-to-end on the host — Windows Sandbox launches did not reach the guest logon command. Tracked as blocked task D1 in [PLANS.md](../../PLANS.md).

## Recommended test layers

1. **Keep unit tests fast and dependency-free** (`tests/TestRunner.cs` + `tests/run-tests.ps1`). They run on any Windows host and in existing CI.
2. **Non-destructive integration tests in CI**: add a separate workflow/job (or a local command script) that builds both executables, starts a tray in an isolated user/session where possible, exercises CLI status/help/error codes and safely set/reset short timers, and verifies process exits. Keep destructive power actions out of CI.
3. **Lightweight local sandbox (chosen path)**: add a committed `.wsb` profile that maps the repository read-only and runs a smoke-test script (`pc help`, `pc status`, safe timer set/reset and expiry, tray launch/exit, purge on a writable workspace copy, reverse SSH checks from the host/other devices). Windows Sandbox provides a full desktop session, so it can launch the tray and exercise UI/IPC paths; it is the lowest-friction disposable check on Windows Pro/Enterprise.
4. **Full headless VM harness**: provision a clean Windows VM with a snapshot; drive it through PowerShell Direct (Hyper-V) or OpenSSH/WinRM (QEMU/VirtualBox/cloud); copy a test build, auto-logon if tray IPC is needed, run tests, collect exit codes/logs, then revert the snapshot. Use Packer or a small documented provisioning script if the image must be rebuilt; do not make the test depend on a manually prepared desktop.
5. **Power-state tests**: treat sleep/hibernate/restart/display-off and wake-timer wake-up as a separate opt-in manual/nightly suite on a disposable VM or dedicated physical test machine. Verify the result (event log/power state) after reboot; never run these on the working host or shared CI.

## What to commit and what to ignore

Commit the test environment definition and scripts: `.wsb` XML, Hyper-V/QEMU provisioning scripts, test-runner PowerShell/Pester scripts, CI workflow, expected-output fixtures, and a short `docs/` page explaining how to run them. Ignore VM disk images, ISOs, snapshots/checkpoints, guest credentials, private keys, and local paths. Pin OS image versions or checksums in provisioning docs where practical; do not commit licensed Windows images or license keys.

## Sources

- [Windows containers overview](https://learn.microsoft.com/en-us/virtualization/windowscontainers/about/)
- [Windows Sandbox overview](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-overview)
- [Configure Windows Sandbox with `.wsb`](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-configure-using-wsb-file)
- [Hyper-V installation and host requirements](https://learn.microsoft.com/en-us/virtualization/hyper-v-on-windows/quick-start/enable-hyper-v)
- [PowerShell Direct for Hyper-V VMs](https://learn.microsoft.com/en-us/virtualization/hyper-v-on-windows/user-guide/powershell-direct)
- [Azure Windows VM quickstart (PowerShell)](https://learn.microsoft.com/en-us/azure/virtual-machines/windows/quick-create-powershell)
- [Quickemu](https://github.com/quickemu-project/quickemu)
