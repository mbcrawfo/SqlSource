# AGENTS.md cleanup rulings

Decisions the AGENTS.md cleanup keeps between runs.  Each keep is a statement to leave as it is.

## Patterns

- A security or privacy rule stays in its AGENTS.md whole, even when the file it governs says it in a comment.

## Keeps

- `AGENTS.md`, rule 5, "Pin every test database to its version": it names the registry of images and the engines' readmes, which hold the list of the places each tag lives; do not bring that list back into the root file.
- `docs/architecture/AGENTS.md`, "A new folder under `src/` gets its row in the same commit": stays here: rule 7 of the root guidelines keeps the root file from naming a child AGENTS.md.
- `docs/architecture/AGENTS.md`, "A page is coupled to every name it gives": guidance for page authors; the root's rule 4 covers the side of a change to code.
