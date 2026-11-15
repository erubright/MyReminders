# syntax=docker/dockerfile:experimental
ARG BUILD_REGISTRY
ARG DOCKER_REGISTRY
ARG BUILDER_VERSION
ARG DOCKER_VERSION
ARG APP
ARG APPLICATION_USER=app_user

FROM --platform=${BUILDPLATFORM} ${BUILD_REGISTRY}/cargo-builder:${BUILDER_VERSION} AS builder

FROM ${BUILD_REGISTRY}/docker-image:${DOCKER_VERSION} AS app
ARG APP
ARG APPLICATION_USER
COPY --from=builder --chown=$APPLICATION_USER:$APPLICATION_USER /opt/app/out/ /app/
ENV APP=${APP}
CMD ["sh", "-c", "exec /app/${APP}"]

FROM ${BUILD_REGISTRY}/docker-image:${DOCKER_VERSION} AS test
ARG APP
ARG APPLICATION_USER
COPY --from=builder --chown=$APPLICATION_USER:$APPLICATION_USER /opt/app/${APP}/target/*.jar /app/app.jar
ENV JAVA_OPTS=""
CMD ["sh", "-c", "exec java $JAVA_OPTS -jar /app/app.jar"]
