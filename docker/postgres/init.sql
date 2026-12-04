-- Runs once when the Postgres volume is first created.
-- The API connects as a normal (non-superuser) role so row-level security is enforced.
CREATE ROLE coldstore_app LOGIN PASSWORD 'coldstore_app' NOSUPERUSER NOBYPASSRLS;
CREATE DATABASE coldstore OWNER coldstore_app;
