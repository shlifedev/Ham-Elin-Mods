# Ham Rain Guard instructions

These rules apply to `mods/HamRainGuard/` and add to the repository instructions in the root `AGENTS.md`. The mod stops a crash when it rains: Unity's legacy `ParticleSystem.Emit`, which `GameUpdater.Update100ms` uses for rain splashes, ignores `maxParticles`. Once a splash system passes 1000 particles the heap is corrupted, and the game crashes in `ParticleSystemParticles::array_resize`.

The mod is for the developer's own use. It has no Workshop item and no `workshopItemId`. Do not publish it unless the developer asks.

## Source map

| File | Contents |
|---|---|
| `src/Plugin.cs` | Entry point, config entries and the guarded `Hook` helper |
| `src/RainGuard.cs` | Prefix and finalizer on `GameUpdater.Update100ms` that lower `splashCount` for one call, plus the once-a-minute log line |
| `src/Automation.cs` | Test entry for the QA harness (`hooks`, `state`) |

## Design decisions

The developer asked for conservative limits. Keep them unless the developer asks for a change.

- Before each call, `splashCount` becomes `(budget - alive) / perSplash`. `alive` is the largest particle count among both splash systems and their sub-emitter systems, and `perSplash` is 2 in heavy rain. The bound assumes every splash lands in the busiest system.
- The budget is 400 and is capped at 40% of the smallest `maxParticles` involved. Normal play peaked at about 320 particles in heavy rain on an open field and 560 after a 3-second hitch. A crash needs more than 1000.
- Only the first two calls in a frame add splashes. Unity runs the missed calls of a long frame back to back, up to 0.333 s × `Time.timeScale` worth of them. Cheat Engine's speedhack sets `Time.timeScale`.
- A finalizer always restores `splashCount`, even when the game's method throws. The setting is in memory only and never saved.

## Game integration

- Patch through `Plugin.Hook`, which records a failed patch in `Plugin.HookFailures` and lets the game run without the guard. It forwards to `HamHooks.Patch` in `shared/HamCore`, as `Plugin.Warn` and `Plugin.Note` forward to `HamLog`.
- After a game update, compare `GameUpdater.Update100ms` with the decompiled game: the splash loop, the heavy-rain factor and the `Emit` calls. Check whether the game still uses the legacy `Emit`.

## Checks

The reproduction tooling under `work/rain-crash-repro/` is local scratch (`RainProbe.cs`, `Run-RainRepro.ps1`, scenarios). Without the mod, `stress.txt` (splashCount 400) and `catchup.txt` (timeScale up to 6 with frame hitches) crash the isolated player. With the mod they must finish:

```powershell
pwsh scripts/Build.ps1 -Mod HamRainGuard
pwsh work/rain-crash-repro/Run-RainRepro.ps1 -Script work/rain-crash-repro/scenarios/catchup.txt -ExtraMod HamRainGuard -Keep
```
