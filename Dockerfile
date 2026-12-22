# syntax=docker/dockerfile:experimental
ARG BUILD_REGISTRY
ARG DOCKER_REGISTRY
ARG BUILDER_VERSION
ARG DOCKER_VERSION
ARG APP
ARG APPLICATION_USER=app_user

# Runs natively and cross-compiles for TARGETPLATFORM with cargo-zigbuild
FROM --platform=${BUILDPLATFORM} ${BUILD_REGISTRY}/cargo-multiarch-builder:${BUILDER_VERSION} AS builder

FROM ${BUILD_REGISTRY}/docker-image:${DOCKER_VERSION} AS app
ARG APP
ARG APPLICATION_USER
COPY --from=builder --chown=$APPLICATION_USER:$APPLICATION_USER /opt/app/out/${APP} /app/
ENV APP=${APP}
CMD ["sh", "-c", "exec /app/${APP}"]

FROM ${BUILD_REGISTRY}/docker-image:${DOCKER_VERSION} AS test
ARG APP
ARG APPLICATION_USER
COPY --from=builder --chown=$APPLICATION_USER:$APPLICATION_USER /opt/app/out/${APP} /app/
ENV APP=${APP}
CMD ["sh", "-c", "exec /app/${APP}"]
