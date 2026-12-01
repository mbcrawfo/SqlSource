# shellcheck shell=bash
# The conversions a script needs to run under Git Bash on Windows, sourced by every script that runs docker or hands a
# host path to a Windows program, and no-ops on Linux and macOS.  Sourcing it runs nothing.
#
# Git Bash rewrites an argument that looks like a Unix path into a Windows path before it starts a Windows program, so
# docker would get C:/Program Files/Git/mnt for the container's /mnt; run_docker turns that off for the one command.
# It never rewrites a path written into a file, and inside an argument's value it rewrites some (-p:Name=/tmp/x) and
# not others (a path after a ';' or inside %22), so every such path goes through native_path, which gives the
# spelling a Windows program reads.  ScriptPortabilityTests of
# tests/SqlSource.Repository.Tests/Validation/ fails on a script that does neither where it must.
#
# It also has use_dotnet_home, which a script that runs dotnet in a home of its own needs on every system.

# Succeeds under Git Bash or Cygwin on Windows.
on_windows() {
    case "${OSTYPE:-}" in
    msys* | cygwin*) return 0 ;;
    *) return 1 ;;
    esac
}

# The path in the spelling a Windows program reads, with forward slashes (C:/Users/...), or the path unchanged.
native_path() {
    if on_windows; then
        cygpath -m -- "$1"
    else
        printf '%s\n' "$1"
    fi
}

# The path as a Windows program prints it, with backslashes (C:\Users\...), or the path unchanged: for comparing a path
# with what such a program wrote.
windows_path() {
    if on_windows; then
        cygpath -w -- "$1"
    else
        printf '%s\n' "$1"
    fi
}

# docker with its arguments as written, so that a path inside the container reaches it unchanged.  A host path given to
# it goes through native_path.
run_docker() {
    MSYS_NO_PATHCONV=1 docker "$@"
}

# Gives every later run of dotnet the folder as its home, in place of the user's.  The first run in a home writes
# outside it too: on Windows it adds the home's tools folder to the Path of the user, where it stays after the folder
# is deleted, and it creates the HTTPS development certificate of a user who has none.  Both are turned off first.
# It fails when the folder cannot be converted: dotnet takes an empty home as none, and would use the user's.
# DotnetHomesTests of tests/SqlSource.Repository.Tests/Validation/ fails when these lines change, and on another script
# that names a home.
use_dotnet_home() {
    export DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=0
    export DOTNET_GENERATE_ASPNET_CERTIFICATE=0
    DOTNET_CLI_HOME="$(native_path "$1")" && export DOTNET_CLI_HOME
}
