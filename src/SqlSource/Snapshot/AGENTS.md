# AGENTS.md - src/SqlSource/Snapshot

See [snapshot](../../../docs/architecture/generator.md#snapshot) and [the sidecar format](../../../docs/architecture/sidecar-format.md).

- **The format is a contract** with every committed sidecar: `schemas/sidecar-v1.schema.json` defines its shape and each key's meaning, and [the sidecar format](../../../docs/architecture/sidecar-format.md) its rules.  A change to what `SidecarWriter` gives or `SidecarReader` accepts changes the schema, the page and the examples in `tests/SqlSource.Tests/Snapshot/Examples/` in one pull request, and the page's [compatibility](../../../docs/architecture/sidecar-format.md#compatibility) says whether it needs a new `formatVersion`.
- **The sidecar is strict JSON**: no reader of a sidecar constructs a `SidecarTokenizer` with `lenient: true`, which `SettingsFiles/` alone uses.
- **The reader is lenient and the schema is strict.**  A new key is added to the model, to its object's list of keys and to the `switch` beside it as a `case` of its own, never the `default`, which skips the value; a key of a parameter's type to each engine's list in `SidecarTypeReader`, and a key of an entry to `SidecarReader.EntryMembers`, which the `switch` of `ReadMembers` sets.
- **Every name of a key is in `SidecarKeys`, and every value the tool writes in `SidecarValues`.**  A test compares each list of `SidecarValues` with the schema's.
- **`Snapshot/` uses `EquatableArray<T>`, `DatabaseName` and `TextSpan` and nothing of `Parsing/`, `Generation/`, `Settings/` or `Diagnostics/`.**  `SidecarEnginesTests` holds `SidecarValues.Engine` and `Parsing/SqlDialectName.cs` together.
- **A choice between records switches on `SidecarType.Shape`, and one between engines on `SidecarEngines.Of`, never on a type test or the name**, so that the build lists each switch for a new record or engine; one engine's own code may test for its own record.  A new record gives a member of `SidecarTypeShape` of its own, and a new engine's name a member of `SidecarEngine`.  See [snapshot](../../../docs/architecture/generator.md#snapshot).
- **`SidecarComparer` compares what `describe --check` compares, and no more**: the keys its summary lists.  A new key is not compared, unless it is a key of a type object.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
