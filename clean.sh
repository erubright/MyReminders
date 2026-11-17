#!/bin/sh
set +e   # We do explicit error checks

main() {
    cd "$(dirname "$0")" || die "can't cd to dir of $0"
    load_env
    docker rmi "${DOCKER_REGISTRY}/myremindersdb:local"
    docker rmi "${DOCKER_REGISTRY}/myremindersapp:local"
    docker rmi "${DOCKER_REGISTRY}/remind:local"
    docker rmi "${DOCKER_REGISTRY}/myreminders-e2e:local"
    rm -f ./logs/*
}

load_env() {
  . ./.env || die "sourcing env failed"
}

main "$@"

