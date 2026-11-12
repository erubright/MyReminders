#!/bin/sh
set +e   # We do explicit error checks

main() {
    cd "$(dirname "$0")" || die "can't cd to dir of $0"
    load_env
    parse_options "$@"
    export BUILD_VERSION
    log_debug "test: build version: $BUILD_VERSION"
    docker compose --profile test up -d socat
    docker compose --profile test run --name integration-tests --rm --no-deps integration-tests \
        || die "test: docker compose run failed"
    docker compose --profile test down socat
}

load_env() {
  . ./.env || die "sourcing env failed"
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
    [ -n "$BUILD_NUMBER" ] || [ $VERBOSE -ge 1 ] && echo "DEBUG: $1"
}

die() {
    echo "ERROR: $1" >&2
    exit 1
}

main "$@"
