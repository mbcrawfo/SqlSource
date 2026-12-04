# shellcheck shell=bash
# The reading of tests/DatabaseTests/TestHarness/pinned-images.txt, the one registry of the images the tests run,
# sourced from the repository's root by every script that names an image or the PostGIS package, so that none reads
# one out of a .cs file.  It reads the file as PinnedImages of tests/SqlSource.Repository does, whose tests check the
# file's grammar.  Sourcing it runs nothing.

PINNED_IMAGES='tests/DatabaseTests/TestHarness/pinned-images.txt'

# The images of an engine, by its name in tools/test-scopes.txt, of a role, default, floor or between, one a line, in
# the order of their lines.  An engine with no default or no floor fails, since every engine of the registry has one
# of each; none between is no line.
pinned_images() {
    local engine="$1" role="$2" images
    images="$(awk -v engine="$engine" -v role="$role" \
        '{ sub(/\r$/, "") } $1 == "image" && $2 == engine && $3 == role { print $4 }' "$PINNED_IMAGES")"
    if [[ -z "$images" ]]; then
        if [[ "$role" != between ]]; then
            echo "$PINNED_IMAGES has no $role image of $engine." >&2
            return 1
        fi
        return 0
    fi
    printf '%s\n' "$images"
}

# The PostGIS package that the PostGIS image of the tests installs.
postgis_package() {
    local package
    package="$(awk '{ sub(/\r$/, "") } $1 == "postgis" { print $2 }' "$PINNED_IMAGES")"
    if [[ -z "$package" ]]; then
        echo "$PINNED_IMAGES has no postgis line." >&2
        return 1
    fi
    printf '%s\n' "$package"
}
