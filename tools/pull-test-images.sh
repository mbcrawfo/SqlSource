#!/usr/bin/env bash
# Pulls the Docker images that the tests start, one `docker pull` each, and prints the seconds each took.  It is a step
# and no check: the test legs on PostgreSQL and SQL Server of build.yml and the two allocation jobs and the two
# sync-async jobs of nightly.yml run it before the tests, so that the time a pull takes shows apart from the time a test
# takes, and a person can run it to have the images before a first test run.
# An argument that holds `:` or `/`, as every pinned image does, is an image; any other is an engine that
# tools/test-scopes.txt declares.  It pulls the default image of each engine named, or of every declared engine when
# none is named, which it reads from tests/DatabaseTests/TestHarness/DefaultImages.cs by the line that declares it, then
# each image given, such as the floor images.  Every argument is checked before the first pull.
# It needs Docker.
# Usage: pull-test-images.sh [engine ...] [image ...]
set -euo pipefail

IMAGES='tests/DatabaseTests/TestHarness/DefaultImages.cs'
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

# The engines, from the lines of the scopes file that declare them.
declared=()
while read -r kind name _ || [[ -n "$kind" ]]; do
    if [[ "$kind" == engine ]]; then
        declared+=("$name")
    fi
    kind=''
done <"$SCOPES"

# The default image of an engine, read from the constant of DefaultImages.cs that names it, and not repeated here.  An
# engine with no row fails, since it has no default image to pull.
default_image_of() {
    local constant image
    case "$1" in
    postgres) constant='Postgres' ;;
    sqlserver) constant='SqlServer' ;;
    *)
        echo "pull-test-images.sh: the engine $1 has no default image here." >&2
        exit 1
        ;;
    esac
    image="$(sed -n "s/.*const string $constant = \"\\(.*\\)\";.*/\\1/p" "$IMAGES")"
    if [[ -z "$image" ]]; then
        echo "$IMAGES has no line that declares $constant as a string." >&2
        exit 1
    fi
    echo "$image"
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

# Every default is read before the first pull, so that an engine with no row fails before anything is pulled.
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
