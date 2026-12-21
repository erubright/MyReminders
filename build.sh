#!/bin/bash

# We do error checks explicitly. The -e flag makes it tricky to work with
# functions that use a status code, so disable it (in case someone invokes the
# script with 'sh -e ...'
set +e
# For diagnostic reporting only, especially for when using Jenkins builds.
BUILD_SCRIPT_VERSION="1.2.0"

main() {
  cd "$(dirname "$0")" || die "can't cd to dir of $0"
  load_env
  parse_options "$@"
  log_debug "build script version $BUILD_SCRIPT_VERSION ($(do_sha1sum "$0" | cut -d " " -f 1))"
  setup_builder
  log_config

  if is_deploy_libs; then
    do_buildx_build deploy_libs builder
  else
    [ -n "$APPS" ] || die "The variable APPS is not set in the .env file. If there are intentionally no apps for this project, use APPS=None to indicate this."
    if [ "None" != "$APPS" ]; then
      for deployable in $(echo "$APPS" | sed -e 's/,/ /g'); do
        do_buildx_build "${deployable}" app
      done
    else
      log_debug "No apps defined"
    fi

    if [ "None" != "$APPS_DOTNET" ]; then
      for deployable in $(echo "$APPS_DOTNET" | sed -e 's/,/ /g'); do
        do_buildx_build_dotnet "${deployable}" app
      done
    else
      log_debug "No apps_dotnet defined"
    fi

    [ -n "$TEST_APP" ] || die "The variable TEST_APP is not set in the .env file. If there are intentionally no integration tests for this project, use TEST_APP=None to indicate this."
    if [ "None" != "$TEST_APP" ]; then
      log_debug "Building integration test image"
      do_buildx_build "${TEST_APP}" app "${TEST_OUTPUT_OPTIONS}"
    else
      # Set TEST_APP to the special value "None" for projects that have no integration tests.
      log_debug "No integration test defined"
    fi
  fi
}

load_env() {
  . ./.env || die "sourcing env failed"
}

parse_options() {
  BUILD_CONFIG=~/.cargo/config.toml
  DOTNET_BUILD_CONFIG=~/.nuget/NuGet/NuGet.Config
  OUTPUT_OPTIONS=--load
  TEST_OUTPUT_OPTIONS=--load
  VERBOSE=0
  DEPLOY_LIBS=0
  while [ $# -gt 0 ]; do
    case "$1" in
      -l|--load) OUTPUT_OPTIONS="--load" TEST_OUTPUT_OPTIONS="--load" ;;
      -p|--push) OUTPUT_OPTIONS="--push --platform=${PLATFORMS}"
                 TEST_OUTPUT_OPTIONS="--push --platform=${TEST_PLATFORMS:-$PLATFORMS}" ;;
      -n|--buildx_name) BUILDX_NAME="$2"; shift ;;
      -a|--buildx_args) BUILDX_ARGS="$2"; shift ;;
      -c|--cache_counter) CACHE_COUNTER="$2"; shift ;;
      -bc|--build_config) BUILD_CONFIG="$2"; shift ;;
      -bv|--build_version) BUILD_VERSION="$2"; shift ;;
      -dl|--deploy_libs) OUTPUT_OPTIONS="" DEPLOY_LIBS=$((DEPLOY_LIBS + 1)) ;;
      -h|--help) print_usage; exit 0 ;;
      -v|--verbose) VERBOSE=$(($VERBOSE + 1)) ;;
      *) usage_error "invalid option '$1'";;
    esac
    shift
  done

  # On Jenkins, automatically enable verbose logging, since it's harder to
  # diagnose in that non-interactive environment.
  is_jenkins_build && [ $VERBOSE -eq 0 ] && VERBOSE=1

  is_trace_enabled && set -x

  GENERIC_ARGS=()
  if [ "x$BUILDX_ARGS_IGNORE" = "x1" ]; then
    if [ -n "$BUILDX_ARGS" ]; then
      log_info "BUILDX_ARGS_IGNORE is set: ignoring BUILDX_ARGS: $BUILDX_ARGS"
      unset BUILDX_ARGS
    fi
  fi
  [ -n "$BUILDX_ARGS" ] && GENERIC_ARGS=("--build-arg" "${BUILDX_ARGS}")
}

log_config() {
  log_debug "output type: $OUTPUT_OPTIONS"
  log_debug "test output type: $TEST_OUTPUT_OPTIONS"
  log_debug "generic_args: $GENERIC_ARGS"
  [ -n "$BUILD_VERSION" ] && log_debug "building version: $BUILD_VERSION"
  [ -n "$BUILDX_NAME" ] && log_debug "buildx_name: $BUILDX_NAME"
  [ -n "$BUILDX_ARGS" ] && log_debug "buildx_args: $BUILDX_ARGS"
  [ -n "$CACHE_COUNTER" ] && log_debug "cache_counter: $CACHE_COUNTER"
  [ -n "$BUILD_CONFIG" ] && log_debug "build_config: $BUILD_CONFIG"
  [ -n "$DEPLOY_LIBS" ] && log_debug "deploy_libs: $DEPLOY_LIBS"
}

setup_builder() {
  if [ -z "${BUILDX_NAME}" ]; then
    BUILDX_NAME=my-reminders-builder
  fi
  if ! docker buildx ls | grep -qE -e "^${BUILDX_NAME}\s"; then
    log_info "creating buildx builder ${BUILDX_NAME}"
    docker buildx create --name "${BUILDX_NAME}" --driver docker-container || die "buildx create"
  fi

  if is_verbose_enabled; then
    log_debug "buildx builder information"
    docker buildx inspect --bootstrap "$BUILDX_NAME" || log_debug "docker buildx inspect failed"
    if command -v uname >/dev/null 2>&1; then
        log_debug "system information"
        uname -a || log_debug "could not execute uname"
    fi
    if command -v lsb_release >/dev/null 2>&1; then
        log_debug "OS information"
        lsb_release -a || log_debug "could not execute lsb_release"
    fi
  fi
}

do_buildx_build() {
  local deployable="$1"
  local deployable_lower
  deployable_lower=$(printf '%s' "$deployable" | awk '{print tolower($0)}')
  local target="$2"
  local output_options="${3:-$OUTPUT_OPTIONS}"
  local secret_args=()
    [ -f "$BUILD_CONFIG" ] && secret_args=(--secret "id=build_config,src=${BUILD_CONFIG}")
  log_info "===== Build $deployable: $target ====="
  run_verbose docker buildx build \
    --builder "${BUILDX_NAME}" \
    --tag "${DOCKER_REGISTRY}/${deployable_lower}:${BUILD_VERSION}" \
    --target="${target}" \
    --pull \
    "${secret_args[@]}" \
    --build-arg "BUILDER_VERSION=${RUST_BUILDER_VERSION}" \
    --build-arg "DOCKER_VERSION=${RUST_DOCKER_VERSION}" \
    --build-arg "DOCKER_REGISTRY=${DOCKER_REGISTRY}" \
    --build-arg "BUILD_REGISTRY=${BUILD_REGISTRY}" \
    --build-arg "APP=${deployable}" \
    --build-arg "CACHE_COUNTER=${CACHE_COUNTER}" \
    ${output_options} \
    "${GENERIC_ARGS[@]}" \
    . || die "do_buildx_build=> error...exiting!"
}

do_buildx_build_dotnet() {
  local deployable="$1"
  local deployable_lower
  deployable_lower=$(printf '%s' "$deployable" | awk '{print tolower($0)}')
  local target="$2"
  local secret_args=()
    [ -f "$DOTNET_BUILD_CONFIG" ] && secret_args=(--secret "id=build_config,src=${DOTNET_BUILD_CONFIG}")
  log_info "===== Build dotnet $deployable: $target ====="
  run_verbose docker buildx build \
    --file ./Dockerfile_dotnet \
    --builder "${BUILDX_NAME}" \
    --tag "${DOCKER_REGISTRY}/${deployable_lower}:${BUILD_VERSION}" \
    --target="${target}" \
    --pull \
    "${secret_args[@]}" \
    --build-arg "BUILDER_VERSION=${DOTNET_BUILDER_VERSION}" \
    --build-arg "DOCKER_VERSION=${DOTNET_DOCKER_VERSION}" \
    --build-arg "DOCKER_REGISTRY=${DOCKER_REGISTRY}" \
    --build-arg "BUILD_REGISTRY=${BUILD_REGISTRY}" \
    --build-arg "APP=${deployable}" \
    --build-arg "CACHE_COUNTER=${CACHE_COUNTER}" \
    --build-arg "ROOT_PROJECT_FILE=${deployable}/${deployable}.csproj" \
    --build-arg "TEST_PROJECT_FILE=${deployable}.Tests/${deployable}.Tests.csproj" \
    ${OUTPUT_OPTIONS} \
    "${GENERIC_ARGS[@]}" \
    . || die "do_buildx_build=> error...exiting!"
}

run_verbose() {
  local status
  # Save the original shell options
  local oldopts
  oldopts="$(set +o)"
  # Make sure we won't get exited manually, since we do explicit checks.
  set +e
  # Enable the -x option to print the command executed
  is_verbose_enabled && set -x

  # Run the actual command.
  "$@"
  # Capture the return status of the command, which we'll pass on.
  # Restore original shell options, so that if -x was already enabled, it
  # remains enabled.
  # The brace-enclosed trick allows us to avoid the restore-options command
  # from being traced if -x was not already enabled.
  # Source: https://stackoverflow.com/a/19226038/994153
  { status=$?; eval "$oldopts"; } 2>/dev/null

  [ $status -ne 0 ] && ! is_verbose_enabled && log_info "failed command line: $*"

  return $status
}

die() {
  echo "ERROR: $1" >&2
  exit 1
}

is_jenkins_build() {
  [ -n "$BUILD_NUMBER" ]
}

log_info() {
    echo "INFO: $1"
}

log_debug() {
  is_verbose_enabled && echo "DEBUG: $1"
}

is_verbose_enabled() {
  [ $VERBOSE -ge 1 ]
}

is_trace_enabled() {
  [ $VERBOSE -ge 2 ]
}

is_deploy_libs() {
  [ $DEPLOY_LIBS -ge 1 ]
}

print_usage() {
  echo "build.sh arguments:"
  echo "  -l --load: default output to local docker image storage"
  echo "  -p --push: output to repository for platform: ${PLATFORMS} (test image: ${TEST_PLATFORMS:-$PLATFORMS})"
  echo "  -n --buildx_name: buildx builder name"
  echo "  -a --buildx_args: buildx optional arguments"
  echo "  -c --cache_counter: incrementing value on each invocation to invalidate docker build cache"
  echo "  -bc --build_config: path to build system config: i.e. ~/.cargo/config.toml (default)"
  echo "  -bv --build_version: version/tag for images"
  echo "  -h --help: help"
  echo "  -v --verbose: enable verbose logging (multiple times for more detail)"
  echo "  -dl --deploy_libs: mvn deploy libs to nexus"
}

usage_error() {
  print_usage
  die "$1"
}

do_sha1sum() {
  if command -v sha1sum >/dev/null 2>&1; then
    # GNU/Linux coreutils provides sha1sum
    sha1sum "$@"
  elif command -v shasum >/dev/null 2>&1; then
    # Perl provides shasum (shipped with macOS)
    shasum -a 1 "$@"
  else
    log_warn "no SHA-1 tool found, unable to compute hash"
  fi
}

# We do error checks explicitly. The -e flag makes it tricky to work with
# functions that use a status code, so disable it (in case someone invokes the
# script with 'sh -e ...'
set +e

main "$@"
