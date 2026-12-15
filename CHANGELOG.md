# Unreleased

- Added a shared Finish tab for all presets. The default routine waits five seconds and returns to the home world through Lifestream. Edit Finish without selecting a preset. Run controls stay on Route.
- Added a Debug-only Test button to each node in Route and Finish. Tests skip child nodes and do not trigger the shared routine.
- Added compact preset controls, a toggleable Add toolbar and separate controls for individual subtrees and selected nodes.
- Start with no preset selected. Presets can share names and keep independent progress. Use `/sr run <preset name>` to start the first matching preset, including names with spaces.
- Added Lifestream destinations for inns, Grand Company headquarters and chests, the market board, private and shared estates, FC housing and workshops, apartments and Island Sanctuary.
- Added AutoRetainer character selection, relogging, Auto mode and Multimode. Finish can also pause, log out to the title screen or restart the preset.
- Added default /echo protection for plain text in command nodes. Disabling protection requires confirmation. Speak nodes keep their selected chat channel.
- Consolidated the plugin, tests and release files in one repository.
