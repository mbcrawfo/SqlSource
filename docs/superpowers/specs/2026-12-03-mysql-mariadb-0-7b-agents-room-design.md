# 0-7b - Room in the `AGENTS.md` files

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** 0-2, 0-3, 0-4a, 0-4b, 0-5, 0-6.  **Closes:** no audit id; the audit's "Room in the `AGENTS.md` files".

## Goal

The `AGENTS.md` files that the epic adds rules to have room for them: `src/SqlSource.Tool/Describing/AGENTS.md`, `src/SqlSource.Tool/AGENTS.md` and `src/SqlSource/AGENTS.md` each end at least 1,000 bytes under their cap of 8,192, and `.github/AGENTS.md` and `tests/AGENTS.md` still have 1,000 free once 1-3b has added to them.  No rule is dropped: sentences of explanation move to the page that explains, as rule 4 of root `AGENTS.md`'s guidelines asks.  No code and no behaviour changes.

## Today

- `AgentsFileTests` of `tests/SqlSource.Repository.Tests/Documentation/` caps a file at 8,192 bytes, 16,384 for the root's, and a rule, a list item or a paragraph with the lines it wraps onto, at 80 words.
- At `4f58251a` the five files are, in bytes:

  | File | Size | Free | Grows in |
  |----|----|----|----|
  | `src/SqlSource.Tool/Describing/AGENTS.md` | 7,328 | 864 | 0-4a, 0-4b, phases 1 and 2 |
  | `src/SqlSource.Tool/AGENTS.md` | 7,384 | 808 | phases 1 and 2 |
  | `src/SqlSource/AGENTS.md` | 7,377 | 815 | 0-5 (one rule), 1-1a |
  | `.github/AGENTS.md` | 6,049 | 2,143 | 0-6, then 1-3b |
  | `tests/AGENTS.md` | 6,692 | 1,500 | 0-6 (a few words), 1-3b |

- Most of the explanation these files carry is on a page already: each rule below was read beside the section it links.
- **This unit needs six others, though it builds on no code of theirs.**  0-2, 0-3, 0-4a, 0-4b, 0-5 and 0-6 edit these files and the pages their sentences go to (`generator.md`, `tool.md`, `postgres-describer.md`), so it starts only when all six have merged, and measures every file again then.  The sizes here are of `4f58251a` and show that the trims suffice; the targets, not the sizes, bind.

## Design

Each entry names a rule by its opening words, what leaves it, and where that is.  A page "has" what it says already and "gains" what moves to it.  Every rule keeps its statement, and a link where the reason is gone.

### `src/SqlSource.Tool/Describing/AGENTS.md`: 7,328 to 6,942

Into `docs/architecture/postgres-describer.md`:

- "A request and an answer are plain records": the list of what a record never holds.  The rule keeps what a record holds and ends "and nothing else".  "Requests and answers" has the list, and gains "a dictionary" and "anything polymorphic".
- "A request's record may gain a member": what a renamed, removed or value-typed member does.  The rule becomes "A request's record changes only by gaining a member that is nullable and whose null means what the request meant before".  "How a record may change" has it.
- "An `error` of `open`": the words "PostgreSQL's SQLSTATE" and "which would name them".  "Requests and answers" has both.

### `src/SqlSource.Tool/AGENTS.md`: 7,384 to 6,989

Into `docs/architecture/tool.md`:

- "Under `--online` a run always prints a line": how `SqlSourceRunOnline` reads silence and a bare 1.  "`--manifest` and `--online`" gains it, with a link to "The online build" of `msbuild-and-manifest.md`, which has the build's side.
- "Every text of a describer ... has the secret removed": the three things that remove it.  The rule links "Where a connection's value goes", which has them.
- "A result that may fail has one shape": the `FindUnit` example, which "The steps a pass reuses" has, and how an outcome of a disposable is made, which "An outcome of a disposable" has.
- "It targets `net8.0`": what `tools/check-tool-install.sh` runs the tool on.  "The host" gains it.

### `src/SqlSource/AGENTS.md`: 603 bytes leave

Alone that is 7,377 to 6,774.  0-5 adds one rule first, that a file scoped to one engine holds that engine's code alone, and 0-2 and 0-3 may add to it, so the target is stated against the cap: **at or under 7,192 with their rules in it**, which these trims meet for up to 418 bytes of them.  Into `docs/architecture/generator.md`:

- The opening paragraph, that the generator runs inside its consumers' compiler.  The page's opening gains it; the rules it introduces say the same.
- "No Roslyn object flows between steps": who carries the `AdditionalText`.  "Only the files ... touch symbols": what `CompilePaths` reads.  "Records between the steps" has both.
- "Every `Collect()` has a `Select` after it": that the step after would run on every edit.  The same section has it.
- "A `.sql` file that no type claims": what a change to `ClaimedPaths` reads.  "Paths" has it.
- "A settings file's problems": "so a broken file above a root file never fails a build".  "Which files are checked" has it.
- "A step whose re-runs matter has a name": which steps need no name and no test.  "Caching tests" gains it.
- "A file's check ... run from its `ParsedFile` node": where a path in `RepeatedPaths` runs.  "The fan-out by file" has it.
- "A type's methods are planned from its own slice": what the slice saves.  "Records between the steps" has it.
- "The build shows the compiler four properties": their names and their count.  The rule links "What the props and targets do" of `msbuild-and-manifest.md`, which lists them, so 1-1a's fifth property adds nothing here.
- "Only stage one of the settings reaches the parse": that a change would parse every file again.  "The settings have two stages" gains it.

### `.github/AGENTS.md`: no trim

It will have the room.  0-6, merged before this starts, rewrites several rules, most to the same length, and adds a few, among them that a workflow starts at most ten jobs: 0-6's design bounds the file at 6,650, against 6,049 today.  1-3b names two more legs and two more nightly jobs in rules that list them, about 150 bytes.  That is at most about 6,800, with 1,390 or more free.  The planner measures the file as 0-6 left it: at or under 6,900 it is not touched.

### `tests/AGENTS.md`: 6,692 to 6,390

It would have the room, but barely.  0-6 adds a few words before this starts, and 1-3b the second exception to "A test project compiles no `.cs` file of another project", which must be a bullet of its own to stay under 80 words: about 220 bytes together, which leaves about 1,280 free.  A margin of 280 is less than a rule not yet written can miss by, so two explanations move now, to `tests/README.md`, which holds the procedures of the tests:

- "A library references only what every project that references it can take": which library takes what.  The rule links "The projects", which has it library by library.
- "A test runs `dotnet build` of a fixture through `FixtureProjects.BuildAsync`": what it clears.  The rule links "Fixture projects", which has it.

After 0-6 and 1-3b the file is then at about 6,610, with 1,580 free.

### What is not done

- `AgentsFileTests` gains no assertion for the room, which is there to be used.  The pull request lists each file's size before and after, and each rule with the section its sentence went to.
- No rule is merged with another, reworded beyond the sentence that leaves, or moved between files.

## Tests

- `AgentsFileTests` passes: every file within its cap and every rule within 80 words.
- The link tests of `tests/SqlSource.Repository.Tests/Documentation/` pass for each link added to a rule and each section a page gains.
- **Behaviour-neutral**: only `AGENTS.md` files, pages of `docs/architecture/` and `tests/README.md` change, so no golden file, fixture or sidecar can.
- **Done when**: the three `src` files are each at or under 7,192 bytes, `src/SqlSource/AGENTS.md` with 0-5's rule in it; `tests/AGENTS.md` is at or under 6,420 and `.github/AGENTS.md` at or under 6,900; the pull request's list shows no rule dropped.

## Documents

- The four `AGENTS.md` files above.
- `docs/architecture/postgres-describer.md` ("Requests and answers"), `tool.md` ("`--manifest` and `--online`", "The host"), `generator.md` (its opening, "Caching tests", "The settings have two stages"): the sentences they gain.
- `tests/README.md` only if a section lacks what its rule now links; at `4f58251a` both have it.

## Out of scope

- Root `AGENTS.md`, whose rule 5 gives way to the registry: 0-7a.
- `.github/AGENTS.md`'s rules for the new jobs: 0-6 and 1-3b.
- The `AGENTS.md` files of the two describers' folders, of `tools/` and of `tests/DatabaseTests/`, which this unit does not cover.
- The rules that later units add to the room made here.

## Left to the plan

- The wording of each trimmed rule and of each gained sentence, within the sizes above.
- Which commit holds which file.

## Risks and checks first

- **The sizes move.**  The six units this needs will have changed these files.  Measure each again at the start: the targets are 7,192 for the three `src` files and 6,420 for `tests/AGENTS.md`, which is 6,390 and 0-6's few words.  Where the trims above no longer reach one, or a rule named here is gone or reworded, move another sentence of explanation the same way and list it.
- **The rules added to `src/SqlSource/AGENTS.md`.**  If they are over 418 bytes together, the file needs one more trim: the reason in "Do not reference `System.Memory`", which no page has yet and "The pipeline" would gain.
- **A page "has" it.**  Read each section again before a sentence leaves: where the page no longer says it, the page gains it in the same commit.
- **The forecasts.**  0-6 has merged when this starts, so its part is measured, and only 1-3b's is an estimate.  If `.github/AGENTS.md` is over 6,900, it is trimmed here to that, by moving explanation to `.github/workflows/README.md`, and the trim is listed.  If 1-3b has merged too, each file must simply have 1,000 free.
