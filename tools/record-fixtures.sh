#!/usr/bin/env bash
# Records the fixture cases of a describer: describes the query.sql of each case under
# tests/SqlSource.Tool.Tests/Fixtures/Describers/<engine> against that engine's server in a container, and writes the
# case's capture.json and expected.json.  It is no check: a person runs it, after a change to what the describer asks
# or answers or to the engine's schema.sql, and reads the diff of what it wrote before committing it.
# It needs Docker.  The image is the one of the tests, which SQLSOURCE_TESTS_POSTGRES_IMAGE,
# SQLSOURCE_TESTS_SQLSERVER_IMAGE, SQLSOURCE_TESTS_MYSQL_IMAGE or SQLSOURCE_TESTS_MARIADB_IMAGE overrides.  An engine
# with no case has nothing to record, and runs no test.
# Usage: record-fixtures.sh [engine]   (every engine of ENGINES when none is given)
set -euo pipefail

# The engines that have fixtures, each with a row in engine_row, by the name of its dialect and of its fixtures' folder.
ENGINES=(postgres mssql mysql mariadb)

usage() {
    local IFS='|'
    echo "Usage: record-fixtures.sh [${ENGINES[*]}]" >&2
    exit 2
}

# Sets the row of an engine: its test project, the folder of its cases, its test class, the variable that names
# another image and the engine's name in the registry of images, tests/DatabaseTests/TestHarness/pinned-images.txt,
# whose default image is the one it records on.
engine_row() {
    case "$1" in
    postgres)
        project='tests/DatabaseTests/Postgres'
        cases='tests/SqlSource.Tool.Tests/Fixtures/Describers/postgres'
        tests='SqlSource.DatabaseTests.Postgres.Describer.FixtureCasesTests'
        image_variable='SQLSOURCE_TESTS_POSTGRES_IMAGE'
        image_engine='postgres'
        ;;
    mssql)
        project='tests/DatabaseTests/SqlServer'
        cases='tests/SqlSource.Tool.Tests/Fixtures/Describers/mssql'
        tests='SqlSource.DatabaseTests.SqlServer.Describer.FixtureCasesTests'
        image_variable='SQLSOURCE_TESTS_SQLSERVER_IMAGE'
        image_engine='sqlserver'
        ;;
    mysql)
        project='tests/DatabaseTests/MySql'
        cases='tests/SqlSource.Tool.Tests/Fixtures/Describers/mysql'
        tests='SqlSource.DatabaseTests.MySqlFamily.Describer.FixtureCasesTests'
        image_variable='SQLSOURCE_TESTS_MYSQL_IMAGE'
        image_engine='mysql'
        ;;
    mariadb)
        project='tests/DatabaseTests/MariaDb'
        cases='tests/SqlSource.Tool.Tests/Fixtures/Describers/mariadb'
        tests='SqlSource.DatabaseTests.MySqlFamily.Describer.FixtureCasesTests'
        image_variable='SQLSOURCE_TESTS_MARIADB_IMAGE'
        image_engine='mariadb'
        ;;
    *)
        usage
        ;;
    esac
}

record() {
    local engine="$1" project cases tests image_variable image_engine
    engine_row "$engine"

    # The default image is named in one place, the registry, which is read here and not repeated.
    local default_image
    default_image="$(pinned_images "$image_engine" default)"
    local image="${!image_variable:-$default_image}"
    # A case is a folder of the engine's that holds a query.sql, as the test finds them: a folder without one is no
    # case, and is neither recorded nor counted.
    local count
    count="$(find "$cases" -mindepth 2 -maxdepth 2 -type f -name query.sql | wc -l | tr -d ' ')"

    printf 'Recording %s cases of %s against %s ... ' "$count" "$engine" "$image"
    # An engine with no case runs no test, whose class it may not have yet.
    if [[ "$count" -eq 0 ]]; then
        echo 'nothing to record'
        return
    fi
    local output
    if ! output="$(SQLSOURCE_RECORD_FIXTURES=1 dotnet test --project "$project" -- --filter-class "$tests" 2>&1)"; then
        echo 'failed'
        echo "$output" >&2
        exit 1
    fi
    echo 'done'
}

if [[ $# -gt 1 ]]; then
    usage
fi

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"
# shellcheck source=tools/pinned-images.sh
source tools/pinned-images.sh

# The arguments are checked before anything runs: an engine with no row prints the usage.  record sets the row again
# for itself.
engines=("$@")
if [[ $# -eq 0 ]]; then
    engines=("${ENGINES[@]}")
fi
for engine in "${engines[@]}"; do
    engine_row "$engine"
done
for engine in "${engines[@]}"; do
    record "$engine"
done
