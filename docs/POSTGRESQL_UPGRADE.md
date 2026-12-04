# Upgrade the bundled PostgreSQL database

The standard Compose files use PostgreSQL 17.12. A 17.x patch update reuses
the existing `postgres-data` volume and needs no data conversion. Back up
the database, pull and recreate `postgres-service` with your existing
Compose files during a maintenance window, and verify the IdP can sign in
and write to the database after PostgreSQL is ready.

To move from 17.x to 19.0, restore a logical backup into a new volume.
PostgreSQL 19 cannot open PostgreSQL 17 data files. The
[`docker-compose.postgres19.yml`](../deployment/docker-compose.postgres19.yml)
override mounts `postgres19-data` at `/var/lib/postgresql` and leaves the
old volume available for rollback. The database service name, connection
string and `.env` stay the same. The engine change requires no new EF
migration. Perform any application schema upgrade separately.

## 1. Prepare the maintenance window

- Use Bash and Docker Compose 2.24.4 or newer. Follow this procedure for the
  bundled database with one HybridIdP database and the original
  `POSTGRES_USER` that owns it. For an external database, follow its
  operator's upgrade procedure.
- Read the [PostgreSQL 18 release notes](https://www.postgresql.org/docs/18/release-18.html)
  and [PostgreSQL 19 release notes](https://www.postgresql.org/docs/19/release-19.html).
  If the cluster has extra databases, custom roles, tablespaces, extensions
  or database settings, plan their migration separately and rehearse it.
  A single database dump does not include cluster-wide roles or tablespaces.
- Keep the current IdP image, Compose files, `.env`, keys, certificates and
  original volume. Rehearse the restore with a copy, size both the new volume
  and backup storage, and set aside operator-only storage outside Git.
- Keep ingress closed and stop every IdP replica and any other database
  writer before the final dump. Leave the old PostgreSQL running for the dump.
  Keep ingress closed until the restored database and IdP are verified.

Run the following blocks in the same Bash session from `deployment/`.
The example uses the Nginx Compose mode and a prebuilt IdP image. Set the
exact Compose project name and image already in use. Include any existing
site override in `compose17`; the PostgreSQL 19 override goes last.

```bash
set -euo pipefail
project='deployment'
mode='docker-compose.nginx.yml'
export IDP_IMAGE='ghcr.io/<owner>/hybrididp-idp-service@sha256:<approved-digest>'

compose17=(docker compose -p "$project" --env-file .env -f "$mode" -f docker-compose.ghcr-image.yml)
# If one is in use, append its actual path here.
# compose17+=(-f docker-compose.override.yml)
compose19=("${compose17[@]}" -f docker-compose.postgres19.yml)

"${compose17[@]}" ps postgres-service idp-service
"${compose19[@]}" config --quiet
"${compose17[@]}" pull postgres-service
"${compose19[@]}" pull postgres-service
docker image inspect "$IDP_IMAGE" >/dev/null

backup_root="$HOME/hybrididp-private-backups"
umask 077
mkdir -p -- "$backup_root"
backup_dir=$(mktemp -d "$backup_root/pg17-to-19.XXXXXXXX")
"${compose17[@]}" stop idp-service
```

## 2. Dump PostgreSQL 17 and restore to PostgreSQL 19

Use the PostgreSQL 19 client to dump the old server while it still owns the
`postgres-service` address.

```bash
source_version=$("${compose17[@]}" exec -T postgres-service sh -ec '
  psql -XAt -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "SHOW server_version_num"
')
[[ "$source_version" =~ ^170[0-9]{3}$ ]]

"${compose19[@]}" run --rm --no-deps -T --entrypoint sh postgres-service -ec '
  PGPASSWORD="$POSTGRES_PASSWORD" exec pg_dump --no-password -h postgres-service \
    -U "$POSTGRES_USER" -d "$POSTGRES_DB" --format=custom
' > "$backup_dir/hybrididp.dump"
test -s "$backup_dir/hybrididp.dump"

check_sql='SELECT count(*) FROM "AspNetUsers";
SELECT count(*) FROM "Persons";
SELECT count(*) FROM "OpenIddictApplications";
SELECT count(*) FROM "AuditEvents";
SELECT count(*) FROM "__EFMigrationsHistory";'
"${compose17[@]}" exec -T postgres-service sh -ec '
  exec psql -XAt -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "$1"
' sh "$check_sql" > "$backup_dir/before.txt"

"${compose17[@]}" stop postgres-service
"${compose19[@]}" up -d --no-deps postgres-service
```

Wait for PostgreSQL 19 to finish initialization and accept TCP connections.
The following block checks the engine version, that its data directory is
under the new volume, and that the target `public` schema is empty before
restoring data. If it encounters existing tables from an earlier attempt,
inspect the volume before retrying.

```bash
target_state=$("${compose19[@]}" exec -T postgres-service sh -ec '
  PGPASSWORD="$POSTGRES_PASSWORD" exec psql -XAt -v ON_ERROR_STOP=1 -h 127.0.0.1 \
    -U "$POSTGRES_USER" -d "$POSTGRES_DB" \
    -c "SHOW server_version_num" \
    -c "SHOW data_directory" \
    -c "SELECT count(*) FROM information_schema.tables WHERE table_schema = '\''public'\''"
')
[[ "$target_state" == $'190000\n/var/lib/postgresql/19/docker\n0' ]]

"${compose19[@]}" exec -T postgres-service sh -ec '
  exec pg_restore --single-transaction -U "$POSTGRES_USER" -d "$POSTGRES_DB"
' < "$backup_dir/hybrididp.dump"

"${compose19[@]}" exec -T postgres-service sh -ec '
  exec psql -XAt -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "$1"
' sh "$check_sql" > "$backup_dir/after.txt"
diff -u "$backup_dir/before.txt" "$backup_dir/after.txt"

"${compose19[@]}" exec -T postgres-service sh -ec '
  exec vacuumdb --analyze-in-stages -U "$POSTGRES_USER" -d "$POSTGRES_DB"
'
"${compose19[@]}" up -d --no-deps --no-build idp-service
```

If using the bundled Nginx mode, restart its `nginx-service` after the IdP
starts so it resolves the current upstream address. For split-host local
Nginx, restart `nginx-gateway` instead. Run the restart with the same
Compose files before checking the public endpoint.

Verify IdP readiness, OIDC discovery, sign-in with an existing account, and
a data write such as the new sign-in audit entry. Open ingress after those
checks pass. Keep the backup and the PostgreSQL 17 volume through the rollback
window.

## 3. Keep the override on future deploys

Always use the same PostgreSQL 19 override with this Compose project. If
using `deploy-idp.sh` or `migrate-db.sh`, pass
`--override docker-compose.postgres19.yml`. If the deployment already uses
a site override, combine the PostgreSQL service and volume entries into it
and pass that single file. Omitting the override can restart PostgreSQL 17
on its old volume and direct IdP writes there.

## Rollback before reopening ingress

Open a fresh Bash shell in `deployment/` and set the same project, mode,
IdP image and any original site override as in step 1. The commands use the
locally cached images checked in step 1 and retain both volumes. Stop the
IdP and PostgreSQL 19, then start PostgreSQL 17. After PostgreSQL 17 is ready,
start the IdP with the original image.

```bash
set -euo pipefail
project='deployment'
mode='docker-compose.nginx.yml'
export IDP_IMAGE='ghcr.io/<owner>/hybrididp-idp-service@sha256:<approved-digest>'

compose17=(docker compose -p "$project" --env-file .env -f "$mode" -f docker-compose.ghcr-image.yml)
# If one is in use, append its original path here.
# compose17+=(-f docker-compose.override.yml)
compose19=("${compose17[@]}" -f docker-compose.postgres19.yml)

"${compose19[@]}" stop idp-service postgres-service
"${compose17[@]}" up -d --no-deps --pull never postgres-service
# Wait for PostgreSQL 17 readiness.
"${compose17[@]}" up -d --no-deps --no-build --pull never idp-service
```

After the IdP starts, run `"${compose17[@]}" restart nginx-service` in
Nginx mode or `"${compose17[@]}" restart nginx-gateway` in split-host
local Nginx mode. Verify readiness and sign-in before reopening ingress.

Once normal writes have resumed on PostgreSQL 19, the PostgreSQL 17 volume
is an older snapshot. Switching back requires a recovery plan that accounts
for those new writes. Avoid `docker compose down -v` throughout.
