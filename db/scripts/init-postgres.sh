#!/bin/bash
set -e

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" <<-EOSQL
  CREATE DATABASE my_reminders;
  CREATE USER remadmin WITH ENCRYPTED PASSWORD 'remadmin';
  GRANT ALL PRIVILEGES ON DATABASE my_reminders TO remadmin;
  \c my_reminders postgres
  GRANT ALL ON SCHEMA public TO remadmin;
EOSQL
