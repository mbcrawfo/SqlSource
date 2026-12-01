# AGENTS.md - docs/research

## Intent

- **A research folder is a dated snapshot.**  Its findings hold for the versions and the date it names, and it is not updated as the code, the engines or the drivers move on.  Do not treat a difference from today's code as a defect, and do not mend its links: `InboundSiteReferenceTests` leaves the folder out.
- **Verify a finding before you build on it**, on the versions you will support: write the probe again from the queries and the answers that its page gives.
- **The code's own facts live in `docs/architecture/`.**  A research page links there, and an implementation that settles a finding writes it there, not here.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
