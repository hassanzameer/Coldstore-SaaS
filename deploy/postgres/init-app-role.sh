#!/bin/sh
# Runs once, when the database volume is first created. The API connects as this restricted role so
# PostgreSQL row-level security keeps each cold store's data separate. The password comes from .env.
set -eu
psql -v ON_ERROR_STOP=1 -v app_password="$APP_DB_PASSWORD" --username postgres <<'SQL'
CREATE ROLE coldstore_app LOGIN NOSUPERUSER NOBYPASSRLS PASSWORD :'app_password';
CREATE DATABASE coldstore OWNER coldstore_app;
SQL
