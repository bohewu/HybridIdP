# Release readiness and upgrade notes

Image publication and production deployment are separate operations. Older
upgrade requirements below remain applicable to cumulative upgrades.

## 1.10.2 release readiness

The baseline is published [1.10.1](https://github.com/bohewu/HybridIdP/releases/tag/v1.10.1).
See the [1.10.2 changelog](CHANGELOG.md#1102) for the platform and security updates.

- The SQL Server and PostgreSQL EF migration files are unchanged from 1.10.1.
  Check applied migration IDs before upgrading. Keep the existing database,
  environment values, certificates, Redis settings and Data Protection keys.
- The standard Compose files pin PostgreSQL 17.12. To opt into PostgreSQL 19,
  follow the [major-version upgrade procedure](POSTGRESQL_UPGRADE.md), with a
  separate data volume and a verified backup.
- The three repository Nginx templates pin 1.31.10-alpine. Deployments with an
  independently managed reverse proxy follow that proxy's upgrade procedure.
- Use the approved application's immutable image digest and the
  [existing Compose procedure](DEPLOYMENT_GUIDE.md). Verify OIDC discovery and
  sign-in through the existing proxy after deployment.

## 1.10.1 release readiness

The baseline is published [1.10.0](https://github.com/bohewu/HybridIdP/releases/tag/v1.10.0).
See the [changelog](CHANGELOG.md#1101---2026-11-20) for the security updates and
compatibility fixes included since that release.

Both EF migration assemblies are unchanged from 1.10.0. Check the actual
database's applied migration IDs before upgrading. An up-to-date installation
can keep its existing schema, environment settings, Redis namespace,
certificates and Data Protection keys. Existing clients keep their inherited
protocol defaults unless an administrator explicitly sets a policy.

The three repository Nginx deployment templates pin the official 1.31.9-alpine
image by its multi-platform digest. Follow the
[Nginx-only upgrade commands](DEPLOYMENT_GUIDE.md#nginx-only-image-upgrade)
if the deployment uses one of those modes. For an independently managed
reverse proxy, follow that proxy's upgrade procedure.

Use the published application image digest with the
[existing Compose deployment procedure](DEPLOYMENT_GUIDE.md). Verify OIDC
discovery and sign-in through the existing proxy after deployment.

## 1.10.0 release readiness

The baseline is published [v1.9.0](https://github.com/bohewu/HybridIdP/releases/tag/v1.9.0).
See the [1.10.0 changelog](CHANGELOG.md#1100---2026-10-23) for the cumulative
neutral-query, source-administration, directory-sync and deployment fixes.
Publication and production deployment are separate operations.

### Migration and environment update

There is **no new EF migration from 1.9.0 or 1.8.0**, for either database
provider. Check the actual applied migration IDs; an already-current database
needs no schema update for this release. Earlier installations retain the
[historical migration requirements](#database-and-existing-deployment).
SQL Server 2019 remains supported. Profile repair and account renaming are
separate operator actions; this release does not perform either automatically.

Preserve the original private `.env`, credentials, endpoints and exact source
namespaces, database/Redis configuration, signing/encryption certificates and
Data Protection keys. Do not rerun setup or replace the environment with an
example. **Existing 1.9.0 deployments require no new environment key.** Keep
`DatabaseMigration__ApplyOnStartup=false` for normal production startup.

Optional activation is separate from upgrading:

1. For neutral queries, agree the contract and allowed attribute sets with the
   producer, then configure the selected capability's enabled/trusted
   `QuerySources` ceiling privately. Follow the
   [copyable neutral-query configuration](DEPLOYMENT_GUIDE.md#deployment-ceilings-and-a-copyable-example).
   Existing legacy selections remain valid. Do not switch endpoints or modes
   automatically, and do not treat query results as login/linking authority.
2. For direct AD/LDAP manual sync, configure the independently default-off
   `DirectoryNativeProfile` source, protected transport and least-privilege
   read-only credentials using the [directory source instructions](DEPLOYMENT_GUIDE.md#direct-ad-source-for-manual-profile-synchronization).
   This does not enable AD authentication or schedule next-login AD sync.
3. Recreate the application container to load changed environment values.
   Open **Data sources and sync > Sources and queries** to select approved
   query inputs, then **Field mappings** for output targets/properties.
   **Manual sync** requires account selection, read-only preview and explicit
   apply. Reapprove inputs and obtain a fresh preview after applicable changes.

AuthProxy is an optional producer; its version, source-read approvals and
private service key are independently managed. See the
[integration recipe](integrations/authproxy.md), including the separate receipt
schema prerequisite only for v2 Password Sync writes. Read-only capabilities
do not require a producer receipt database. No producer-specific deployment
namespace or credentials belong in public configuration examples.

### Image and proxy upgrade

Use the approved immutable 1.10.0 image digest and the deployment's existing
Compose mode. Retain a restorable backup, previous image and original
configuration. If no schema changes are pending, omit schema migration:

```bash
cd deployment
release_image='ghcr.io/<owner>/hybrididp-idp-service@sha256:<approved-64-hex-digest>'
compose_file='<existing-mode-compose-file>'
# Only when reviewed migrations are pending:
bash ./migrate-db.sh --confirm-backup --source ghcr --image "$release_image" \
  --compose "$compose_file" --env-file .env
# Deploy only after confirming the database is current:
bash ./deploy-idp.sh --source ghcr --image "$release_image" \
  --compose "$compose_file" --env-file .env
```

The three repository Nginx templates pinned 1.31.8-alpine for 1.10.0. Application image
replacement alone does not recreate Nginx: follow the
[Nginx-only upgrade commands](DEPLOYMENT_GUIDE.md#nginx-only-image-upgrade)
for the existing mode, preserving certificates and the public origin.

Nodes sharing session state must retain the same DB, Redis namespace, usable
filesystem keys, application name and certificates. The
[experimental deployment observations](DEPLOYMENT_GUIDE.md#multi-instance-observations-experimental)
describe the bounded load-balanced and active/standby checks. They do not
qualify real VIP migration, physical-host failure, full HA or a latency SLA.

### Publication verification

Before publication, build the candidate image locally and exercise an isolated
deployment with a compatible producer. Bind results to the tested source and
image IDs, and distinguish synthetic source data from live institutional data.
Verify readiness/discovery, existing and new login behavior, configured query
and manual-sync paths, Claims Preview and MFA. Keep all test credentials, source
connections, recordings and operational repair scripts outside Git.

The release workflow builds Linux amd64 and requires its source commit to equal
current `origin/main`. After publication verify the tag, OCI version/revision
labels and registry digest on that exact release source. A locally built image
and the registry build have separate digests; do not claim byte equality without
checking it. Publication does not modify a production deployment.

## 1.9.0 release readiness

The baseline is published [v1.8.0](https://github.com/bohewu/HybridIdP/releases/tag/v1.8.0)
at `9256f698`; retain that existing tag and release. The product changes in
[PR #29](https://github.com/bohewu/HybridIdP/pull/29) are merged at
`2721ed97e9f6c1a50d58911389eda86e121c7ffc`. The
[1.9.0 changelog](CHANGELOG.md#190---2026-10-21) describes the next minor release.
Production is untouched by this preparation.

### Database and existing deployment

There is **no new EF migration from 1.8.0**; both migration assemblies are
unchanged. An installation with the complete 1.8.0 schema (47 migrations for the
SQL Server target) can skip schema migration after checking its actual applied
IDs. A 1.7.1 database must apply these existing pending migrations for its own
provider before starting 1.9.0:

| Change | SQL Server | PostgreSQL |
| --- | --- | --- |
| Native authority | `20261020030913_AddNativeFieldAuthority` | `20261020030931_AddNativeFieldAuthority` |
| Optional FirstName fallback | `20261020091155_AddFirstNameDisplayNameFallback` | `20261020091320_AddFirstNameDisplayNameFallback` |

Use only the selected provider's migrations. Older installations may have other
pending migrations. Retain SQL Server 2019 compatibility and its approved
connection settings; no SQL Server 2022-only SQL is required. Schema changes do
not backfill historical names or bindings, rename accounts or confirm Email.
See the [historical 1.8.0 instructions](#historical-180-upgrade-instructions)
for the staged-schema evidence and development-machine helper procedure.

Preserve the original private `.env`, secrets, provider endpoints and exact
namespaces, database connections, signing/encryption certificates and Data
Protection keys. Preserve local Email trust decisions. Do not rerun setup or
replace an existing environment with the example. Existing Proof/native-field
defaults and normal-login Provider Profile snapshot behavior remain in force.

### Optional manual synchronization and UI settings

Manual sync uses the independent, default-off
[Provider Native Profile 1.0 contract](PROVIDER_NATIVE_PROFILE_CONTRACT.md).
The producer API must implement that compatible contract; a Proof or extra-property
Profile endpoint alone is insufficient. Its transport settings are independent,
but its exact namespace must match the available enabled/trusted/unpaused Proof
native source and an existing account binding. Configure privately only when
activation is intended; these are inert defaults:

```dotenv
ProviderNativeProfile__Enabled=false
ProviderNativeProfile__TrustedProviderNamespace=
ProviderNativeProfile__Endpoint=
ProviderNativeProfile__SharedSecret=
ProviderNativeProfile__Timeout=00:00:05
ProviderNativeProfile__AllowPrivateNetworkHttp=false
# Optional independent local Email confirmation trust, illustrative only:
# ProviderNativeProfile__TrustedEmailProviderNamespaces__0=example.provider
```

A generic endpoint example is `https://provider.example.test/api/profile/native`.
Select the deployment's exact namespace, endpoint and service secret explicitly.
Email confirmation still requires fresh source evidence and independent exact
local namespace trust; saving an address does not confirm it, enroll MFA or
authorize recovery. The Proof Email trust list remains separate.

Open **Settings > Profile sync output fields > Manage field mappings** to
edit native-field source/property mappings and the exact-source new-account
username choice. **Save for next login** saves configuration only. **Save and
sync now** saves that configuration, then opens explicit account selection,
read-only preview and explicit apply. Manual apply remains fill-only and rejects
stale previews; it preserves nonempty values, manually fixed blanks and ownership.
It does not sync all accounts automatically.

**New-account username** selects canonical **Source account** (default) or fresh
assured **Source Email** in the UI, without an extra environment flag. Invalid
or occupied names deny new-account creation. Existing usernames, User/Person
IDs and bindings are preserved; neither this choice nor manual sync performs
automatic renames or grants Email confirmation.

### Commands after image approval

These are instructions only and have not been executed against production.
After publication and verification, substitute the approved 1.9.0 image digest
and the deployment's existing Compose mode. Keep
`DatabaseMigration__ApplyOnStartup=false`. Verify a restorable database backup
and retain the previous image/configuration before any host change.

```bash
cd deployment
release_image='ghcr.io/<owner>/hybrididp-idp-service@sha256:<approved-64-hex-digest>'
compose_file='<existing-mode-compose-file>'
# Only if reviewed migrations are pending (for example, from 1.7.1):
bash ./migrate-db.sh --confirm-backup --source ghcr --image "$release_image" \
  --compose "$compose_file" --env-file .env
# After confirming schema is current, deploy the same approved image:
bash ./deploy-idp.sh --source ghcr --image "$release_image" \
  --compose "$compose_file" --env-file .env
```

For an already current 1.8.0 database, omit the migration command. For 1.7.1,
stop after any migration failure and confirm the selected provider's IDs before
deploying. The helpers require no logic change. Recreate the application container
when changing environment settings, retain rollback material and do not use EF
Down automatically. See the [deployment command reference](DEPLOYMENT_GUIDE.md#operator-controlled-schema-migration).

### Publication and verification status

The source-only CodeQL/security checks reported for exact product revision
`2721ed97e9f6c1a50d58911389eda86e121c7ffc` passed. They do not qualify a later
metadata commit, release image or deployed runtime. The final release commit's
checks, 1.9.0 tag/release publication, image build, OCI version/revision labels,
registry digest and image/runtime verification remain pending at preparation.
The current image workflow requires the release commit to equal current
`origin/main` and builds Linux amd64; complete those checks on the final release
source before accepting the published image. Then verify readiness/discovery,
normal login/MFA/client flows, preserved snapshot behavior, and any explicitly
enabled manual-sync preview/apply against the approved deployment. Source tests
and fixture evidence do not establish connected producer or production acceptance.

## Historical 1.8.0 upgrade instructions

Version 1.8.0 was published on 2026-10-20 at `9256f698`. It added native-field
governance, administrative controls and two schema migrations per provider.
They are more than a patch, while existing identity IDs, provider bindings and
protocol contracts remain.
The [1.8.0 changelog](CHANGELOG.md#180---2026-10-20) records that release.
The following preserves its upgrade instructions and historical evidence limits;
current release preparation is described in the 1.9.0 section above.

The product changes since v1.7.1 were merged through
[PR #27](https://github.com/bohewu/HybridIdP/pull/27) into main commit
`7fab2705ee96508a7f5b297a109d79c87ae2f30e`. The upgrade steps below remain
operator instructions, not evidence of a production deployment.

### Schema changes from 1.7.1

For a database already at the 1.7.1 schema target, these are the two new
migrations for its selected provider, applied in order:

| Change | SQL Server | PostgreSQL |
| --- | --- | --- |
| Native field policy state and source settings | `20261020030913_AddNativeFieldAuthority` | `20261020030931_AddNativeFieldAuthority` |
| Optional source-bound FirstName strategy | `20261020091155_AddFirstNameDisplayNameFallback` | `20261020091320_AddFirstNameDisplayNameFallback` |

The first adds nullable NativeFieldStateJson to AspNetUsers and Persons, and the
NativeFieldSourcePolicies table. The second adds a default-false strategy flag
and nullable exact source namespace to that table. Neither migration updates
historical profile values or identity links. Apply the pending migrations for
one provider, not both sets; an older database can have additional pending
migrations that also require review. SQL Server deployments retain their
SqlServer provider and existing SQL Server 2019 connection configuration.

Both migrations are required before the new application starts even when the
optional strategy stays off. With startup migration disabled, pending schema
changes prevent readiness. Operator data repair or account-name alignment is
separate from schema migration and is not an upgrade prerequisite.

### Staged schema upgrade with 1.7.1 still running

An isolated SQL Server 2019 check used the published 1.7.1 image (OCI revision
`f203204b69e0133f089d8d6cde084036653d6e5b`) with synthetic accounts and a local
Proof/Profile HTTP fixture. Its existing schema had 45 migrations. Applying the
two migrations above from product source `81df6d5a` brought it to 47 while the
same 1.7.1 container remained running without a restart.

- Existing User/Person profile and credential hashes, role assignments and
  provider bindings were identical immediately before and after schema migration.
- All 224 authenticated user-list requests spanning migration returned HTTP 200.
- Existing and new Proof accounts and the local administrator could sign in.
  Email confirmation, Person identifiers and normal login-driven Profile
  snapshot refresh persisted correctly; a wrong password remained denied.
- Old-version person create/read/update/delete and account read/update passed.
  Restarting that same old image also passed readiness, discovery, existing-cookie
  use and a fresh Proof login against the upgraded schema.

This supports a schema-first rollout from the tested 1.7.1 build. It does not
establish compatibility with every 1.7.x build or guarantee uninterrupted traffic:
SQL Server DDL takes schema-modification locks, which can wait for transactions
and block queries. Back up first and use a low-traffic maintenance window; see
[SQL Server schema locks](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide#schema-locks).
The check did not use production data, a real upstream account, direct AD/LDAP,
connected PostgreSQL, high load, or a mixed-version MFA/token-exchange matrix.
The new source-policy controls take effect only after upgrading the application.

### Schema-only execution from a development machine

A development machine with .NET 10 SDK and database network access can run the
pending migrations before an image is published. Use the reviewed checkout that
contains both migrations, confirm the target database/provider and a restorable
backup, and run from the repository root in a dedicated PowerShell session.
Do not use a checkout or image still at the v1.7.1 migration target.

`update-db.ps1` builds before invoking --migrate-only. A running local development
server can lock the default build output. The following uses a fresh temporary
output directory instead; the existing helper was checked successfully with this
setting against the isolated database, without closing the other development
server. The connection string is entered interactively and is not written to
an environment file or passed on the dotnet command line.

```powershell
$previousOutput = [Environment]::GetEnvironmentVariable('BaseOutputPath', 'Process')
$secret = Read-Host 'Target database connection string' -AsSecureString
$connection = [System.Net.NetworkCredential]::new('', $secret).Password
$env:BaseOutputPath = (Join-Path $env:TEMP ('HybridIdP-migrate-' + [guid]::NewGuid().ToString('N'))) + '/'
try {
    .\deployment\update-db.ps1 -Provider SqlServer -ConnectionString $connection
} finally {
    if ($null -eq $previousOutput) {
        [Environment]::SetEnvironmentVariable('BaseOutputPath', [NullString]::Value, 'Process')
    } else {
        [Environment]::SetEnvironmentVariable('BaseOutputPath', $previousOutput, 'Process')
    }
    Remove-Variable connection, secret
}
```

For SQL Server, supply that target's full SQL Server connection string. Retain
its approved authentication and TLS settings. Do not substitute a PostgreSQL
connection or copy a development connection into production configuration.
Successful completion applies schema only: it does not seed, start HTTP, perform
provider authentication or credential migration, or restart the live application.
Stop on an error; do not deploy merely because a migration command was attempted.
Confirm both SQL Server migration IDs above in dbo.__EFMigrationsHistory, then
check the still-running old application's login and basic reads. Its live .env
and image selection can remain unchanged until the application upgrade.

### Existing environment update

Retain the original private .env, provider endpoints, secrets, exact namespaces,
Email trust settings, database connections, certificates and Data Protection
keys. Do not rerun the setup wizard or copy an entire new environment example
over an existing deployment. For an already enabled Proof deployment that does
not use directory profile synchronization, make these values explicit:

```dotenv
DatabaseMigration__ApplyOnStartup=false
NativeFieldPolicy__ProofEnabled=true
NativeFieldPolicy__Stage1Enabled=false
```

The two NativeFieldPolicy settings already default to true/false respectively;
they add no mandatory new source activation. Existing ProviderProof__Enabled
and ProviderProof__TrustedProviderNamespace must still authorize Proof. Keep any
previously approved ProviderProof__TrustedEmailProviderNamespaces entries;
native-field settings do not confer Email verification or recovery trust.

Only a deployment intentionally using directory profile synchronization adds
NativeFieldPolicy__Stage1Enabled=true and its exact indexed
NativeFieldPolicy__TrustedStage1ProviderNamespaces entries, alongside enabled,
validated DirectoryIntegration configuration. An existing directory deployment
must explicitly opt into these native writes; directory authentication and
credential migration flags do not substitute for that opt-in. UI pause/resume
cannot enable or trust a source.

There is no extra environment flag for the FirstName strategy. After upgrading,
open Settings > Profile sync output fields > Sign-in verification source,
select Use the full name to fill a missing first name and save it for the exact
configured namespace. Existing values and manually fixed blanks stay protected.
It takes effect on the next eligible normal Proof login, not when Claims Preview
runs. Changing the configured namespace requires a new explicit selection.

### Migration and deployment sequence after publication

1. Select the approved published release and verify its image, OCI
   revision/version and registry digest. The existing 1.8.0 publication is the
   baseline; use the current 1.9.0 section for the next release's pending checks.
2. On the deployment host, synchronize the reviewed deployment tools without
   overwriting the existing private .env. Confirm the selected database/provider
   and take a verified restorable database backup; retain the previous image
   digest, environment, certificates and Data Protection keys for recovery.
3. After the approved image exists, pull its pinned tag/digest and run the
   schema-only helper using the existing Compose mode. For split-host Nginx
   without a database container, the planned commands are:

   ```bash
   cd deployment
   release_image='ghcr.io/<owner>/hybrididp-idp-service@sha256:<approved-64-hex-digest>'
   compose_file='docker-compose.splithost-nginx-nodb.yml'
   sudo docker pull "$release_image"
   sudo bash ./migrate-db.sh --confirm-backup --source ghcr \
     --image "$release_image" --compose "$compose_file" --env-file .env
   ```

   Use the actual existing Compose mode for other topologies. The helper uses
   DATABASE_PROVIDER and the selected connection string from the original
   environment, then invokes --migrate-only. It applies pending schema changes
   without seeding, an HTTP listener, provider login or credential migration;
   it does not restart the running service. Do not proceed after a nonzero exit.
4. Confirm the selected provider's migration history includes the two IDs above.
   Update IDP_IMAGE in the original .env to the same approved image, then deploy
   that unchanged image through the existing helper:

   ```bash
   sudo bash ./deploy-idp.sh --source ghcr --image "$release_image" \
     --compose "$compose_file" --env-file .env
   ```

   No deployment/migration-script or Compose logic change is required for these
   features. Recreate the application container so environment changes take
   effect; a restart alone can retain the old environment.
5. Verify readiness and public discovery, then check administrator version info,
   normal login/MFA/client callback, person/user search, source status and the
   read-only Claims Preview in the approved deployment. Enable the optional
   FirstName strategy only for the intended source and confirm the next eligible
   login preserves existing/manual values. Reverting its checkbox stops future
   fills but does not undo already saved names.

Do not use EF Down migrations as an automatic rollback. The new schema is
additive, but downgrading an application bypasses the new policy enforcement
and must be assessed separately. Restoring a database backup is a separate
operator recovery decision and can discard subsequent writes.

### Security and evidence status

On 2026-10-20, GitHub returned zero open Dependabot, main CodeQL and Secret
scanning alerts. Product main `7fab2705` passed C#, JavaScript/TypeScript,
Python and Actions CodeQL in
[run 39426682250](https://github.com/bohewu/HybridIdP/actions/runs/39426682250).
These historical results covered the merged product source, not the subsequent
version-metadata commit or then-unpublished image. Existing dismissals, dependency triage controls and
ExcelJS prebuilt UUID limitations below remain applicable; zero open alerts is
not a statement that every historical finding was remediated.

Independent scoped implementation reviews passed. Existing focused backend and
Vue tests, frontend builds, both providers' migration/model generation and name
query translation passed. Isolated connected Proof producer + IdP browser E2E
covered synthetic new/existing accounts, source-bound strategy behavior and
read-only Claims Preview with recordings. The final label update passed 19 Vue
tests; credential-free query translation passed for both providers. Connected
PostgreSQL and final-release-image/production acceptance were not exercised by
those checks. The additional staged-schema check above exercises the published
old image with the new schema; it did not qualify the subsequently published 1.8.0 release image.

## Historical 1.7.1 preparation

Version metadata selects 1.7.1. This preparation does not create a release tag,
publish an image or deploy a service. It fixes Proof Email persistence and
administrative Claims preview behavior as summarized in the
[changelog](CHANGELOG.md).

### Upgrade requirements

No EF migrations or deployment-script changes were added after 1.7.0. Preserve
the existing `.env`, certificates, Data Protection keys, accounts and identity
bindings. No account deletion or automatic cleanup is required. Do not
regenerate existing configuration with the fresh-install wizard.

Claims preview requires `claims.preview`, available through the Admin permission
registry and not automatically granted to ApplicationManager. It requests
current approved upstream properties without target login or cached/fresh
Profile snapshot. Upstream failure does not fall back to stale data. Preview
does not write snapshots, sessions, consent, grants or tokens. Normal login
Profile persistence and issuance cache/freshness behavior remain unchanged.

Contract-valid Proof Email is saved for new canonical users and fills a missing
Email on the original User/Person at the next valid login. It does not link
identities or replace IDs, bindings, MFA, recovery, roles or grants. Email
confirmation remains default-off unless the exact namespace is configured in
`ProviderProof__TrustedEmailProviderNamespaces__0` and Proof carries explicit
Email assurance. Without that trust opt-in, Email is saved without new
confirmation; existing confirmations and enrolled Email OTP targets remain.
The public configuration example uses the illustrative namespace
`example.provider` only. A deployment may opt in only after independently
selecting its own authority, and must use that same EXACT configured namespace
in its private environment. This is a local, case-sensitive trust choice.
Other providers remain off.

### Security and verification boundaries

The independent full product review passed across 23 files. Focused verification
covered 188 tests (71 Web, 41 Infrastructure, 67 Application and 9 frontend),
backend build with zero warnings/errors, frontend build with existing annotation
and chunk warnings, and 16 real-browser case assertions using isolated SQL
Server 2022 and controlled upstream Proof/Profile. Chinese explained recordings
were retained. This evidence does not establish live AuthProxy, AD, SMTP, full
MFA, token issuance or production behavior. Failed fixture/observer attempts and
the existing Profile child 401/403 outcomes remain retained and excluded.

The product source commit `079a65c1a82d487912cf9736397efbe5bbc72abe` passed all
four PR CodeQL jobs in [run 39255435912](https://github.com/bohewu/HybridIdP/actions/runs/39255435912).
This is pre-merge evidence; require a fresh all-green CodeQL run on the final
`main` merge commit. Previously documented dismissals, ExcelJS embedded UUID
limits and deferred dependency upgrades remain applicable; no broad claim that
all alerts were remediated is made.

These metadata and source checks do not qualify a final image. Before
publication, bind the official image workflow to the final `main` commit,
verify OCI revision/version and record the immutable registry digest. Local
image IDs are not registry digests. Release/image publication and production
deployment remain separate approved operations.

## Historical 1.7.0 preparation

Version metadata selected 1.7.0. That preparation did not create a release tag,
publish an image or deploy a service. Its original upgrade and verification
evidence follows.

### Upgrade requirements

No EF schema migrations or deployment-script changes were added after 1.6.2.
A database already at the 1.6.x target needed no additional schema SQL solely
for 1.7.0. Preserve the existing `.env`, certificates, Data Protection keys,
accounts and identity bindings. Existing 1.6.2 deployments needed no mandatory
new setting; do not regenerate their configuration with the fresh-install wizard.

Claims preview required `claims.preview`, available through the Admin permission
registry and not automatically granted to ApplicationManager. Its 1.7.0 behavior
used confirmed cached Profile data and hypothetical allowed scopes; it neither
issued tokens nor changed authentication, consent, grants or Profile snapshots.
No external Profile source was called or refreshed by preview.

The 1.7.0 account fixes preserved existing users and exact provider/subject
bindings. Existing generated usernames were not bulk-renamed. Account deletion
or physical cleanup was not required to upgrade. The operator-specific
[SQL Server cleanup procedure](../scripts/cleanup-provider-users-sqlserver.md)
remains a separate, destructive maintenance operation with backup, writer
shutdown, preview and exact database/count confirmation. Deployment never runs
that SQL.

### Security and verification boundaries

On 2026-10-19, GitHub reported zero open Dependabot, main CodeQL and Secret
scanning alerts. Product main `b29190304d1e169afe1019fc79f07491c98298f0`
passed Actions, C#, JavaScript/TypeScript and Python CodeQL in
[run 39226795283](https://github.com/bohewu/HybridIdP/actions/runs/39226795283).
These checks preceded the 1.7.0 release-metadata preparation. Previously
documented dismissals, ExcelJS prebuilt-bundle limits and deferred dependency
upgrades remained applicable.

Independent scoped reviews and local API-backed browser checks covered the
account and Profile changes. They were not final-image or production
acceptance. Local fixtures did not establish live AuthProxy, social federation,
AD or production interoperability. Final-image evidence and OCI digest
verification remained separate publication gates.

### Security and verification boundaries

On 2026-10-19, GitHub reported zero open Dependabot, main CodeQL and Secret
scanning alerts. Product main `b29190304d1e169afe1019fc79f07491c98298f0`
passed Actions, C#, JavaScript/TypeScript and Python CodeQL in
[run 39226795283](https://github.com/bohewu/HybridIdP/actions/runs/39226795283).
These checks precede this release-metadata preparation; recheck the final
release commit after its PR is integrated. Previously documented dismissals,
ExcelJS prebuilt-bundle limits and deferred dependency upgrades remain applicable.

Independent scoped reviews and local API-backed browser checks cover the account
and Profile changes. They are not final-image or production acceptance. The
release-preparation image build and browser smoke use an isolated SQL Server,
enabled Redis and the native login/MFA/TestClient flows. Retain the exact source
boundary, local image ID, observed results and cleanup evidence outside Git;
only an actually exercised image qualifies as image evidence. Local fixtures do
not establish live AuthProxy, social federation, AD or production interoperability.

Before publication, bind the final checks to the reviewed release commit,
verify the published OCI metadata and record the immutable registry digest.
Local image IDs are not registry digests. The existing deployment script accepts
the approved tag or digest without regenerating `.env`; hosts still need the
current deployment tools. Release/image publication and production deployment
remain separate approved operations.

## Historical 1.6.2 preparation

Version metadata selects 1.6.2; no tag, release or image publication is implied.
This patch includes the changes since 1.6.1: transitive dependency updates,
unused TestClient asset removal, Required-scope/consent/UserInfo corrections,
sanitized dashboard dependency status, Loading and audit UI fixes, and the
Legacy upgrade and deployment-readiness tools. See the [changelog](CHANGELOG.md).

### Upgrade requirements

No EF schema migrations were added after 1.6.1. A database already at the
1.6.0/1.6.1 target needs no additional schema SQL solely for this patch. Preserve
the existing `.env`, certificates and Data Protection keys. Existing 1.6.1
deployments need no mandatory new setting. Do not rerun the fresh-install wizard.

The deployment script already sends the configured public Host header for
readiness probes and supports a pinned image via `IDP_IMAGE` or `--image`.
No additional deployment-script logic change is required for 1.6.2; select the
approved tag or digest only after publication. Hosts with an older checkout
must still synchronize the current deployment tools to receive the existing
Host-header fix; changing only the image does not update a host-side script.
The Legacy binding script is a
separate operator-approved data operation, not an EF migration or an automatic
deployment step. Already completed and verified bindings need no recreation.

Existing clients do not require blanket re-registration for the consent fix.
Required applies only to requested, currently permitted scopes. Standard names
require granted `profile`; a custom employee-ID scope does not imply it. `sub`
and claim nesting are unchanged. The representative older-registration checks
do not qualify every historical configuration. Cumulative upgrades retain the
[older client and provider requirements](DEPLOYMENT_GUIDE.md#unified-api-login-and-profile-upgrade).

### Security state and retained limitations

At preparation on 2026-10-17, GitHub returned zero open Dependabot, main CodeQL
and Secret scanning alerts. Main commit
`f12edc470f4beb6f6cd82ce64d56330ca8e55568` passed all four CodeQL jobs in
[run 39002711914](https://github.com/bohewu/HybridIdP/actions/runs/39002711914).
Recheck the final release source after integrating this version metadata.

Historical dismissed records remain. The 13 current scanner instances scoped
by issues [#2](https://github.com/bohewu/HybridIdP/issues/2) and
[#3](https://github.com/bohewu/HybridIdP/issues/3) retain their documented controls
and reopening conditions. These closures record completed triage, not universal
remediation. Zero open alerts is not proof of absence of vulnerabilities.

ExcelJS 4.4.0's prebuilt browser entry still contains older UUID code. The scoped
override fixes the installed dependency graph but does not rewrite embedded
bytes. Current plain worksheet export has no established affected buffer/offset
API path in the scoped analysis. Removing all legacy embedded code remains
separate packaging work; see [#5](https://github.com/bohewu/HybridIdP/issues/5).
Deferred Node 26, PostgreSQL 18 and SQL Server 2025 PRs are outside this patch.

### Verification boundaries

Existing evidence includes focused scope/consent/claims tests and real browser
journeys, a complete Linux image build at dependency commit
`e082e48078033b7abd5476e720c6de8c403916ff` with 13 successful product cases,
and subsequent fresh TestClient publish, native login, TOTP MFA and TestClient
real E2E after asset removal. Independent source reviews passed for those
scoped changes. Existing xUnit and Vite warnings were disclosed; these records
are not a full-suite, warning-free or production acceptance claim.

The local 1.6.2 preparation built the unchanged canonical Dockerfile from a
tracked archive of `a4b643fdcc4d668b00f6446f004929381f6eb6b6` plus the four
release metadata files (VERSION, environment example, changelog and these notes).
The Linux amd64 local image index was
`sha256:911e4445125d666b8231c08e158c7dd85c9551cde6db8894edcf699750dffcbe`.
It passed 13 scoped product checks against isolated SQL Server 2022 and enabled
Redis: discovery; native password change/login/Profile and reload; TestClient
PKCE/consent/callback, UserInfo, refresh rotation and reload; standard logout;
TOTP wrong-code rejection, correct-code MFA and reload; confirmed MFA logout;
and the signed-out IdP Profile redirect. The successful MFA identity contained
`pwd, mfa, otp`. Browser/TestClient HTTPS certificate validation and CSRF checks
remained enabled. The isolated SQL Server used encrypted transport with
`TrustServerCertificate=True` for its local self-signed certificate; this is not
production database TLS qualification.

Browser navigation waits and two tool-runtime resets were retained as failed
tool observations, not counted as product passes. The remaining MFA checks
used current DOM snapshots and real browser input events. After a runtime reset,
only the disposable fixture's password hash was restored from another public
test fixture; its factor, OTP, assurance, grant and token state was not edited.
No production system or database was involved. The resulting evidence is local
smoke acceptance of that frozen preparation context, not all-factor or full-suite
qualification. Later evidence-text edits do not establish a new image test.

Publication must still bind checks to the final reviewed release commit, verify
OCI metadata and record the registry's immutable image digest. This local image
index is not a published-image reference and must not be used as one.

## 1.6.1 security servicing patch

This patch preserves the authentication policies, provider contracts and database
schema of 1.6.0. It updates the pinned .NET SDK/runtime images to use the .NET
10.0.13 runtime on Linux amd64, System.Security.Cryptography.Pkcs and
System.Security.Cryptography.Xml to 10.0.13, and the image-workflow checkout
action to 7.0.1. The Node 24 frontend build image is unchanged. The remaining
test-only change corrects nullable annotations in the authorization session mock;
repository VERSION metadata is aligned to 1.6.1.

No migrations were added after 1.6.0. A database already at the 1.6.0 target
requires no new SQL solely for 1.6.1. Upgrades from 1.5.x or 1.4.x must still
complete the 1.6.0 preparation and schema procedure below. Preserve the existing
configuration, certificates and Data Protection keys.

The final dependency source at `e037d5450fbc20979871724fe892595b18201670`
passed an isolated solution build with 0 warnings and 0 errors, all 59 focused
authorization-service tests, and a NuGet vulnerability audit of 16 projects with
no reported vulnerabilities. Independent review passed for that source. These
are scoped source checks, not a full-suite or production acceptance claim.
Earlier local image and 12 browser-case checks used the .NET 10.0.13 runtime
before the final cryptography package pins. They do not establish browser
acceptance of the published 1.6.1 image. The GitHub release records publication
checks and the immutable image digest when available.

## 1.6.0 release scope

The release includes Provider Proof/Profile integration and typed conditional
claims, the unified account recovery-code entry, MFA/passkey account-management
and logout UX fixes, audit improvements, and schema-only migration isolation.
Existing TOTP, passkeys and usable legacy recovery codes are preserved. Required
MFA policies still prevent removal of the last usable factor; recovery codes do
not count as an enrolled factor. See the [OTP operation matrix](OTP_OPERATION_MATRIX.md).

Upstream API adapters must implement Provider Proof 1.0. The old flat
`authenticated` reader and LegacyAuth settings are retired; an existing adapter
must not be assumed compatible from its HTTP status or from downstream OIDC
compatibility. Configure the source namespace, full endpoint, secret and any
operator-verified historical identity binding before activation. Provider Profile
is optional and has its own endpoint and approved property allowlist.

Apply the selected provider's schema migrations before starting the new image.
The SQL Server target is `20261008032457_AddProviderProfilesAndClaimConditions`;
the PostgreSQL target is `20261008032522_AddProviderProfilesAndClaimConditions`.
Keep deployment configuration, signing/encryption certificates and Data Protection
keys. No bulk factor retirement, database reset or automatic downgrade is part
of this release. A database already at its target migration needs no additional
schema change solely for the 1.6.0 tag.

The source and verification snapshots below retain their original dates and
limits. They are historical evidence, not the final 1.6.0 test totals. The GitHub
release records the final release checks and immutable image digest.

## Preparation source baseline (2026-10-08)

| Item | Verified value |
| --- | --- |
| Latest published release | 1.5.0, published 2026-09-21 |
| Comparison start | `v1.5.0`, commit `63d75192560a75a5bf136a4b81eeb1cf680247e5` |
| Main after PR #9 | `3c3823aedb8d45dc5b330e2e084893b30f123d93` |
| Dev preparation baseline | `3174e6060815c9317d63993d10008d0ae7957166` |
| Source-tree comparison | Main and dev trees were identical at the preparation baseline; the local dev worktree now contains unpublished provider/profile changes |

The release scope is the entire change since 1.5.0, including earlier merged
work, rather than only PR #9. The [changelog](./CHANGELOG.md) summarizes
that scope. No new version, tag, release image, production migration or deployment
was performed during this preparation. Dependency-bot PRs remain separate work.

## Client and account impact

The OIDC protocol remains available, but this upgrade includes policy changes.
Do not treat it as a guarantee that every existing client requires no preparation.

| Area | Upgrade behavior | Operator action |
| --- | --- | --- |
| IdP cookies | Cookies without the current assurance marker are rejected at their next validation; users sign in again | Plan for reauthentication and deploy consistent validation across all IdP instances sharing cookies |
| Already-issued tokens | The cookie marker does not itself revoke existing self-contained access tokens | Account for their normal expiry and the existing revocation model |
| Delegated client management | Existing ownership rows have no immutable application binding and grant no delegated access | Verify ownership independently and bind the actual application key; leave ambiguous rows unbound |
| API scopes | Existing client permissions and end-user consent do not replace resource-owner/Admin approval | Record exact client/scope/resource approvals or deliberately configure the resource as open for usage |
| Consent | Explicit/Systematic clients require current interactive approval; External clients require a permanent grant | Test each affected client's consent policy, including `prompt=none` and `consent_required` |
| Local password age | With expiration enabled, a successful local password proof with unknown change age requires a password change; password grant is denied until then | Prepare the change-password journey; do not invent historical password-change dates |
| Account security | Sensitive factor removal, external linking and resets enforce current proof/authority; MFA enrollment alone does not establish performed MFA | Exercise the affected account-management journeys |
| Passkeys | The new nullable disable timestamp does not automatically retire existing credentials | Any bulk retirement is a separate approved operation after verifying fallback login |

API catalog visibility and usage permission are independent. Showing a resource
in the catalog does not grant its scopes. A restricted resource needs a
server-recorded approval by its owner or a full IdP administrator; changing
ownership or scope mapping can require new approval. Missing approval can produce
machine-readable `invalid_scope` during authorization-code, refresh, device,
client-credentials or password issuance. Include custom/API-scope clients in
canary checks; an identity-only sample login does not prove their compatibility.

See [OAuth flows](./OAUTH_FLOWS.md), [security expectations](./SECURITY.md),
[permissions](./PERMISSION_SYSTEM.md) and
[ownership migration guidance](./DATABASE_CONFIGURATION.md).

## Schema changes after 1.5.0

Apply only the migration assembly for the deployment's selected database provider.
These changes include indexes and nullability changes as well as new fields/tables.

| Migration | SQL Server ID | PostgreSQL ID | Deployment consideration |
| --- | --- | --- | --- |
| `AddRecoveryEmailSelectionState` | `20260930095054` | `20260930095106` | Adds selection, proof/epoch and throttle state; rollback is guarded once the feature has persisted state |
| `BindClientOwnershipToApplication` | `20261004144533` | `20261004144554` | Existing rows remain unbound; changes ownership indexes |
| `AddPasskeyDisabledAtUtc` | `20261005001707` | `20261005001720` | Existing null timestamps remain active |
| `AddApiResourceUsagePolicy` | `20261006040034` | `20261006040047` | Existing resources default to catalog-hidden and restricted usage |
| `AddProviderProfilesAndClaimConditions` | `20261008032457` | `20261008032522` | Adds nullable source snapshots and claim-rule fields; drain Profile writers before an older binary or schema rollback |

Do not backfill ownership by joining only the current `ClientId`: renames and
identifier reuse can assign another person's application. An administrator must
verify the immutable application key and Person using independent creation/audit
evidence. See [database configuration](./DATABASE_CONFIGURATION.md) for migration
and rollback constraints.

No account-specific retirement SQL, credentials or database extracts are included
in this release record. The passkey migration does not execute a retirement script.

## Configuration review

Preserve the deployment's existing configuration unless its operator explicitly
selects a change. New defaults do not rewrite an existing environment file.

| Setting | Default / requirement |
| --- | --- |
| `RecoveryIdentityVerification__Enabled` | `false` |
| `RecoveryEmailSelection__Enabled`, `SelfServiceEnabled`, `TrustedDefaultFallbackEnabled` | `false` within the recovery-email selection section |
| `ProviderLifecycle__Enabled` | `false` |
| `DirectoryIntegration__Enabled`, `DirectoryIntegration__AuthenticationEnabled`, `CredentialMigration__Enabled` | `false`; enabling a directory stage is a separate deployment decision |
| `RecoveryThrottle__HashKey` | At least 32 characters when identity verification or email selection is enabled; use a random protected key shared by all instances |
| `ForgotPasswordRecovery__PrecheckHintsEnabled` | `true`; `false` uses a uniform public result without eligibility or masked-address hints |
| `ProviderProof__Enabled` | `false`; independent API login requires an explicit trusted namespace, endpoint and service secret |
| `ProviderProof__AllowPrivateNetworkHttp` | `false`; HTTPS required unless explicitly allowed for a private deployment |
| `ProviderProfile__Enabled` | `false`; each source has its own full endpoint, namespace, secret and approved properties |
| `ProviderProfile__MaximumAge` | Initial default `00:05:00`; select deployment freshness policy explicitly; zero refreshes each issuance |
| `EmailSettings__SmtpRequireTls` | `false`; mandatory STARTTLS when enabled without implicit SSL |
| `EmailSettings__SmtpValidateServerCertificate` | `true`; any relaxation is an explicit deployment choice |
| `DatabaseMigration__ApplyOnStartup` | Keep `false` in production; run schema migration explicitly |

Disabling recovery hints changes the public precheck/continuation projection, not
the server-side proof and throttle requirements. It is not a claim of exact timing
equality. Precheck does not send recovery mail.

The optional bottom notice accepts text or a localized resource key, for example:

```dotenv
ForgotPasswordRecovery__BottomNotice=@Recovery.Guidance.Bottom
ForgotPasswordRecovery__BottomNoticeType=info
```

Outside Development/Test, provide the configured signing and encryption PFX
material required at startup. Operator-managed self-signed material is supported;
an internal CA is not required by this release. Verify the actual upstream and
SMTP certificate trust if enabling transport requirements. Keep optional metadata,
password-sync, directory and lifecycle activation within their separate contracts.

Review [deployment guidance](./DEPLOYMENT_GUIDE.md) for secrets, trusted proxy
IPs/CIDRs and internal-only readiness checks. `/health` is shallow;
`/health/ready` checks deployment readiness.

## Upgrade procedure

1. Inventory the actual running image/digest, database provider and applied
   migration IDs. Record configuration, signing/encryption and data-protection
   material, client owners and required API-scope approvals. A Git tag alone does
   not identify the image currently deployed.
2. Take and verify a restorable database backup for that provider. Protect the
   configuration and certificate backup separately. `deployment/backup.sh` backs
   configuration, certificates, Nginx files and logs; it does **not** back up the
   SQL Server or PostgreSQL database.
3. Select an approved published image containing the intended source revision,
   pin its digest, and retain the previous approved image and configuration.
   Keep `DatabaseMigration__ApplyOnStartup=false`. Use the deployment's existing
   Compose mode and required override options for both commands below; do not
   switch database engines or reset volumes as part of this update.
4. Drain incompatible writers where required, run schema-only migration, and
   deploy that same unchanged image. Replace every placeholder before running:

   ```bash
   cd deployment
   release_image='ghcr.io/<owner>/hybrididp-idp-service@sha256:<approved-64-hex-digest>'
   compose_file='<existing-mode-compose-file>'
   ./migrate-db.sh --confirm-backup --source ghcr --image "$release_image" --env-file .env --compose "$compose_file"
   ./deploy-idp.sh --source ghcr --image "$release_image" --env-file .env --compose "$compose_file"
   ```

   Migration performs schema changes only: it does not seed, expose HTTP or run
   provider/directory workflows. A failed migration must be resolved before
   deployment. Normal startup with pending migrations fails before readiness.
5. Confirm readiness and discovery, and complete the verified ownership bindings
   and API-scope approvals. Roll out consistent cookie-validation behavior to
   all IdP instances. Keep recovery/directory/lifecycle features at their existing
   settings until their independent activation is approved.
6. Run deployment canaries for old-cookie reauthentication, ordinary login,
   UserInfo, refresh, logout and each affected client's consent/API scopes.
   Check both expected rejection and approved issuance. For a deployment using
   the current AuthProxy producer, complete the connected verification below
   before claiming connected login acceptance.

The [deployment guide](./DEPLOYMENT_GUIDE.md) remains the command reference.
These steps are operator instructions; they were not executed against production.

## Rollback limits

- Application image rollback and database schema rollback are separate actions.
  Do not automatically run EF Core `Down` when reverting an image.
- Disable/drain new feature writers before considering an older binary. Preserve
  recovery proofs, selection preferences, epochs, tombstones and grants. An old
  binary does not understand all new recovery state; mixing writers can violate
  those invariants.
- Recovery-selection `Down` refuses rollback once relevant state has been used.
  Do not delete proof/preference records or reset provenance to bypass that guard.
- Ownership `Down` cannot safely reconstruct the former unique `ClientId` index
  after identifier reuse. An older binary also restores older security behavior;
  evaluate compatibility before choosing it as a rollback target.
- Use a verified database restore only under an explicit recovery plan that
  accounts for data written after the backup. Retain the matching configuration,
  certificates and data-protection material.

## Verification evidence and limits

Historical local evidence below is reused with its original scope. No full test
suite or browser journey was rerun for these documentation-only changes.

| Evidence | Result | Limit |
| --- | --- | --- |
| Main CodeQL on `3c3823ae` | [Successful run](https://github.com/bohewu/HybridIdP/actions/runs/37714285952) | Scanner success is not complete security or deployment acceptance |
| Previous solution build and scoped test evidence for PR #9 | Build: 0 warnings/errors; 579 unique backend cases across 603 targeted executions; frontend: 13 tests and Vite build passed | Recorded pre-publication evidence, not a full-suite rerun or a new execution on the merged main binary |
| 2026-10-07 local headed browser | 13 passed, 0 failed/skipped; registration, password age/history, email MFA, OIDC callback, cookie assurance, UserInfo, refresh and logout | Isolated LocalDB/Mailpit; report base `ca08b443` plus then-uncommitted remediation; no connected upstream or production acceptance |
| 2026-10-06 policy browser follow-ups | Hint on/off for eligible/absent/ineligible accounts, Mailpit receipt, mandatory-TLS rejection, TOTP and virtual WebAuthn journeys | Local fixtures and virtual authenticator; no physical passkey or production SMTP trust validation |
| Latest local security diff review | No reportable findings in 43 changed files from `ca08b443` to `3174e606` | Does not cover the entire release diff since 1.5.0 |
| 2026-10-08 real AuthProxy authentication | Existing Legacy SSO source returned HTTP 200, Proof 1.0 `Authenticated` | Producer-only success; full AuthProxy-to-IdP-to-TestClient flow has not passed |

The connected check used the producer at revision
`57df6c82285356f0e2cc0f49a16aa2f2ed2cc362` with existing protected test credentials.
Its loopback test process was stopped and its port cleared. No database or browser
was created, no directory operation was performed, and neither repository's
persistent connection settings were changed. No credentials, identities or
tokens are recorded here.

## Upstream contract transition and connected verification

Observed on 2026-10-08: the real AuthProxy endpoint accepts the legacy
`username`/`password` request shape, but returns typed Provider Proof Contract 1.0
JSON with `Outcome=Authenticated` and no legacy `authenticated` field.
The previous `LegacyAuthService` required that legacy boolean and could not
accept this response. This incompatibility was established by the observed wire
shape and consumer source; it was not a completed browser failure demonstration.

The local dev implementation now supports independent Proof 1.0 login without
enabling Stage 1 directory integration. It retires the flat reader/configuration,
adds optional Profile 1.0 retrieval and supports bounded conditional claims.
Historical links require operator-verified transition; never infer equivalence
from a mutable login name or email.

The initial preparation kept settings unchanged and listed the gap as a pending
decision. The subsequent direction agreed on 2026-10-08 is to standardize upstream
API login on Provider Proof 1.0 independently of directory integration, add an
optional Profile contract for extra properties, and support simple conditional
claim mapping. See the [unified provider/profile/claims design](./design_specs/provider-contract-profile-claims.md).

The latest local backend unit run passed 3,074 cases. Headed Sample TestClient
verification passed login, consent, callback, UserInfo and rotated refresh against
a generic Proof/Profile fixture with directory integration disabled. A rule-only
change recomputed the Boolean at refresh. SQL Server migrations were applied only
to an isolated test database; PostgreSQL migrations were generated, not deployed.

These changes are unpublished. AuthProxy's Profile producer is not implemented
by this work, and the real AuthProxy-to-IdP-to-Web-TestClient journey still needs
verification before connected deployment acceptance. Select the source allowlist,
independent endpoints/secrets and Profile freshness policy before rollout.
This upstream integration change is separate from downstream OIDC compatibility.

See [authentication integration](./AUTHENTICATION_INTEGRATION.md),
[Provider Proof Contract 1.0](./PROVIDER_PROOF_CONTRACT.md) and
[sample verification flows](./TESTING.md).
