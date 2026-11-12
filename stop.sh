#!/bin/sh

VERBOSE=0

main() {
    set +e   # We do explicit error checks
    cd "$(dirname "$0")" || die "cd to $0 dir failed"
    load_env

#    if [ "None" = "$TEST_APP" ]; then
#        # Set TEST_APP to the special value "None" for projects that have no integration tests.
#        log_debug "stop: no integration test defined, skipping"
#        return 0
#    fi

    # Next, any -bv VERSION option will override BUILD_VERSION from the .env file.
    parse_options "$@"

    docker compose down --remove-orphans --volumes
    docker compose --profile deps down --volumes
    docker compose --profile no_deps down --volumes
}

load_env() {
    set -a; . ./.env || die "failed to source environment file ${PWD}/.env"; set +a

    # Validate the env config.
    [ -n "$TEST_APP" ] || die "TEST_APP is empty; it is required in $PWD/.env. If there are intentionally no integration tests for this project, use TEST_APP=None to indicate this."
    [ -n "$BUILD_VERSION" ] || die "BUILD_VERSION is empty; it is required in $PWD/.env"
}

parse_options() {
    VERBOSE=0
    while [ $# -gt 0 ]; do
        case "$1" in
            -bv|--build_version) BUILD_VERSION="$2"; shift ;;
            -h|--help) print_usage; exit 0 ;;
            -v|--verbose) VERBOSE=$(($VERBOSE + 1)) ;;
            *) print_usage; die "invalid option '$1'";;
        esac
        shift
    done
}

print_usage() {
    echo "Usage: $0 OPTIONS"
    echo "  -bv --build_version: version/tag for images"
    echo "  -h --help: help"
    echo "  -v --verbose: enable verbose logging (multiple times for more detail)"
}

log_debug() {
    is_jenkins_build || [ "$VERBOSE" -ge 1 ] && echo "DEBUG: $1"
}

is_jenkins_build() {
    [ -n "$BUILD_NUMBER" ]
}

die() {
    echo "ERROR: $1" >&2
    exit 1
}

main "$@"
