# Changelog

This file tracks notable changes and releases for HybridAuth IdP.

## [Unreleased]

## [1.10.2]

### Security

- Pin ExcelJS transitive dependencies to glob 14.0.7 and unzipper 0.12.5.
  [glob advisory](https://github.com/advisories/GHSA-c6wh-w8c3-cv3g) and
  [unzipper advisory](https://github.com/advisories/GHSA-2756-j7rr-9464).
- Update the ASP.NET Core image and EF Core packages to 11.0.1. Pin the
  patched CBOR and cryptography libraries and update the WebSocket dependencies.
- Update the three Nginx templates to 1.31.10-alpine by digest.

### Fixed

- Keep checkboxes and radio buttons visible in the client form.

### Upgrade

- The bundled PostgreSQL image stays on version 17 and advances to 17.12.
  PostgreSQL 19 is a separate opt-in upgrade.
- An up-to-date 1.10.1 database needs no new EF migration or environment key.
  See the [1.10.2 upgrade notes](RELEASE_READINESS.md#1102-release-readiness).

## [1.10.1] - 2026-11-20

### Security

- Pin the three Nginx deployment images to 1.31.9-alpine by digest for the
  November 18, 2026 upstream security fixes.
- Update Vue I18n, Vite, Vitest, Happy DOM and Zod, plus the Redis and .NET 10
  deployment image digests.

### Fixed

- Apply the configured given-name fallback consistently across trusted native
  profile sources, preserving existing field ownership.
- Hide an empty recovery Email section when disabled and show existing data
  read-only, independently of Email OTP.
- Enforce required PKCE for authorization-code clients. Support optional
  per-client PKCE method, token authentication transport and callback mode
  policies. Existing clients inherit the previous defaults.
- Show a clear protocol incompatibility message in TestClient when the IdP
  rejects a pushed authorization request.
- Count existing failed-login audit events and valid application sessions
  correctly in the activity dashboard.
- Align the Claims Preview search and pagination test with the current API.

### Upgrade

- An up-to-date 1.10.0 database needs no new EF migration, and existing
  deployments require no new environment key. See the
  [1.10.1 upgrade instructions](RELEASE_READINESS.md#1101-release-readiness).

## [1.10.0] - 2026-10-23

### Added

- Add the opt-in neutral query contract 2.0 across six non-login capabilities.
  Approved stored query inputs are independent of authentication bindings and
  native-field output mappings. Explicit legacy selections remain supported;
  a failed query never retries another source or downgrades its contract.
- Add the Admin-only **Data sources and sync** page, with separate Sources and
  queries, Field mappings, and Manual sync areas, including mobile source cards.
- Add an independently enabled and trusted, read-only AD/LDAP source for manual
  profile synchronization. Administrators select approved lookup inputs and
  output properties; existing field ownership and manual-value protections apply.

### Fixed

- Coordinate initialization of a shared filesystem Data Protection key ring
  before serving requests, retaining existing keys and failing startup when the
  shared repository cannot be used safely.
- Bound required session and Email MFA cooldown store waits during Redis
  outages. Affected operations return retry guidance without silently switching
  to process-local state or relaxing MFA protections.
- Report unconfirmed SMTP delivery when an Email MFA send fails, preserving
  cooldown and verification limits.
- Keep recovery Email status reads separate from the mutation rate limiter.
- Update the three Nginx deployment image pins to 1.31.8-alpine with a fixed digest.

### Upgrade requirements and evidence limits

- No new EF migration relative to 1.9.0 or 1.8.0. Preserve the existing environment,
  database, Redis namespace, certificates, keys and authentication bindings.
- No new environment key is required for existing deployments. Neutral query and
  direct directory synchronization are optional and default off; configure and
  approve their sources explicitly before selecting them in the Admin page.
- Multi-instance load balancing and active/standby observations remain
  **EXPERIMENTAL**. Shared storage requirements and bounded tested scenarios do
  not establish full HA, physical-host failover or a latency SLA.
- Follow the [1.10.0 upgrade instructions](RELEASE_READINESS.md#1100-release-readiness)
  for configuration, migration checks and image verification boundaries.

## [1.9.0] - 2026-10-21

### Added

- Add default-off Provider Native Profile 1.0 for guarded administrator manual
  synchronization of exact existing provider/account/Person tuples. Review a
  read-only preview, then explicitly apply fill-only updates. Apply refetches
  and rejects changed source or local state; populated values, manual fixed
  blanks, ownership and Email MFA protections remain enforced.
- Add editable native-field source/property mappings and exact-source
  new-account username choices: canonical source account (default) or fresh
  assured Source Email. Invalid or occupied names deny creation without fallback
  or linking. Existing IDs, usernames, provider bindings and factors are preserved.
  Saving contact Email and confirming it remain separate local authority decisions.
- Add Settings mapping controls: Save for next login saves configuration only;
  Save and sync now saves configuration before explicit account selection,
  preview and apply. No whole-pool sync or extra naming environment flag is added.

### Fixed and improved

- Refine Traditional Chinese synchronization and source-selection copy.
- Correct narrow-screen navigation and cookie-notice layout, including the
  Samsung S24 viewport.
- Expose the existing real cookie CSRF guard through a CodeQL-compatible
  antiforgery attribute alias on the manual-sync controller.

### Upgrade requirements

- No new EF migration relative to published 1.8.0. Older 1.7.1 deployments still
  require their provider's AddNativeFieldAuthority and
  AddFirstNameDisplayNameFallback migrations before application startup.
- Preserve the original environment, secrets, endpoints, certificates and Data
  Protection keys. Manual sync is independently default-off and requires a
  compatible producer contract; normal-login Profile snapshots and local Email
  trust remain under their existing rules. No historical backfill or automatic
  account rename is part of this release.
- See the [1.9.0 readiness guide](RELEASE_READINESS.md#190-release-readiness)
  for migration, configuration and pending image-verification boundaries.

## [1.8.0] - 2026-10-20

Published as `v1.8.0` at `9256f698`. See the
[historical upgrade instructions](RELEASE_READINESS.md#historical-180-upgrade-instructions).

### Added

- Add native profile field policies for User and Person: exact source selection,
  independent ownership, manual fixed values including intentional blanks,
  explicit overwrite controls and source pause/resume. Deployment configuration
  remains authoritative for source enablement and trust.
- Add an optional, default-off FirstName fill strategy for the configured Proof
  source. Use assured givenName first; only when it is missing may that same
  validated response's whole displayName fill an empty, unprotected FirstName.
  Preserve populated names and manually fixed blanks without splitting names.
- Add an Admin-only system-information footer with the embedded product version.

### Fixed and improved

- Fill missing User/Person nicknames from assured Proof displayName while
  preserving existing values, identity IDs and provider bindings. Align effective
  native names across Profile, admin lists and issued name claims.
- Support whole-name search and sorting before pagination in person/user lists;
  whitespace-only person searches no longer return HTTP 400.
- Refine Claims Preview searchable client/account selection, payload tabs,
  decision filtering, placeholders, loading feedback and spacing. Its dedicated
  permission, read-only identity state and metadata audit remain in place.
- Align both locales and the developer/operator field-mapping guidance. Settings
  displays the existing Stage1 source as Organization directory (AD/LDAP).

### Upgrade requirements

- Apply AddNativeFieldAuthority and AddFirstNameDisplayNameFallback for the
  selected database before starting the updated application. The schema changes
  add policy storage and settings; they do not backfill names, rename accounts,
  delete data or change identity bindings.
- Preserve the existing private environment, secrets, certificates and Data
  Protection keys. Proof native writes retain the compatibility default; directory
  native writes require explicit enablement and an exact trusted-source allowlist.
  The FirstName strategy is selected in Settings and starts off.
- Existing deployment and migration helpers need no logic change for this
  release. Use the same approved pinned image for migration and deployment after
  publication; a deployment-only image change does not apply the new schema.

## [1.7.1] - 2026-10-19

### Fixed

- Save a contract-valid Proof Email for new canonical users and fill a missing
  Email on the original User/Person at the next valid login. Email does not link
  identities or replace IDs, bindings, MFA, recovery, roles or grants.
- Keep Email confirmation default-off unless the exact provider namespace is
  listed in `ProviderProof.TrustedEmailProviderNamespaces` and Proof supplies
  explicit Email assurance. Without that opt-in, Email is saved without new
  confirmation; existing confirmations and enrolled Email OTP targets remain.

### Changed

- Administrative Claims preview now fetches current approved upstream
  properties without target login or cached/fresh Profile snapshot, and does not
  fall back to stale data when the upstream call fails. Preview writes no
  snapshot, session, consent, grant or token state. Normal login Profile
  persistence and issuance cache/freshness behavior are unchanged.
- Preserve the dedicated `claims.preview` permission, CSRF protection,
  no-store responses and metadata audit behavior.

### Deployment and compatibility

- No EF migration or deployment-script changes were added after 1.7.0. Preserve
  the existing `.env`, certificates, Data Protection keys, account bindings and
  existing accounts; no account deletion is required. Email trust remains a
  local deployment choice and requires explicit Proof Email assurance. Any
  namespace in public examples is illustrative only; deployments remain off by
  default until operators configure their own exact namespace.

## [1.7.0] - 2026-10-19

See the [release readiness notes](./RELEASE_READINESS.md) for upgrade and
verification boundaries. Release publication and production deployment are
separate operations.

### Added

- Added administrative Claims preview for a client, account and hypothetical
  allowed scopes, with separate ID Token, Access Token and UserInfo payloads
  and claim inclusion, omission and unknown reasons. Preview requires
  `claims.preview`, preserves existing state and records bounded audit metadata;
  it does not authenticate, issue tokens or refresh Profile snapshots.
- Added a guarded, operator-specific SQL Server cleanup script with preview,
  exact database/count confirmation, dependency blockers and transactional apply.
  It is a separate destructive data operation, never an automatic deployment step.

### Fixed

- Classified configured Proof and retained Legacy credentials as read-only
  organization accounts, while keeping optional browser federation separate.
  Trusted names are preferred for display without renaming existing accounts
  or replacing their identity bindings, MFA, roles or grants.
- Used the canonical upstream account name for new Proof users and denied
  ambiguous name collisions. Ordinary administrative deletion retires local
  identifiers and releases login bindings only after existing eligibility checks.
- Corrected Profile's nested Person name binding; localized the label as
  Name / 姓名 and empty values as Not provided / 未提供. Account display names
  remain separate. Improved first-password-change placeholders and validation
  summary visibility, Claims preview controls, search hints and tab spacing.
- Documented current PKCE S256, code response and client-secret authentication
  behavior without adding new per-client protocol switches.

### Deployment and compatibility

- No EF schema migrations or deployment-script changes were added after 1.6.2.
  Preserve the existing `.env`, certificates, Data Protection keys and bindings.
  Existing 1.6.2 deployments need no mandatory new setting.
- ApplicationManager does not receive `claims.preview` automatically. Claims
  preview remains protected by the dedicated administrative permission.
- Cleanup must follow its own reviewed maintenance procedure after deploying
  the corrected account flow. Existing account deletion is not required to
  upgrade, and existing accounts are not automatically renamed or removed.

## [1.6.2] - 2026-10-17

### Security and dependencies

- Updated transitive brace-expansion resolutions to 1.1.21 and 2.1.7 and applied
  a scoped ExcelJS override for the installed UUID dependency at 11.1.1.
- Removed unused jQuery, jQuery Validation, unobtrusive validation assets and
  their unused TestClient partial. Bootstrap and antiforgery protection remain.
- Retained the documented controls and reopening conditions for the scanner
  findings triaged in issues #2 and #3. Their closure does not mean all findings
  were remediated. ExcelJS's prebuilt browser bundle still contains older UUID
  code; the dependency override does not rewrite those embedded bytes.

### Authorization and administration

- Corrected consent POST validation to apply global and client Required scope
  rules only within the effective request, without adding unrequested scopes.
- Aligned consent, existing grant reuse, refresh narrowing and UserInfo claim
  behavior. Standard name claims require granted `profile`, including when
  custom claim mappings supply them.
- Restored sanitized SQL Server/PostgreSQL and enabled Redis dependency status
  to the permission-protected dashboard; public liveness stays shallow.
- Unified Loading feedback, removed duplicate primary spinners, guarded linked
  account dialogs during submission, and completed audit event translations
  and interactive cursor feedback.

### Deployment and compatibility

- Fixed readiness probes to send the configured public Host header.
- Added the guarded one-time SQL Server Legacy-to-Provider-Proof binding script
  and corrected setup wizard, environment example and upgrade documentation.
- No EF schema migrations were added after 1.6.1. Preserve the existing `.env`,
  certificates and Data Protection keys. Legacy backfill is a separate approved
  data operation and is not automatically run during deployment.
- Existing clients do not require blanket re-registration for the consent fix.
  Clients displaying standard names must allow, request and obtain `profile`;
  a custom employee-ID scope does not imply it. `sub` and claim nesting are
  unchanged. Cumulative older upgrades retain their documented resource approval
  and provider-contract requirements.

## [1.6.1] - 2026-10-16

Security servicing patch for 1.6.0. Authentication policies, provider contracts
and database schema are unchanged from 1.6.0.

### Security and maintenance

- Updated the pinned .NET SDK and ASP.NET runtime images; the Linux amd64
  runtime is .NET 10.0.13. The Node 24 frontend build image is unchanged.
- Pinned System.Security.Cryptography.Pkcs to 10.0.13 in Infrastructure and
  updated System.Security.Cryptography.Xml to 10.0.13 in both migration projects.
- Updated the pinned image-workflow checkout action to 7.0.1.
- Corrected nullable annotations in the authorization-service session mock.
- Aligned the repository VERSION metadata with this release at 1.6.1.

### Deployment and verification

- No migrations were added after 1.6.0. A database already at the 1.6.0 target
  requires no new SQL for this patch. Upgrades from 1.5.x or 1.4.x must still
  follow the [1.6.0 upgrade requirements](./RELEASE_READINESS.md).
- The final dependency source passed an isolated solution build with no warnings
  or errors, 59 authorization-service tests and a NuGet vulnerability audit of
  16 projects with no reported vulnerabilities. Earlier local image/browser
  checks preceded the final cryptography pins; they do not verify the published
  1.6.1 image. Image publication and production deployment remain separate.

## [1.6.0] - 2026-10-16

This release includes the changes since 1.5.0. See the
[upgrade notes](./RELEASE_READINESS.md) before replacing an existing deployment.
Image publication and production deployment are separate operations.

### Added

- Added default-disabled recovery identity verification, recovery-email selection
  and Provider Lifecycle Status integration. Provider contracts remain independent
  and deployment-controlled.
- Expanded the Web TestClient with login, forced sign-in, consent/error scenarios,
  claims/token status, UserInfo, refresh, logout and account-management entry points,
  with links to the other samples.
- Added configurable recovery precheck hints and bottom notices, including resource
  keys, and localized recovery placeholders and passkey guidance.
- Added default-disabled Provider Profile 1.0, approved source snapshots on Person,
  local content hashes and configurable freshness, plus direct property mapping
  and bounded Boolean claim rules in the existing claim administration form.
- Added typed StringArray mapping and visual claim conditions using Equals,
  NotEquals, StartsWith, Contains, All (AND) and Any (OR). Available properties
  come from the deployment's AllowedProperties configuration.
- Added a unified account recovery-code entry while preserving existing TOTP,
  passkeys and usable legacy codes, with one-click copying of newly issued codes.

### Fixed

- Clarified authentication methods, MFA status and purpose-specific confirmation
  before security changes. Fixed Email OTP enrollment followed by TOTP setup,
  method switching, last-factor removal controls and passkey inventory refresh.
- Preserved CSRF validation while recovering stale logout confirmation after a
  sign-in state change, so users can explicitly confirm logout again.
- Fixed audit filtering, pagination, event localization and interactive cursor
  states. Removed misleading optional-cookie consent controls.
- Removed stale layout CSS references and guarded nullable authentication state.
- Isolated schema-only migration from website issuer and signing-certificate
  setup. The Windows helper restores caller environment/location and propagates
  failures; the deployment guides now explain PowerShell and Bash cleanup.

### Security

- Bound delegated client ownership to immutable application keys. Separated API
  catalog visibility from usage approval; restricted API scopes require resource
  owner or IdP administrator approval for the specific client/scope/resource.
- Hardened current consent and external-grant checks, consent-page encoding and
  cookie/bearer CSRF handling.
- Bound authentication assurance to the current account and security state.
  Enrollment alone does not establish performed MFA; sensitive factor removal,
  account linking and administrative reset operations require the appropriate
  current authority.
- Hardened OTP, TOTP, recovery-code and proof consumption, including concurrent
  update handling, recovery context preservation and reserved-proof revocation.
- Applied local password age/history rules at the credential authority boundary
  and protected enrolled email-MFA destinations. Hardened transactional account
  and role updates and audit attribution.
- Bounded provider responses and rejected redirects for credential-bearing
  provider calls. Added explicit provider transport and optional SMTP TLS controls.
- Hardened deployment secret, certificate, proxy and readiness handling, and
  restricted release publication to the intended main workflow. Updated
  source-map-js to the patched 1.2.2 release.

### Deployment and client impact

- SQL Server and PostgreSQL each have five migrations after 1.5.0. Use the
  backup-first, schema-only migration procedure with the exact deployment image.
- Existing IdP cookies without the new assurance marker require sign-in again.
  This change does not itself revoke already-issued self-contained access tokens.
- Existing delegated ownership rows need administrator-verified immutable-key
  binding. Existing scope permissions or end-user consent alone do not authorize
  restricted API scopes; missing resource approval can produce `invalid_scope`.
- Local accounts with unknown password-change age may enter the required-change
  flow when password expiration is configured.
- Upstream API login now uses Provider Proof 1.0 independently of directory
  integration. The flat LegacyAuth reader/settings are retired; verify existing
  adapter contracts and historical identity links before enabling the new path.
- Optional Proof, Profile, recovery, lifecycle and directory features remain
  disabled by default. Real AuthProxy integration and its Profile producer remain
  deployment work; see the release readiness evidence limits.

## [1.5.0] - 2026-09-21

This release finalizes the 1.5.0 source tree. Container publication is performed
by the tag workflow; production migration and deployment remain separate release
steps and are not claimed by this entry.

### Added

- Added native password recovery with recovery-email proof, OTP and
  administrator-assistance ceremonies, required-password-change handling,
  one-time temporary credentials, pending directory-operation settlement and
  configurable OSS-neutral recovery guidance.
- Added default-disabled directory credential migration and recovery paths with
  exact provider-scoped identity bindings, protected directory transports and
  operator-controlled schema migration support for SQL Server and PostgreSQL.
- Added Provider Proof Contract 1.0, the affiliation-free Provider Metadata
  Contract 1.0 with JSON Schema and fixtures, and the independently unversioned
  Legacy Password Sync aggregate contract.

### Changed

- Upgraded the .NET servicing, identity, observability, frontend and test
  dependency sets, including Tailwind CSS 4.3.
- Decoupled Provider Metadata from IdM and affiliation ownership. Withdrawn
  draft affiliation data remains quarantined and is neither imported nor used
  as identity, role, group or linking authority.
- Hardened scheduled Person lifecycle processing with cancellation propagation,
  bounded batches and durable recovery for incomplete token revocation.
- Reduced the published application dependency surface by referencing only the
  required OpenIddict server and validation packages and excluding EF Design
  runtime assets.

### Security

- Preserved default-off activation, fail-closed provider selection, bounded
  timeouts, durable claim-before-dispatch, replay suppression and the
  no-auto-retry barrier for unknown or possibly dispatched credential writes.
- Recovery and lifecycle transitions preserve local password-hash ownership,
  rotate security state and revoke sessions, authorizations and tokens at the
  established completion boundaries.
- A Person cannot be restored to Active while scheduled token-revocation
  recovery remains pending, including when the proposed activation date is in
  the future.

### Deployment notes

- This release contains additive migrations for both supported database
  providers. Production must use the documented backup-first, schema-only
  migration procedure with the exact image later selected for deployment.
- Directory integration, credential migration, Provider Metadata refresh and
  Legacy Password Sync remain disabled until their independent configuration,
  connected-validation and rollout gates are explicitly approved.
- Local tests and release-candidate image verification do not establish
  production deployment or external-provider interoperability.

## 2025-12-05 — Email Settings Feature — Completed ✅
- Implemented `IEmailService` using MailKit/MimeKit.
- Added Email Settings section in Admin UI (Host, Port, Credentials, SSL, From Address).
- Added "Test Email" functionality in Admin UI.
- Secured settings storage with `ISettingsService`.
- Added unit tests for EmailService logic.

## 2025-11-29 — Phase 9 — Scope Authorization & Management — Completed ✅
- Completed Phase 9.7: E2E tests and documentation for scope authorization flows
- Fixed critical OAuth consent POST bug (scope inputs inside form, resolved redirect loop)
- Improved tampering detection and audit logging for consent submissions
- Admin UI: Client Required Scopes configuration and UI improvements
- E2E tests: All 102 tests passing; feature-auth: 16/16 passing

> See `./archive/phases/phase-9-scope-authorization.md` and `./PROJECT_PROGRESS.md` for details.

---
