# Agent instructions

## Release prep ("get ready to commit/push/publish")

Before committing for a release, always update `scripts/changenote.txt` so it is accurate for what
changed since the last push/publish:

- Review `git log` and the diff since the previous release commit.
- Rewrite the file as user-facing Steam Workshop BBCode (`[b]vX.Y.Z[/b]` + `[list][*]...[/list]`).
- Only include player-visible changes (fixes, features, behavior). Leave out tooling, build and publish-script changes.
- Patch notes live only in `changenote.txt` (Steam shows them on the Change Notes tab). Do not put patch notes in `scripts/workshop_description.txt`.
- `scripts/workshop_description.txt` describes the mod's current features. When a release adds, changes or removes a player-visible feature, update its feature list (and the README feature list) to match. Steam caps the description at 8000 characters.
- Keep the version in `changenote.txt`, the description title and status line, the plugin source and the `.csproj` in sync.
- `scripts/Publish-Workshop.ps1` uploads this file as the Workshop change note.
