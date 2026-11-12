# syntax=docker/dockerfile:experimental
ARG BUILD_REGISTRY
ARG DOCKER_REGISTRY
ARG BUILDER_VERSION
ARG DOCKER_VERSION
ARG APP
ARG APPLICATION_USER=app_user

FROM --platform=${BUILDPLATFORM} ${BUILD_REGISTRY}/maven-builder:${BUILDER_VERSION} AS builder

FROM ${BUILD_REGISTRY}/docker-image:${DOCKER_VERSION} AS app
ARG APP
ARG APPLICATION_USER
COPY --from=builder --chown=$APPLICATION_USER:$APPLICATION_USER /opt/app/${APP}/target/*.jar /app/app.jar
#COPY --from=builder --chown=$APPLICATION_USER:$APPLICATION_USER /opt/app/target/classes/application.properties /app/application.properties
ENV JAVA_OPTS=""
CMD ["sh", "-c", "exec java $JAVA_OPTS -jar /app/app.jar"]

FROM ${BUILD_REGISTRY}/docker-image:${DOCKER_VERSION} AS test
ARG APP
ARG APPLICATION_USER
COPY --from=builder --chown=$APPLICATION_USER:$APPLICATION_USER /opt/app/${APP}/target/*.jar /app/app.jar
ENV JAVA_OPTS=""
CMD ["sh", "-c", "exec java $JAVA_OPTS -jar /app/app.jar"]
