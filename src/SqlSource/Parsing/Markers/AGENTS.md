# AGENTS.md - src/SqlSource/Parsing/Markers

- **`SqlMarkerScope` alone knows a marker's scope and value.**  A new marker is a `SqlMarkerKind`, a keyword in `SqlMarkerReader`, a row in `IsAllowedInQuery`, `IsAllowedInPreamble` or both, and a `case` in `SqlMarkerScope.Read`.  The theory `Marker_OfEveryKind_HasAKeywordAndAScope` fails until all four are there.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
