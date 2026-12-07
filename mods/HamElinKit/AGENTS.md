# Elin Kit instructions

These rules apply to `mods/HamElinKit/` and add to the repository instructions in the root `AGENTS.md`. Elin Kit is a multilingual in-game editor: players edit items, characters and terrain, and experiment on copies of their saves. `scripts/docs/architecture.md` and `scripts/docs/ui-guidelines.md` describe its structure and widgets.

## Save safety

- Register every command that changes save data with `Cmd(..., writes: true, ...)` so it passes through `RequestWrite`. Inspector and map edits must use the registered command through `Do("command.id", args…)`. Keep the write gate on every path.
- After editing `src/Sandbox*.cs`, run `scripts/qa/Verify.ps1` and require a pass.

## Game integration

The kit has a page in the settings window the Ham mods share (`RegisterOptions` in `src/Input.cs`, with `shared/HamOptions`): a button that opens the kit and a row for its shortcut. The user asked for the key to be there. The row asks with `PickBinding`, the same dialog and the same rule for taken keys as the row in the game's **Settings → Input**, which stays because it also works from the title screen, where the settings window cannot open. A new setting the player should reach goes on that page; `ham-options.txt` checks it.

Route input hooks through `PatchInput` and save hooks through `SandboxGuard.Hook` so failures are recorded and the mod still starts. `PatchInput` patches with `HamHooks.TryPatch` from `shared/HamCore` and keeps the kit's own Korean list of failures, which the self test shows. `SandboxGuard.Hook` does not use the shared helper: the save hooks are installed all or none, and a failure there removes the ones already made.

## Interface

- Choose IDs and values with image grids, illustrated dropdowns, sliders, draggable labels, segmented buttons or map clicks. Reserve text entry for searches and names. The user explicitly rejected the form-based input of version 1.0.
- Keep the compact Unity dark theme, with a base row height of 20 and font size of 12. Scale dimensions through `S()`.
- Build new screens with the widgets documented in `scripts/docs/ui-guidelines.md`. Avoid numeric `GUILayout.TextField` forms.

## Commands and compatibility

Preserve command IDs and argument order. Saved scenarios, the Inspector and `scripts/qa/Steps` depend on them. Introduce a new command ID if you need additional arguments. Return one or a few human-readable lines in the Korean source language. Reject invalid input with a descriptive Korean exception message.

## Checks

- After command or save changes, require `PASS` from `pwsh scripts/qa/Verify.ps1`.
- After UI changes, capture the affected screen with `scripts/qa/UiShots.ps1` and open the image. IMGUI layout needs visual inspection.
