#!/usr/bin/env bash
# Runs the validations that the uncommitted change could break: formatting, linting, the manual's site, build, tests
# and the three package checks, for the sqlfluff templater in src/sqlfluff-templater-sqlsource/ its three checks,
# ruff check, ruff format --check and pytest, through uv, and sqlfluff on the .sql files, through tools/sqlfluff.sh.
# A step, or an engine's container test projects, is skipped when nothing in the change reaches them: the engines, their
# projects and the scope of each path are the lines of tools/test-scopes.txt, and no engine is named here.
# --full runs everything, as a clean tree, a change to this script and a changed path of no known kind do.
# Rewrites nothing.  Every step runs even when an earlier one fails, except that the tests and the package checks are
# skipped when the build fails, and the package checks when the pack fails.
# Usage: pre-commit-validation.sh [--full] [--plan [path ...]]   --plan prints what a run would do and why, and runs
# nothing.  The paths after it replace the change set, so the rules can be tried without editing the tree.
set -euo pipefail

SOLUTION='SqlSource.slnx'
SCOPES='tools/test-scopes.txt'

usage() {
    echo 'Usage: pre-commit-validation.sh [--full] [--plan [path ...]]' >&2
    exit 2
}

full=false
plan=false
planned=()
while [[ $# -gt 0 ]]; do
    case "$1" in
    --full) full=true ;;
    --plan)
        plan=true
        shift
        planned=("$@")
        break
        ;;
    *) usage ;;
    esac
    shift
done

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$repo_root"
# shellcheck source=tools/platform.sh
source tools/platform.sh

# The decisions, one function each, each taking a path from the repository root and setting its result.  The step
# rules are positive triggers, so a kind of file that none of them knows makes the run full instead of skipping its
# checks.
is_known_kind() {
    # Add a kind here only after the trigger of every check that reads it handles it, since a kind that is listed no
    # longer makes the run full, and an unlisted one does.
    known=true
    case "$1" in
    src/sqlfluff-templater-sqlsource/*) return ;;
    *.cs | *.csproj | *.props | *.targets | *.slnx | *.md | *.sql | *.json | *.sh | *.txt) return ;;
    .github/workflows/*.yml | .github/workflows/*.yaml | examples/*/docker-compose.yml | site/*.yml) return ;;
    tools/sqlfluff.Dockerfile | tools/sqlfluff.Dockerfile.dockerignore) return ;;
    esac
    case "${1##*/}" in
    .editorconfig | .gitignore | .worktreeinclude | .sqlfluff | .sqlfluffignore) return ;;
    esac
    known=false
}

# The files that the formatters read as configuration, and format.sh itself, so a change to one can change the verdict
# on any file: Directory.Packages.props pins the analyzers and dotnet-tools.json pins CSharpier.  CSharpier formats the
# .slnx files too, and they reach it only this way, since the changed files that format is limited to are the .cs files.
formats_everything() {
    everything=false
    if [[ "$1" == format.sh ]]; then
        everything=true
    fi
    case "${1##*/}" in
    .editorconfig | *.globalconfig | *.props | *.targets | *.csproj | *.slnx | global.json | dotnet-tools.json)
        everything=true
        ;;
    .csharpierrc* | .csharpierignore) everything=true ;;
    esac
}

# tools/test-scopes.txt, read once.  Its patterns hold no glob character, escape or extended glob operator but `*`,
# which the C# reader refuses, and `*` matches `/` in bash as it does there, so matching a path against the pattern
# unquoted gives the same answer.  The file is not validated here, which tests/SqlSource.Repository.Tests does; an
# engine's name is a lower-case letter, then lower-case letters and digits, so it can be part of a variable's name.
engines=()
scope_names=()
scope_patterns=()
project_engines=()
project_paths=()
while read -r kind second third || [[ -n "$kind" ]]; do
    case "$kind" in
    '' | '#'*) ;;
    engine) engines+=("$second") ;;
    project)
        project_engines+=("$second")
        project_paths+=("$third")
        ;;
    *)
        scope_names+=("$kind")
        scope_patterns+=("$second")
        ;;
    esac
    kind=''
done <"$SCOPES"
if [[ ${#engines[@]} -eq 0 ]]; then
    echo "pre-commit-validation.sh: $SCOPES declares no engine" >&2
    exit 1
fi

scope_of() {
    local index
    for index in "${!scope_patterns[@]}"; do
        # shellcheck disable=SC2053 # Unquoted, so that the pattern's `*` matches.
        if [[ "$1" == ${scope_patterns[index]} ]]; then
            scope="${scope_names[index]}"
            return
        fi
    done
    scope=all
}

# A path that can change what is packed or how the packages are checked.  README.md is the generator's readme, and
# tools/check-package-install.sh copies the example's Users.sql and its sidecar, and replays the bundle of
# tests/SqlSource.Tool.Tests/Fixtures/Bundles/postgres/select-left-join with the packed tool.  Every .props and .targets
# file at the root counts, since MSBuild imports the Directory.Build files and Directory.Packages.props on its own, and
# any of them can import another.  The templater's project, with the corpus that a change to the parser writes, is
# Python, which dotnet pack does not pack.
needs_packages() {
    packages=false
    case "$1" in
    src/sqlfluff-templater-sqlsource/*) ;;
    src/* | tools/package-install/* | tools/check-*.sh | examples/PostgresExamples/Models/Users.sql* | \
        tests/SqlSource.Tool.Tests/Fixtures/Bundles/postgres/select-left-join/*)
        packages=true
        ;;
    */*) ;;
    *.props | *.targets | global.json | *.slnx | dotnet-tools.json | README.md) packages=true ;;
    esac
}

# Every temporary file goes here, the plan's included, and none is left behind.
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# The change set is what differs from HEAD, untracked files included.  It is read with -z, so that git does not quote
# a path that holds a space or a quote, and through a file, since bash 3.2 cannot see the status of a process
# substitution.  A git command that fails makes the run full, since its change set is unknown.
changes=()
git_failure=''
collect() {
    local error
    # git's error is kept to its first line, so that the failure reads as one message and not as git's usage text.
    if ! "$@" >"$work/paths" 2>"$work/error"; then
        error="$(head -n 1 "$work/error")"
        echo "pre-commit-validation.sh: '$*' failed (${error:-no message}), so everything runs" >&2
        if [[ -z "$git_failure" ]]; then
            git_failure="'$*' failed"
        fi
        return
    fi
    while IFS= read -r -d '' path; do
        changes+=("$path")
    done <"$work/paths"
}
if [[ ${#planned[@]} -gt 0 ]]; then
    for path in "${planned[@]}"; do
        while [[ "$path" == ./* ]]; do
            path="${path#./}"
        done
        changes+=("$path")
    done
else
    collect git diff -z --name-only --no-renames HEAD
    collect git ls-files -z --others --exclude-standard
fi

# A clean tree is almost always a check before a push, so it runs everything.
full_reason=''
if [[ "$full" == true ]]; then
    full_reason='--full'
elif [[ -n "$git_failure" ]]; then
    full_reason="$git_failure"
elif [[ ${#changes[@]} -eq 0 ]]; then
    full_reason='the tree is clean'
fi

# Each trigger holds the first path that sets it off, which is the reason that the plan and the summary give.
first() {
    if [[ -z "${!1}" ]]; then
        printf -v "$1" '%s' "$path"
    fi
}
unknown=''
script_trigger=''
format_all=''
format_files=()
no_format='no .cs file changed'
shell_trigger=''
workflow_trigger=''
site_trigger=''
# Each engine's trigger is engine_<name>_trigger, so that no engine's name can take a step's.
for engine in "${engines[@]}"; do
    printf -v "engine_${engine}_trigger" '%s' ''
done
packages_trigger=''
templater_trigger=''
sql_trigger=''
for path in ${changes[@]+"${changes[@]}"}; do
    is_known_kind "$path"
    formats_everything "$path"
    # The scopes file places every path, so a change to it can move any path into any engine's scope.
    scope=all
    if [[ "$path" != "$SCOPES" ]]; then scope_of "$path"; fi
    needs_packages "$path"
    if [[ "$known" == false ]]; then first unknown; fi
    if [[ "$path" == pre-commit-validation.sh || "$path" == tools/platform.sh ]]; then first script_trigger; fi
    if [[ "$everything" == true ]]; then first format_all; fi
    # shfmt takes its layout from .editorconfig.
    if [[ "$path" == *.sh || "${path##*/}" == .editorconfig ]]; then first shell_trigger; fi
    # actionlint reads the workflows, and its script is how it runs.
    if [[ "$path" == .github/workflows/* || "$path" == tools/actionlint.sh ]]; then first workflow_trigger; fi
    # docfx builds site/ alone, with the version that dotnet-tools.json pins, through its script.
    if [[ "$path" == site/* || "$path" == dotnet-tools.json || "$path" == tools/build-site.sh ]]; then
        first site_trigger
    fi
    # A list of engines is their names joined by commas, so an engine is in it when the list, between commas, holds
    # the name between commas.
    for engine in "${engines[@]}"; do
        if [[ "$scope" == all || ",$scope," == *",$engine,"* ]]; then first "engine_${engine}_trigger"; fi
    done
    if [[ "$packages" == true ]]; then first packages_trigger; fi
    # uv runs ruff and pytest in the project's folder, from its .python-version and uv.lock.
    # format.sh runs the templater's ruff steps too, so a change to it sets off the templater's checks.
    if [[ "$path" == src/sqlfluff-templater-sqlsource/* || "$path" == format.sh ]]; then first templater_trigger; fi
    # sqlfluff reads the .sql files with the settings of each folder, and the templater takes each file's SqlSource
    # dialect from its sqlsource.json, through the image that its script builds with the templater, so a change to any
    # of them can change its verdict on any file.
    case "$path" in
    *.sql | .sqlfluff | */.sqlfluff | .sqlfluffignore | sqlsource.json | */sqlsource.json | tools/sqlfluff.* | \
        src/sqlfluff-templater-sqlsource/*)
        first sql_trigger
        ;;
    esac
    # A deleted file has nothing to format, but its scopes still apply.
    if [[ "$path" == *.cs && -f "$path" ]]; then
        format_files+=("$path")
    elif [[ "$path" == *.cs ]]; then
        no_format='no changed .cs file exists'
    fi
done
# This script makes every decision, and invokes every check, so a change to it can change any verdict, and so can a
# change to tools/platform.sh, which this script and every check's script source.
if [[ -n "$script_trigger" && -z "$full_reason" ]]; then
    full_reason='pre-commit-validation.sh or tools/platform.sh changed'
fi
if [[ -n "$unknown" && -z "$full_reason" ]]; then
    full_reason="$unknown is of no known kind"
fi

format_trigger=''
format_args=(--check style analyzers csharpier)
if [[ -n "$format_all" ]]; then
    format_trigger="everything, for $format_all"
elif [[ ${#format_files[@]} -gt 0 ]]; then
    format_trigger="${#format_files[@]} changed .cs file(s)"
    if [[ -z "$full_reason" ]]; then
        format_args+=(-- "${format_files[@]}")
    fi
fi

# Each verdict is decided once, from its trigger and the reason to skip without one, into <name>_go and <name>_why.  A
# full run sets off every trigger.  The plan, the run and the summary all read these.
decide() {
    local go=true why="${full_reason:-$2}"
    if [[ -z "$why" ]]; then
        go=false
        why="$3"
    fi
    printf -v "${1}_go" '%s' "$go"
    printf -v "${1}_why" '%s' "$why"
}
no_scope='no change in its scope'
decide always always ''
decide format "$format_trigger" "$no_format"
decide shell "$shell_trigger" 'no .sh file or .editorconfig changed'
decide workflow "$workflow_trigger" 'no workflow or tools/actionlint.sh changed'
decide site "$site_trigger" 'nothing under site/ changed'
decide templater "$templater_trigger" 'nothing under src/sqlfluff-templater-sqlsource/ changed'
decide sql "$sql_trigger" 'no .sql file, sqlfluff or SqlSource setting, tools/sqlfluff.* or templater file changed'
for engine in "${engines[@]}"; do
    trigger_name="engine_${engine}_trigger"
    decide "engine_$engine" "${!trigger_name}" "$no_scope"
done
decide packages "$packages_trigger" 'no change reaches the packages'

# The templater's checks need uv, which installs the project's Python and creates its virtual environment on the first
# run.  A missing tool fails the run here, and not as three failed steps.
# shellcheck disable=SC2154 # decide sets templater_go, through printf -v.
if [[ "$plan" == false && "$templater_go" == true ]] && ! command -v uv >/dev/null 2>&1; then
    echo 'pre-commit-validation.sh: uv is not installed, which the templater needs: https://docs.astral.sh/uv/' >&2
    exit 1
fi

# Every restore below runs in locked mode, as it does in CI, so that a stale packages.lock.json fails the validation
# instead of being rewritten by it.
export RestoreLockedMode=true

results=()
failed=0

run_step() {
    local name="$1"
    shift
    printf '\n==> %s\n' "$name"
    if "$@"; then
        results+=("passed   $name")
        return 0
    fi
    results+=("FAILED   $name")
    failed=1
    return 1
}

# Runs a step when its verdict says so, and records the skip otherwise.  Under --plan it prints the verdict instead.
# Without a command it only records the decision, as for an engine's test projects that the test step leaves out.
step() {
    local name="$1" go_name="${2}_go" why_name="${2}_why"
    local go="${!go_name}" why="${!why_name}" action=run
    shift 2
    if [[ "$go" == false ]]; then
        action=skip
    fi
    if [[ "$plan" == true ]]; then
        printf '  %-4s  %-20s  %s\n' "$action" "$name" "$why"
        return 0
    fi
    if [[ "$go" == false ]]; then
        results+=("skipped  $name ($why)")
        return 0
    fi
    if [[ $# -gt 0 ]]; then
        run_step "$name" "$@"
    fi
}

# Records each named step as skipped for one reason, as when the build fails.
skip_all() {
    local reason="$1" name
    shift
    for name in "$@"; do
        results+=("skipped  $name ($reason)")
    done
}

# A string of the solution filter, escaped for JSON.
json_string() {
    printf '"%s"' "$(printf '%s' "$1" | sed 's/[\\"]/\\&/g')"
}

# The projects of the solution.  sed reads a project only when its tag and its Path are on one line, and CSharpier
# wraps a long element over several, so the tags are also counted with the lines joined, to find a project it missed.
solution_projects=()
while IFS= read -r project; do
    solution_projects+=("$project")
done < <(sed -n 's/.*<Project Path="\([^"]*\)".*/\1/p' "$SOLUTION")
solution_tags=$(($(tr '\n' ' ' <"$SOLUTION" | { grep -o -E '<Project[[:space:]/>]' || true; } | wc -l)))

# The test step runs a solution filter of every project but the container projects whose engine is skipped, and the
# solution itself when no engine is.  The projects in the filter still run in parallel, as they do for the solution.  A
# filter of a solution that was not read whole would drop a project without a word, so then the solution runs, and
# every engine with it.
test_solution="$work/tests.slnf"
test_through="a filter of $SOLUTION"
every_engine=true
for engine in "${engines[@]}"; do
    go_name="engine_${engine}_go"
    if [[ "${!go_name}" != true ]]; then every_engine=false; fi
done
if [[ "$every_engine" == true ]]; then
    test_solution="$SOLUTION"
    test_through="$SOLUTION"
elif [[ ${#solution_projects[@]} -ne $solution_tags ]]; then
    unread="${#solution_projects[@]} of the $solution_tags projects of $SOLUTION were read"
    echo "pre-commit-validation.sh: warning: only $unread, so the tests run the whole solution" >&2
    test_solution="$SOLUTION"
    test_through="$SOLUTION"
    for engine in "${engines[@]}"; do
        decide "engine_$engine" "$unread" "$no_scope"
    done
fi
filter_projects=''
project_plan=()
for project in ${solution_projects[@]+"${solution_projects[@]}"}; do
    decision=always
    for index in "${!project_paths[@]}"; do
        if [[ "${project_paths[index]}" == "$project" ]]; then
            decision="engine_${project_engines[index]}"
        fi
    done
    go_name="${decision}_go"
    why_name="${decision}_why"
    action=skip
    if [[ "${!go_name}" == true ]]; then
        action=run
        filter_projects+="${filter_projects:+,}$(json_string "$project")"
    fi
    project_plan+=("$(printf '        %-4s  %s  (%s)' "$action" "$project" "${!why_name}")")
done

if [[ "$plan" == true ]]; then
    if [[ -n "$full_reason" ]]; then
        printf 'Full run: %s.\n' "$full_reason"
    else
        printf 'Partial run of %s changed path(s).\n' "${#changes[@]}"
    fi
elif [[ "$test_solution" != "$SOLUTION" ]]; then
    # dotnet reads the solution's path from the filter, so it is in the spelling dotnet reads.
    solution_native="$(native_path "$repo_root")/$SOLUTION"
    printf '{"solution":{"path":%s,"projects":[%s]}}\n' "$(json_string "$solution_native")" "$filter_projects" \
        >"$test_solution"
fi

# Each package check is tools/check-<name>.sh, and takes the folder that the pack writes.
PACKAGE_CHECKS=(package package-install tool-install)
package_folder="$work/packages"
step 'format' format ./format.sh "${format_args[@]}" || true
step 'editorconfig-checker' always tools/editorconfig-checker.sh || true
step 'shellcheck' shell tools/shellcheck.sh || true
step 'shfmt' shell tools/shfmt.sh --check || true
step 'actionlint' workflow tools/actionlint.sh || true
step 'sqlfluff' sql tools/sqlfluff.sh --check || true
templater_dir='src/sqlfluff-templater-sqlsource'
# --locked makes a stale uv.lock fail the validation instead of being rewritten by it, as a restore's locked mode does.
step 'templater lint' templater uv run --locked --directory "$templater_dir" ruff check || true
step 'templater format' templater uv run --locked --directory "$templater_dir" ruff format --check || true
step 'templater tests' templater uv run --locked --directory "$templater_dir" pytest || true
step 'site' site tools/build-site.sh || true
if step 'build' always dotnet build "$SOLUTION"; then
    step 'test' always dotnet test --solution "$test_solution" --no-build || true
    if [[ "$plan" == true ]]; then
        printf '        through %s\n' "$test_through"
        printf '%s\n' "${project_plan[@]}"
    fi
    for engine in "${engines[@]}"; do
        step "$engine tests" "engine_$engine"
    done
    if step 'pack' packages dotnet pack "$SOLUTION" --output "$package_folder"; then
        for check in "${PACKAGE_CHECKS[@]}"; do
            step "$check" packages "tools/check-$check.sh" "$package_folder" || true
        done
    else
        skip_all 'the pack failed' "${PACKAGE_CHECKS[@]}"
    fi
else
    skip_all 'the build failed' test pack "${PACKAGE_CHECKS[@]}"
fi

if [[ "$plan" == true ]]; then
    exit 0
fi
printf '\nSummary:\n'
printf '  %s\n' "${results[@]}"
if [[ -n "$full_reason" ]]; then
    printf '\nFull run: %s.\n' "$full_reason"
else
    printf '\nPartial run: ./pre-commit-validation.sh --full runs every check.\n'
fi
exit "$failed"
