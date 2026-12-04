#!/usr/bin/env bash
# Pulls the Docker images that the tests start, one `docker pull` each, and prints the seconds each took.  It is a step
# and no check: the legs of the test-database matrix of build.yml and the test-postgres and test-sqlserver jobs of
# nightly.yml run it before the tests, so that the time a pull takes shows apart from the time a test takes, and a
# person can run it to have the images before a first test run.
# An argument that holds `:` or `/`, as every pinned image does, is an image; any other is an engine that
# tools/test-scopes.txt declares.  It pulls the default image of each engine named, or of every declared engine when
# none is named, which it reads from the registry, tests/DatabaseTests/TestHarness/pinned-images.txt, then each image
# given, such as the floor images.  Every argument is checked before the first pull.
# It needs Docker.
# Usage: pull-test-images.sh [engine ...] [image ...]
set -euo pipefail

SCOPES='tools/test-scopes.txt'

usage() {
    echo 'Usage: pull-test-images.sh [engine ...] [image ...]' >&2
    echo "An engine is one that $SCOPES declares: ${declared[*]}." >&2
    exit 2
}

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"
# shellcheck source=tools/platform.sh
source tools/platform.sh
# shellcheck source=tools/pinned-images.sh
source tools/pinned-images.sh

# The engines, from the lines of the scopes file that declare them.
declared=()
while read -r kind name _ || [[ -n "$kind" ]]; do
    if [[ "$kind" == engine ]]; then
        declared+=("$name")
    fi
    kind=''
done <"$SCOPES"

# The default image of an engine, read from the registry and not repeated here.  An engine the registry lacks fails,
# since it has no default image to pull.
default_image_of() {
    pinned_images "$1" default
}

engines=()
images=()
for argument in "$@"; do
    case "$argument" in
    *:* | */*) images+=("$argument") ;;
    *)
        known=false
        for engine in "${declared[@]}"; do
            if [[ "$engine" == "$argument" ]]; then known=true; fi
        done
        if [[ "$known" == false ]]; then usage; fi
        engines+=("$argument")
        ;;
    esac
done
if [[ ${#engines[@]} -eq 0 ]]; then
    engines=("${declared[@]}")
fi

# Every default is read before the first pull, so that an engine with no image fails before anything is pulled.
defaults=()
for engine in "${engines[@]}"; do
    defaults+=("$(default_image_of "$engine")")
done

# An image that is given twice, or that is a default too, is pulled twice: the second is fast, and shows as such.
for image in "${defaults[@]}" ${images[@]+"${images[@]}"}; do
    start="$SECONDS"
    run_docker pull --quiet "$image" >/dev/null
    echo "$image: $((SECONDS - start)) s"
done
