#!/bin/sh

main() {
    set +e   # We do explicit error checks
    cd "$(dirname "$0")" || die "cd to $0 dir failed"
    set -a; . ./.env || die "failed to source environment file"; set +a
    parse_options "$@"
    [ -n "$BUILD_VERSION" ] && export BUILD_VERSION
    [ -n "$NO_DEPS" ] && export NO_DEPS
    log_debug "start: build version: $BUILD_VERSION"
    
    docker network inspect MyReminders >/dev/null 2>&1 || docker network create MyReminders
    
    if ! docker compose --profile no_deps up -d fluent-bit; then
        echo "start::dependents failed: dumping Docker logs"
        docker compose --profile fl logs --tail 20000
        die "start::fluent-bit failed"
    fi
    if is_start_deps; then
      if ! docker compose --profile deps run --rm wait_for_dependents; then
          echo "start::dependents failed: dumping Docker logs"
          docker compose --profile deps logs --tail 20000
          die "start::dependents failed"
      fi
    fi
    if ! docker compose up -d --no-build; then
          echo "start::up failed: dumping Docker logs"
          docker compose logs --tail 20000
          die "start::up failed"
    fi
    if ! docker compose run --rm waiter; then
        echo "start::wait failed: dumping Docker logs"
        docker compose logs --tail 20000
        die "start::wait failed"
    fi
}

parse_options() {
    VERBOSE=0
    NO_DEPS=0
    while [ $# -gt 0 ]; do
        case "$1" in
            -bv|--build_version) BUILD_VERSION="$2"; shift ;;
            -h|--help) print_usage; exit 0 ;;
            -v|--verbose) VERBOSE=$(($VERBOSE + 1)) ;;
            -nd|--no-deps) NO_DEPS=$((NO_DEPS + 1)) ;;
            *) print_usage; die "invalid option '$1'";;
        esac
        shift
  done
}

is_no_deps() {
  [ $NO_DEPS -ge 1 ]
}

is_start_deps() {
  [ $NO_DEPS -eq 0 ]
}

print_usage() {
    echo "Usage: $0 OPTIONS"
    echo "  -bv --build_version: version/tag for images"
    echo "  -h --help: help"
    echo "  -nd --no-deps: do not start dependent services"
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
