#!/usr/bin/env bash
# Runs a mutation test of one of the two source projects with Stryker, or compares the reports of two runs.  It is no
# check: a person runs it on a folder of a project with that folder's tests, which takes minutes, where a whole
# project takes more than a night, and neither pre-commit-validation.sh nor build.yml runs it.
# Stryker refuses the repository root, where it finds the solution, so a run starts in the folder of the project it
# mutates, with the stryker-config.json there.  It builds in the working tree, so one run at a time holds the lock,
# the folder artifacts/mutation/.running.
# A run is two runs of Stryker.  The first tests nothing and finds the static mutants, those of a static initialiser
# or constructor; the second leaves them out.  Stryker's runner tests a static mutant in a process it goes on using,
# whose state then fails tests under the mutants that follow, so a run that tested one reports kills that are not
# real, and the script fails it.  It fails a run whose test host crashed as well, which tests almost nothing and has
# a score of 100%.  tools/README.md has what a report holds and Stryker's other limits.
# A run keeps the static mutants out, since Stryker's runner reports false kills after it tests one: do not remove the
# first of the two runs or the check of its report, nor the stack size and the check for crashes.  tools/README.md says
# why, under "The two runs of a run" and "When the test host crashes".
# Usage: mutation-test.sh <generator|tool> [--output <folder>] [--tests <filter>] [<glob> ...]
#        mutation-test.sh compare <before.json> <after.json>
# A glob names source files from the project's folder, as 'Parsing/*.cs', and with none every file is tested.  It
# never starts with '**/', which Stryker also matches against a file's full path, and so against the checkout's.  The
# filter is Stryker's --test-case-filter.  The output folder defaults to artifacts/mutation/<generator|tool>; the
# report is reports/mutation-report.json in it, static/ in it holds the first run, and stryker.log in each is what
# its run of Stryker printed.
set -euo pipefail

usage() {
    {
        echo 'Usage: mutation-test.sh <generator|tool> [--output <folder>] [--tests <filter>] [<glob> ...]'
        echo '       mutation-test.sh compare <before.json> <after.json>'
    } >&2
    exit 2
}

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
called_in="$PWD"

# Prints a path as an absolute one, read from the folder the script was called in.  A path that starts at a drive, as
# C:/Users, is absolute too, under Git Bash on Windows.
absolute() {
    case "$1" in
    /* | [A-Za-z]:[/\\]*) printf '%s\n' "$1" ;;
    *) printf '%s\n' "$called_in/$1" ;;
    esac
}

# tools/MutationReport reads a report.  It is built once and then run from its output, so that nothing a build
# prints is taken for its answer, and what the build prints is shown only when it fails.
build_report_tool() {
    local built
    if ! built="$(dotnet build "$root/tools/MutationReport" --nologo --verbosity quiet 2>&1)"; then
        printf '%s\n' "$built" >&2
        exit 1
    fi
}
report_tool() {
    dotnet "$root/tools/MutationReport/bin/Debug/net10.0/SqlSource.MutationReport.dll" "$@"
}

[[ $# -ge 1 ]] || usage
target="$1"
shift

if [[ "$target" == compare ]]; then
    [[ $# -eq 2 ]] || usage
    before="$(absolute "$1")"
    after="$(absolute "$2")"
    build_report_tool
    report_tool compare "$before" "$after"
    exit
fi

case "$target" in
generator) project='src/SqlSource' ;;
tool) project='src/SqlSource.Tool' ;;
*) usage ;;
esac

output="$root/artifacts/mutation/$target"
tests=()
mutate=()
while [[ $# -gt 0 ]]; do
    case "$1" in
    --output)
        [[ $# -ge 2 ]] || usage
        output="$(absolute "$2")"
        shift 2
        ;;
    --tests)
        [[ $# -ge 2 ]] || usage
        tests=(--test-case-filter "$2")
        shift 2
        ;;
    --*) usage ;;
    *)
        mutate+=(--mutate "$1")
        shift
        ;;
    esac
done
if [[ ${#mutate[@]} -eq 0 ]]; then
    mutate=(--mutate '**/*.cs')
fi

# mkdir makes the folder or fails, in one step, so two runs that start together cannot both take the lock.
lock="$root/artifacts/mutation/.running"
mkdir -p "$root/artifacts/mutation"
if ! mkdir "$lock" 2>/dev/null; then
    {
        echo "Another mutation run holds $lock."
        echo 'Stryker builds in the working tree, so two runs cannot share a checkout.'
        echo 'If no run is going, remove that folder and run again.'
    } >&2
    exit 2
fi
trap 'rmdir "$lock"' EXIT
trap 'exit 130' INT TERM

build_report_tool
cd "$root/$project"

# Runs Stryker, and writes what it prints to the file that the first argument names as well.  The variable is the size
# of a thread's stack, in hex, and so 64 MB where the default is 1.5 MB on Windows and usually 8 MB on Linux.  Stryker
# compiles every mutant of a method into it, and the stack frame of some is then so large that a deep recursion of a
# test ends the test host, under each mutant that the test is run for.  Only this name of the variable has an effect:
# DOTNET_DefaultStackSize has none.
run_stryker() {
    local log="$1"
    shift
    DOTNET_Thread_DefaultStackSize=4000000 dotnet stryker --skip-version-check "$@" | tee "$log"
}
mkdir -p "$output/static"

# The first run: every file, and of each only an empty span, so that Stryker lists every mutant and tests none.  A
# pattern that excludes a file whole would have it leave that file's mutants out of the report.
run_stryker "$output/static/stryker.log" --output "$output/static" --reporter json --reporter progress \
    --mutate '**/*.cs{0..1}' ${tests[@]+"${tests[@]}"}
exclusions="$output/static/exclusions.txt"
report_tool static "$output/static/reports/mutation-report.json" >"$exclusions"
# The report tool ends its lines as its platform does, so on Windows each keeps a carriage return, which would make
# the last span of the line one Stryker never matches.
while IFS= read -r exclusion; do
    exclusion="${exclusion%$'\r'}"
    [[ -n "$exclusion" ]] || continue
    mutate+=(--mutate "$exclusion")
done <"$exclusions"

# The second run.  The expansion of tests is this long because bash 3.2 takes an empty array for an unset variable.
status=0
run_stryker "$output/stryker.log" --output "$output" "${mutate[@]}" ${tests[@]+"${tests[@]}"} || status=$?

report="$output/reports/mutation-report.json"
if [[ -f "$report" ]]; then
    if ! report_tool static "$report" >/dev/null; then
        echo "The run tested a static mutant that its first run did not find, so $report is not to be used." >&2
        [[ "$status" -ne 0 ]] || status=1
    fi
    if ! report_tool crashes "$report" "$output/static/stryker.log" "$output/stryker.log"; then
        echo "The check for a crashed test host failed, so $report is not to be used." >&2
        [[ "$status" -ne 0 ]] || status=1
    fi
    echo "Report: $report"
fi
exit "$status"
