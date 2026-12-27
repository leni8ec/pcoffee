# Sleep-hold leases

Status: proposed future initiative, not implemented. Current behavior is owned by [behavior.md](../behavior.md); architecture is in [architecture.md](../architecture.md).

## Concept

Today the tray keeps one manual sleep hold. A lease model would let each program request its own temporary keep-awake hold instead of sharing one global flag. This is not a separate adaptation or build for each application: any program, hook, IDE, or script sends the same hold/release commands to the tray's control endpoint, and the tray arbitrates all leases together.

- Each program registers a lease with an `id` and optional `ttl` in seconds. The PC stays awake if at least one lease is active **or** the manual tray toggle is on.
- `release` removes only the lease with the given `id`, so one program finishing does not cancel another program's hold.
- `ttl` expires a lease automatically if a program crashes or exits without releasing it.
- `status` returns active lease `id`s, the manual state, and the combined verdict.

## Forward-compatible control shape

Leases would remain additive over the existing control endpoint using JSON lines with `"v":1`:

```json
{"v":1,"cmd":"hold","id":"opencode","ttl":300,"reason":"agent run"}
{"v":1,"cmd":"release","id":"opencode"}
{"v":1,"cmd":"status"}
```

## Possible integrations

Agent harnesses such as OpenCode or T3 Code can call hold/release from start/finish hooks, JetBrains IDEs can use build/test events with an `id` such as `idea:<project>`, and arbitrary scripts can use the same mechanism through `pc`. Adding leases is intended to remain additive without changing the transport.
