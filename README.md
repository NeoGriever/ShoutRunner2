# ShoutRunner2

Dalamud plugin for **Final Fantasy XIV** to plan and execute multi-world travel and action routes.

## Features

- Reusable route presets with physical/logical data centers, worlds and city destinations.
- Ordered city selection; execute chat commands, wait steps and navigation actions.
- Lifestream world/city travel and optional vnavmesh navigation.
- Preview and per-world progress and event history.
- Optional compact status window with progress, Gil balance changes and runtime controls.
- Pause at a safe execution boundary and restart a run.

## Commands

- `/sr`: open the route editor.
- `/sr run`: run the selected preset.
- `/sr run Ein einfaches Preset` runs the first preset with that full name. Matching ignores case and preserves internal spaces.
- `/sr stop` stops the current run or cancels a queued restart.

## Route and Finish

ShoutRunner opens with no preset selected. Choose a preset on **Route** or press **+** to create an **Empty Preset**. Use **SAV** to save a name, **DUP** to copy the route, and **DEL** to delete a preset. Presets can share names. Each has its own ID and progress. Reloading the plugin leaves a saved route stopped until you run it again.

Both tabs use the same editor. Click **+ Add** to show node types and choose one, or click it again to close. Select a parent to add children. Clear the selection to add a root node. The first checkbox selects a node and the second enables it. Click the colored header to edit its settings.

The left-hand **X**, **D** and arrows remove, duplicate or move one subtree. The upper-right controls act on the selection. Select siblings to move them together. **Move to** transfers selected nodes to another compatible parent.

**Finish** is shared by all presets. You can edit it with no preset selected. By default it waits five seconds and returns to the current character’s home world through Lifestream. Clear the list to disable all finish actions. Use **Run** on the Route tab to start the selected preset.

When upgrading from a build with nonempty preset-specific routines, ShoutRunner saves the previous configuration as `ShoutRunner2.json.before-global-finish.bak`. Review those actions before adding them to the shared routine.

For example, add **Lifestream (Home world) → Multi → Relog → Lifestream (Home world)**. Select the destination character in the Relog dropdown. The last step uses that character’s home world.

- The **Home** node on Route and **Lifestream** on Finish offer destinations including inns, Grand Company headquarters and chests, the market board, estates, apartments, FC workshops and Island Sanctuary. Shortcuts wait for Lifestream to start and become idle. The home world action also verifies the world.
- The routine starts once all world jobs are complete or marked inaccessible. Stopping a route or reopening a completed preset does not trigger it. Reset progress to run a completed preset again.
- Home uses Lifestream IPC and waits for arrival. Relog checks the registered character ID after login. A rejected request or timeout stops the routine. Check **Log** for details.
- Multimode waits for AutoRetainer to report that it is enabled. AutoRetainer's own settings control automatic switching and whether Multimode stays on during relog.
- Command rows respect their configured delays. Use **Pause** for extra time between steps. Auto mode sends `/autoretainer enable`.
- **Logout** uses Lifestream. Without its logout API, the game may require confirmation of `/logout`. You can follow logout with a pause or AutoRetainer relog.
- **Restart** must be last. It repeats the route and its routine until stopped. Stopping cancels pending steps. External plugins may finish work already requested.

By default, entering `Test` in a Cmd node or end command sends `/echo Test`. Slash commands pass through. Disabling this global protection in Settings requires confirmation because text can go to the active chat channel. Speak nodes are unaffected.

## Testing a single node

Debug builds show **Test** on the right of each node in both editors. It performs real actions, including chat, travel, relog and logout. The test skips child nodes and never appends Finish. Use **Stop** on the same row to cancel pending work.

- Phys and Log report how many data centers or worlds match the filter.
- World and City travel to the first eligible destination. Cmd and Speak process the enabled rows of the tested node.
- Restart runs the selected main route once, leaving saved progress unchanged.

## Installation

Add this **custom Dalamud repository URL** in Dalamud settings, enable it, and install ShoutRunner through `/xlplugins`:

`https://raw.githubusercontent.com/NeoGriever/ShoutRunner2/main/repo.json`

## Building

Requires .NET SDK, Dalamud.NET.Sdk and the compatible Dalamud development environment.

```shell
dotnet build ShoutRunner2.csproj -c Debug
dotnet build ShoutRunner2.csproj -c Release
dotnet run --project ShoutRunner2.Tests
```

For in-game testing, point Dalamud at `bin/Debug/ShoutRunner.dll` and disable any other installed copy of ShoutRunner. The release packager creates `bin/Release/ShoutRunner/latest.zip`.

## Dependencies

In-game travel/navigation requires compatible versions of Lifestream and (for navigation actions) vnavmesh. AutoRetainer is optional for character selection, relog and retainer modes. Plugin compatibility depends on the installed Dalamud API version.

## Licensing

The project currently declares `AGPL-3.0-or-later` in its `.csproj`. Verify that all included source code may be distributed under that license.
