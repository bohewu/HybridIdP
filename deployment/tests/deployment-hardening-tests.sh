#!/usr/bin/env bash

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEPLOYMENT_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
REPO_ROOT="$(cd "$DEPLOYMENT_DIR/.." && pwd)"
SENTINEL="T1_SECRET_SENTINEL"
FAILURES=0
HARNESS_ERRORS=0
declare -A FAILURE_COUNTS=()
declare -A FIRST_FAILURE=()

fail() {
    local contract="$1"
    local detail="$2"
    FAILURES=$((FAILURES + 1))
    FAILURE_COUNTS["$contract"]=$(( ${FAILURE_COUNTS["$contract"]:-0} + 1 ))
    if [[ -z "${FIRST_FAILURE["$contract"]:-}" ]]; then
        FIRST_FAILURE["$contract"]="$detail"
    fi
}

harness_error() {
    HARNESS_ERRORS=$((HARNESS_ERRORS + 1))
    printf '[HARNESS] %s\n' "$1" >&2
}

for command_name in bash docker; do
    if ! command -v "$command_name" >/dev/null 2>&1; then
        harness_error "required command unavailable: $command_name"
    fi
done
if command -v pwsh >/dev/null 2>&1; then
    POWERSHELL_COMMAND=(pwsh -NoProfile)
elif command -v pwsh.exe >/dev/null 2>&1; then
    POWERSHELL_COMMAND=(pwsh.exe -NoProfile)
elif command -v powershell.exe >/dev/null 2>&1; then
    POWERSHELL_COMMAND=(powershell.exe -NoProfile)
elif [[ -x /mnt/c/Program\ Files/PowerShell/7/pwsh.exe ]]; then
    POWERSHELL_COMMAND=(/mnt/c/Program\ Files/PowerShell/7/pwsh.exe -NoProfile)
else
    harness_error "required command unavailable: PowerShell 7 (pwsh)"
fi
if command -v jq >/dev/null 2>&1; then
    JSON_READER="jq"
elif command -v python3 >/dev/null 2>&1 && python3 -c 'import json' >/dev/null 2>&1; then
    JSON_READER="python3"
elif command -v python >/dev/null 2>&1 && python -c 'import json' >/dev/null 2>&1; then
    JSON_READER="python"
else
    harness_error "required JSON reader unavailable: install jq or Python"
fi
if (( HARNESS_ERRORS > 0 )); then
    exit 2
fi
if ! docker compose version >/dev/null 2>&1; then
    harness_error "docker compose v2 is unavailable"
    exit 2
fi

TMP_DIR="$(mktemp -d "${TMPDIR:-/tmp}/deployment-hardening.XXXXXX")" || exit 2
WIZARD_TMP_DIR="$(mktemp -d "$DEPLOYMENT_DIR/.deployment-hardening-wizard.XXXXXX")" || exit 2
cleanup() {
    rm -rf -- "$TMP_DIR" "$WIZARD_TMP_DIR"
}
trap cleanup EXIT

COMPOSE_FILES=(
    "docker-compose.internal.yml"
    "docker-compose.nginx.yml"
    "docker-compose.splithost.yml"
    "docker-compose.splithost-nginx.yml"
    "docker-compose.splithost-nginx-nodb.yml"
)
MODE_NAMES=("internal" "nginx" "splithost" "splithost-nginx" "splithost-nginx-nodb")
MODE_REQUIRED=(
    "DATABASE_PROVIDER ConnectionStrings__SqlServerConnection ConnectionStrings__PostgreSqlConnection ConnectionStrings__RedisConnection ENCRYPTION_CERT_PASSWORD SIGNING_CERT_PASSWORD MSSQL_SA_PASSWORD POSTGRES_PASSWORD OpenIddict__Issuer PUBLIC_AUTHORITY"
    "DATABASE_PROVIDER ConnectionStrings__SqlServerConnection ConnectionStrings__PostgreSqlConnection ConnectionStrings__RedisConnection ENCRYPTION_CERT_PASSWORD SIGNING_CERT_PASSWORD MSSQL_SA_PASSWORD POSTGRES_PASSWORD Proxy__KnownProxies OpenIddict__Issuer PUBLIC_AUTHORITY"
    "DATABASE_PROVIDER ConnectionStrings__SqlServerConnection ConnectionStrings__PostgreSqlConnection ConnectionStrings__RedisConnection ENCRYPTION_CERT_PASSWORD SIGNING_CERT_PASSWORD MSSQL_SA_PASSWORD POSTGRES_PASSWORD INTERNAL_IP PROXY_HOST_IP OpenIddict__Issuer PUBLIC_AUTHORITY"
    "DATABASE_PROVIDER ConnectionStrings__SqlServerConnection ConnectionStrings__PostgreSqlConnection ConnectionStrings__RedisConnection ENCRYPTION_CERT_PASSWORD SIGNING_CERT_PASSWORD MSSQL_SA_PASSWORD POSTGRES_PASSWORD INTERNAL_IP Proxy__KnownProxies OpenIddict__Issuer PUBLIC_AUTHORITY"
    "DATABASE_PROVIDER ConnectionStrings__SqlServerConnection ConnectionStrings__PostgreSqlConnection ENCRYPTION_CERT_PASSWORD SIGNING_CERT_PASSWORD INTERNAL_IP Proxy__KnownProxies OpenIddict__Issuer PUBLIC_AUTHORITY"
)
MODE_VOLUMES=(
    "mssql-service:mssql-data postgres-service:postgres-data redis-service:redis-data"
    "mssql-service:mssql-data postgres-service:postgres-data redis-service:redis-data"
    "mssql-service:mssql-data postgres-service:postgres-data redis-service:redis-data"
    "mssql-service:mssql-data postgres-service:postgres-data redis-service:redis-data"
    "redis-service:redis-data idp-service:dataprotection-keys"
)
ENV_EXAMPLE_EMPTY_FIELDS=(
    "ConnectionStrings__SqlServerConnection"
    "ConnectionStrings__PostgreSqlConnection"
    "MSSQL_SA_PASSWORD"
    "POSTGRES_PASSWORD"
    "ENCRYPTION_CERT_PASSWORD"
    "SIGNING_CERT_PASSWORD"
)

create_wizard_fixture() {
    local name="$1"
    WIZARD_FIXTURE="$WIZARD_TMP_DIR/$name"
    mkdir -p "$WIZARD_FIXTURE/bin" "$WIZARD_FIXTURE/certs"
    cp "$DEPLOYMENT_DIR/setup-env.sh" "$WIZARD_FIXTURE/setup-env.sh"
    cp "$DEPLOYMENT_DIR/setup-env.ps1" "$WIZARD_FIXTURE/setup-env.ps1"
    printf '%s\n' '#!/usr/bin/env bash' 'exit 0' >"$WIZARD_FIXTURE/bin/openssl"
    chmod +x "$WIZARD_FIXTURE/bin/openssl"
    printf '%s\n' 'fixture-only-certificate' >"$WIZARD_FIXTURE/certs/encryption.pfx"
    printf '%s\n' 'fixture-only-certificate' >"$WIZARD_FIXTURE/certs/signing.pfx"
    printf '%s\n' \
        'param([string]$SetupScript, [string]$InputFile)' \
        '$ErrorActionPreference = "Stop"' \
        '$global:WizardAnswers = [System.Collections.Generic.Queue[string]]::new()' \
        'foreach ($answer in [System.IO.File]::ReadAllLines($InputFile)) { [void]$global:WizardAnswers.Enqueue($answer) }' \
        'function global:Read-Host {' \
        '    param([string]$Prompt, [switch]$AsSecureString)' \
        '    if ($global:WizardAnswers.Count -eq 0) { throw "Wizard fixture input exhausted." }' \
        '    $answer = $global:WizardAnswers.Dequeue()' \
        '    if ($AsSecureString) { return ConvertTo-SecureString $answer -AsPlainText -Force }' \
        '    return $answer' \
        '}' \
        '& $SetupScript' \
        'if ([System.IO.File]::ReadAllLines($InputFile)[0] -eq "n") { return }' \
        '$fixtureRoot = Split-Path -Parent $SetupScript' \
        '$owner = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value' \
        '$secretFiles = @((Join-Path $fixtureRoot ".env")) + @((Get-ChildItem -LiteralPath $fixtureRoot -Filter ".env.backup.*" -Force).FullName) + @((Get-ChildItem -LiteralPath (Join-Path $fixtureRoot "certs") -File -Force).FullName)' \
        'foreach ($secretFile in @($secretFiles | Where-Object { $_ })) {' \
        '    $acl = Get-Acl -LiteralPath $secretFile' \
        '    foreach ($rule in $acl.Access) {' \
        '        if ($rule.IdentityReference.Translate([System.Security.Principal.SecurityIdentifier]).Value -ne $owner) { throw "Secret file retained an unauthorized access rule." }' \
        '    }' \
        '}' >"$WIZARD_FIXTURE/run-wizard.ps1"
}

run_wizard() {
    local shell_name="$1"
    local fixture="$2"
    local input="$3"
    local script_name="setup-env.sh"
    WIZARD_STATUS=0

    if [[ "$shell_name" == "powershell" ]]; then
        script_name="setup-env.ps1"
        local script_path="$fixture/$script_name"
        local wrapper_path="$fixture/run-wizard.ps1"
        local input_path="$fixture/input.txt"
        printf '%s\n' "$input" >"$input_path"
        if command -v wslpath >/dev/null 2>&1 && [[ "$script_path" == /mnt/* ]]; then
            script_path=$(wslpath -w "$script_path")
            wrapper_path=$(wslpath -w "$wrapper_path")
            input_path=$(wslpath -w "$input_path")
        fi
        if PATH="$fixture/bin:$PATH" "${POWERSHELL_COMMAND[@]}" -File "$wrapper_path" \
            -SetupScript "$script_path" -InputFile "$input_path" \
            >"$fixture/output.log" 2>&1 <<<"$input"; then
            :
        else
            WIZARD_STATUS=$?
        fi
    elif PATH="$fixture/bin:$PATH" bash "$fixture/$script_name" >"$fixture/output.log" 2>&1 <<<"$input"; then
        :
    else
        WIZARD_STATUS=$?
    fi
}

assert_external_sql_output() {
    local shell_name="$1"
    local fixture="$2"
    local env_file="$fixture/.env"

    if (( WIZARD_STATUS != 0 )) || ! grep -Fq 'Encrypt=True;TrustServerCertificate=False' "$env_file" ||
       grep -Fq 'TrustServerCertificate=True' "$env_file"; then
        fail "wizard-external-sql-tls" "$shell_name"
    fi
    if ! grep -Fq "exec -T nginx-gateway wget -q -O - --header 'Host: idp.fixture.invalid' http://idp-service/health/ready" "$fixture/output.log"; then
        fail "wizard-readiness-host" "$shell_name/gateway"
    fi
}

assert_external_postgres_ca_output() {
    local shell_name="$1"
    local fixture="$2"
    local env_file="$fixture/.env"

    if (( WIZARD_STATUS != 0 )) ||
       ! grep -Fq 'Ssl Mode=VerifyFull;Root Certificate=/app/certs/fixture-ca.pem' "$env_file" ||
       grep -Eq 'Root Certificate=[A-Za-z]:|Root Certificate=.*\\\\' "$env_file"; then
        fail "wizard-external-postgres-tls" "$shell_name"
    fi
}

assert_wizard_rejection() {
    local shell_name="$1"
    local fixture="$2"

    if (( WIZARD_STATUS == 0 )) || [[ -e "$fixture/.env" ]]; then
        fail "wizard-external-tls-rejection" "$shell_name"
    fi
}

assert_wizard_decline_preserves_existing_env() {
    local shell_name="$1"
    local fixture="$2"
    local sentinel="OPAQUE_EXISTING_ENV_SENTINEL"

    printf 'existing=%s\r\nsecond=line\n' "$sentinel" >"$fixture/.env"
    cp "$fixture/.env" "$fixture/original.env"
    run_wizard "$shell_name" "$fixture" "n"
    if (( WIZARD_STATUS != 0 )) || ! cmp -s "$fixture/original.env" "$fixture/.env" ||
       grep -Fq "$sentinel" "$fixture/output.log"; then
        fail "wizard-existing-env-preservation" "$shell_name"
    fi
}

assert_wizard_confirmed_overwrite_backs_up() {
    local shell_name="$1"
    local fixture="$2"
    local input="$3"
    local backup_file

    printf '%s\n' 'previous=BACKUP_SENTINEL' >"$fixture/.env"
    cp "$fixture/.env" "$fixture/original.env"
    run_wizard "$shell_name" "$fixture" $'y\n'"$input"
    backup_file=$(find "$fixture" -maxdepth 1 -type f -name '.env.backup.*' -print -quit)
    if (( WIZARD_STATUS != 0 )) || [[ -z "$backup_file" ]] || ! cmp -s "$fixture/original.env" "$backup_file"; then
        fail "wizard-confirmed-overwrite-backup" "$shell_name"
    fi
}

assert_internal_docker_output() {
    local shell_name="$1"
    local fixture="$2"
    local env_file="$fixture/.env"

    if (( WIZARD_STATUS != 0 )) ||
       ! tr -d '\r' <"$env_file" | grep -Eq "^ConnectionStrings__SqlServerConnection='Server=mssql-service;Database=hybridauth_idp;User Id=sa;Password=[^;']+;Encrypt=True;TrustServerCertificate=True'$" ||
       ! tr -d '\r' <"$env_file" | grep -Eq "^ConnectionStrings__PostgreSqlConnection='Host=postgres-service;Port=5432;Database=hybridauth_idp;Username=user;Password=[^;']+'$"; then
        fail "wizard-internal-docker-compatibility" "$shell_name"
    fi
    if ! grep -Fq "exec -T nginx-service wget -q -O - --header 'Host: idp.fixture.invalid' http://idp-service/health/ready" "$fixture/output.log"; then
        fail "wizard-readiness-host" "$shell_name/nginx"
    fi
}

wizard_sql_input=$'4\n\n192.0.2.10\n1\nsql.fixture.invalid,1433\nfixture_db\nfixture_user\nfixture-password_123!\n1\n192.0.2.20\n\n\n\n\n\n\n\n\nhttps://idp.fixture.invalid/'
wizard_postgres_ca_input=$'4\n\n192.0.2.10\n2\npostgres.fixture.invalid\n5432\nfixture_db\nfixture_user\nfixture-password_123!\n2\nfixture-ca.pem\n1\n192.0.2.20\n\n\n\n\n\n\n\n\nhttps://idp.fixture.invalid/'
wizard_postgres_invalid_ca_input=$'4\n\n192.0.2.10\n2\npostgres.fixture.invalid\n5432\nfixture_db\nfixture_user\nfixture-password_123!\n2\n../unsafe.crt'
wizard_internal_input=$'1\n1\n1\n192.0.2.20\n\n\n\n\n\n\n\n\nhttps://idp.fixture.invalid/'

for shell_name in bash powershell; do
    create_wizard_fixture "$shell_name-external-sql"
    run_wizard "$shell_name" "$WIZARD_FIXTURE" "$wizard_sql_input"
    assert_external_sql_output "$shell_name" "$WIZARD_FIXTURE"

    create_wizard_fixture "$shell_name-external-postgres-ca"
    mkdir -p "$WIZARD_FIXTURE/certs"
    printf '%s\n' 'fixture-only-ca-material' >"$WIZARD_FIXTURE/certs/fixture-ca.pem"
    run_wizard "$shell_name" "$WIZARD_FIXTURE" "$wizard_postgres_ca_input"
    assert_external_postgres_ca_output "$shell_name" "$WIZARD_FIXTURE"

    create_wizard_fixture "$shell_name-external-postgres-invalid-ca"
    run_wizard "$shell_name" "$WIZARD_FIXTURE" "$wizard_postgres_invalid_ca_input"
    assert_wizard_rejection "$shell_name" "$WIZARD_FIXTURE"

    create_wizard_fixture "$shell_name-decline-existing-env"
    assert_wizard_decline_preserves_existing_env "$shell_name" "$WIZARD_FIXTURE"

    create_wizard_fixture "$shell_name-confirmed-overwrite"
    assert_wizard_confirmed_overwrite_backs_up "$shell_name" "$WIZARD_FIXTURE" "$wizard_sql_input"

    create_wizard_fixture "$shell_name-internal-docker"
    run_wizard "$shell_name" "$WIZARD_FIXTURE" "$wizard_internal_input"
    assert_internal_docker_output "$shell_name" "$WIZARD_FIXTURE"
done

write_env() {
    local output="$1"
    local target="${2:-}"
    local state="${3:-valid}"
    local provider="SqlServer"
    [[ "$target" == "ConnectionStrings__PostgreSqlConnection" ]] && provider="PostgreSql"

    local entries=(
        "DATABASE_PROVIDER=$provider"
        "ConnectionStrings__SqlServerConnection=Server=synthetic.invalid;Database=synthetic;User Id=synthetic;Password=$SENTINEL"
        "ConnectionStrings__PostgreSqlConnection=Host=synthetic.invalid;Database=synthetic;Username=synthetic;Password=$SENTINEL"
        "ConnectionStrings__RedisConnection=redis-service:6379"
        "Redis__Enabled=true"
        "ENCRYPTION_CERT_PASSWORD=$SENTINEL"
        "SIGNING_CERT_PASSWORD=$SENTINEL"
        "MSSQL_SA_PASSWORD=$SENTINEL"
        "POSTGRES_PASSWORD=$SENTINEL"
        "POSTGRES_USER=synthetic"
        "INTERNAL_IP=127.0.0.1"
        "PROXY_HOST_IP=127.0.0.2"
        "ALLOWED_PROXY_IPS=127.0.0.2"
        "Proxy__KnownProxies=127.0.0.2;172.18.0.1"
        "OpenIddict__Issuer=https://idp.synthetic.invalid/"
        "PUBLIC_AUTHORITY=idp.synthetic.invalid"
    )

    : >"$output"
    local entry key
    for entry in "${entries[@]}"; do
        key="${entry%%=*}"
        if [[ "$key" == "$target" && "$state" == "absent" ]]; then
            continue
        elif [[ "$key" == "$target" && "$state" == "empty" ]]; then
            printf '%s=\n' "$key" >>"$output"
        else
            printf '%s\n' "$entry" >>"$output"
        fi
    done
}

database_password_policy_allows_file() {
    local source_file="$1"
    local line key value guard_pattern

    while IFS= read -r line || [[ -n "$line" ]]; do
        line="${line%$'\r'}"
        if [[ "$line" =~ ^[[:space:]]*(MSSQL_SA_PASSWORD|POSTGRES_PASSWORD)[[:space:]]*:[[:space:]]*(.*)$ ]]; then
            key="${BASH_REMATCH[1]}"
            value="${BASH_REMATCH[2]}"
        elif [[ "$line" =~ ^[[:space:]]*-[[:space:]]*(MSSQL_SA_PASSWORD|POSTGRES_PASSWORD)[[:space:]]*=(.*)$ ]]; then
            key="${BASH_REMATCH[1]}"
            value="${BASH_REMATCH[2]}"
        else
            continue
        fi

        value="${value#"${value%%[![:space:]]*}"}"
        value="${value%"${value##*[![:space:]]}"}"
        if [[ "$value" == \"*\" || "$value" == \'*\' ]]; then
            value="${value:1:${#value}-2}"
        fi

        guard_pattern="^\\$\\{${key}(:\\?|\\?)[^}]*\\}$"
        if [[ ! "$value" =~ $guard_pattern ]]; then
            return 1
        fi
    done <"$source_file"

    return 0
}

env_example_sensitive_fields_are_empty() {
    local source_file="$1"
    local key line count

    for key in "${ENV_EXAMPLE_EMPTY_FIELDS[@]}"; do
        count=0
        while IFS= read -r line || [[ -n "$line" ]]; do
            line="${line%$'\r'}"
            if [[ "$line" == "$key="* ]]; then
                count=$((count + 1))
                if [[ "$line" != "$key=" ]]; then
                    return 1
                fi
            fi
        done <"$source_file"
        if (( count != 1 )); then
            return 1
        fi
    done

    return 0
}

write_env_example_policy_fixture() {
    local output="$1"
    local nonempty_key="${2:-}"
    local nonempty_value="${3:-}"
    local key

    : >"$output"
    for key in "${ENV_EXAMPLE_EMPTY_FIELDS[@]}"; do
        if [[ "$key" == "$nonempty_key" ]]; then
            printf '%s=%s\n' "$key" "$nonempty_value" >>"$output"
        else
            printf '%s=\n' "$key" >>"$output"
        fi
    done
}

env_example_fixture_dir="$TMP_DIR/env-example-policy"
mkdir -p "$env_example_fixture_dir"
env_example_fixture_self_check_failed=0
env_example_positive_fixture="$env_example_fixture_dir/positive.env"
write_env_example_policy_fixture "$env_example_positive_fixture"
if ! env_example_sensitive_fields_are_empty "$env_example_positive_fixture"; then
    fail "env-example-policy-self-check" "positive-fixture"
    env_example_fixture_self_check_failed=1
fi
env_example_negative_keys=(
    "ConnectionStrings__SqlServerConnection"
    "ConnectionStrings__PostgreSqlConnection"
)
env_example_negative_values=(
    "Server=sqlserver.invalid;Database=fixture;User Id=fixture;Password=fixture-sqlserver-secret"
    "Host=postgres.invalid;Database=fixture;Username=fixture;Password=fixture-postgres-secret"
)
for index in "${!env_example_negative_keys[@]}"; do
    fixture_file="$env_example_fixture_dir/negative-$index.env"
    fixture_output="$env_example_fixture_dir/negative-$index.out"
    write_env_example_policy_fixture "$fixture_file" \
        "${env_example_negative_keys[$index]}" "${env_example_negative_values[$index]}"
    if env_example_sensitive_fields_are_empty "$fixture_file" >"$fixture_output" 2>&1; then
        fail "env-example-policy-self-check" "negative-fixture-$index"
        env_example_fixture_self_check_failed=1
    elif [[ -s "$fixture_output" ]]; then
        fail "env-example-policy-self-check" "negative-fixture-output-$index"
        env_example_fixture_self_check_failed=1
    fi
done
if (( env_example_fixture_self_check_failed == 0 )); then
    printf '[CHECK] .env.example sensitive field policy fixtures passed\n'
fi

policy_fixture_dir="$TMP_DIR/database-password-policy"
mkdir -p "$policy_fixture_dir"
policy_fixtures=(
    'MSSQL_SA_PASSWORD: bounded-literal'
    'POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:-bounded-default}'
    'MSSQL_SA_PASSWORD: ${MSSQL_SA_PASSWORD-bounded-default}'
    'POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:=bounded-default}'
    'MSSQL_SA_PASSWORD: ${MSSQL_SA_PASSWORD=bounded-default}'
)
policy_self_check_failed=0
for index in "${!policy_fixtures[@]}"; do
    fixture_file="$policy_fixture_dir/negative-$index.yml"
    printf 'services:\n  fixture:\n    environment:\n      %s\n' \
        "${policy_fixtures[$index]}" >"$fixture_file"
    if database_password_policy_allows_file "$fixture_file"; then
        fail "database-password-policy-self-check" "negative-fixture-$index"
        policy_self_check_failed=1
    fi
done
required_guard_fixture="$policy_fixture_dir/required-guards.yml"
printf '%s\n' \
    'services:' \
    '  fixture:' \
    '    environment:' \
    '      MSSQL_SA_PASSWORD: "${MSSQL_SA_PASSWORD:?required}"' \
    '      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD?required}' \
    >"$required_guard_fixture"
if ! database_password_policy_allows_file "$required_guard_fixture"; then
    fail "database-password-policy-self-check" "required-guard-fixture"
    policy_self_check_failed=1
fi
if (( policy_self_check_failed == 0 )); then
    printf '[CHECK] database password policy fixtures passed\n'
fi

if ! env_example_sensitive_fields_are_empty "$DEPLOYMENT_DIR/.env.example"; then
    fail "example-sensitive-fields" "credential-field-not-empty-or-unique"
fi

for nginx_config in nginx/nginx.conf nginx/splithost-gateway.conf; do
    if ! grep -Fq 'proxy_set_header Host ${PUBLIC_AUTHORITY};' \
        "$DEPLOYMENT_DIR/$nginx_config"; then
        fail "fixed-proxy-host" "$nginx_config"
    fi
    if grep -Eq 'proxy_set_header Host[[:space:]]+\$host|X-Forwarded-Host[[:space:]]+\$http_x_forwarded_host' \
        "$DEPLOYMENT_DIR/$nginx_config"; then
        fail "request-derived-proxy-host" "$nginx_config"
    fi
done
if ! grep -Fq 'return 301 https://${PUBLIC_AUTHORITY}$request_uri;' \
    "$DEPLOYMENT_DIR/nginx/nginx.conf"; then
    fail "fixed-redirect-host" "nginx/nginx.conf"
fi
bundled_idp_port=$(sed -nE 's/^[[:space:]]*- ASPNETCORE_URLS=http:\/\/\+:([0-9]+)[[:space:]]*$/\1/p' \
    "$DEPLOYMENT_DIR/docker-compose.nginx.yml")
bundled_upstream_port=$(sed -nE 's/^[[:space:]]*server idp-service:([0-9]+);[[:space:]]*$/\1/p' \
    "$DEPLOYMENT_DIR/nginx/nginx.conf")
if [[ -z "$bundled_idp_port" || "$bundled_idp_port" != "$bundled_upstream_port" ]]; then
    fail "bundled-nginx-upstream-port" "docker-compose.nginx.yml"
fi
for nginx_compose in \
    docker-compose.nginx.yml \
    docker-compose.splithost-nginx.yml \
    docker-compose.splithost-nginx-nodb.yml; do
    if ! grep -Fq '/etc/nginx/templates/nginx.conf.template:ro' \
        "$DEPLOYMENT_DIR/$nginx_compose" ||
       ! grep -Fq 'NGINX_ENVSUBST_FILTER=PUBLIC_AUTHORITY' \
        "$DEPLOYMENT_DIR/$nginx_compose" ||
       ! grep -Fq 'NGINX_ENVSUBST_OUTPUT_DIR=/etc/nginx' \
        "$DEPLOYMENT_DIR/$nginx_compose"; then
        fail "nginx-template-contract" "$nginx_compose"
    fi
done

render_compose() {
    local compose_file="$1"
    local env_file="$2"
    local output="$3"
    shift 3
    IDP_ENV_FILE="$env_file" docker compose \
        --env-file "$env_file" \
        -f "$DEPLOYMENT_DIR/$compose_file" "$@" \
        config --format json >"$output" 2>"$TMP_DIR/render.err"
}

assert_render_contract() {
    local rendered="$1"
    local mode="$2"
    local expected_volumes="$3"
    if [[ "$JSON_READER" == "jq" ]]; then
        if ! jq -e '
            (.services // {}) as $services
            | all(["mssql-service", "postgres-service", "redis-service"][];
                (($services[.] // {}).ports // [] | length) == 0)
        ' <"$rendered" >/dev/null 2>&1; then
            fail "default-data-port" "$mode"
        fi
        if ! jq -e --arg expected "$expected_volumes" '
            (.services // {}) as $services
            | ($expected | split(" "))
            | all(.[];
                split(":") as $pair
                | ($pair[0]) as $service
                | ($pair[1]) as $volume
                | (.volumes // {} | has($volume))
                  and any(($services[$service].volumes // [])[];
                    .type == "volume"
                    and (.source == $volume or (.source | endswith("_" + $volume)))))
        ' <"$rendered" >/dev/null 2>&1; then
            fail "named-volume-retention" "$mode"
        fi
        return
    fi

    local status=0
    "$JSON_READER" -c '
import json, sys
expected = sys.argv[1].split()
model = json.load(sys.stdin)
services = model.get("services", {})
for name in ("mssql-service", "postgres-service", "redis-service"):
    if services.get(name, {}).get("ports"):
        raise SystemExit(10)
volumes = model.get("volumes", {})
for pair in expected:
    service, logical = pair.split(":", 1)
    if logical not in volumes:
        raise SystemExit(11)
    mounts = services.get(service, {}).get("volumes", [])
    if not any(
        mount.get("type") == "volume"
        and (mount.get("source") == logical or mount.get("source", "").endswith("_" + logical))
        for mount in mounts
    ):
        raise SystemExit(12)
' "$expected_volumes" <"$rendered" || status=$?

    if [[ "$status" == "10" ]]; then
        fail "default-data-port" "$mode"
    elif (( status != 0 )); then
        fail "named-volume-retention" "$mode"
    fi
}

for index in "${!COMPOSE_FILES[@]}"; do
    compose_file="${COMPOSE_FILES[$index]}"
    mode="${MODE_NAMES[$index]}"
    if [[ ! -f "$DEPLOYMENT_DIR/$compose_file" ]]; then
        harness_error "matrix compose file missing: $mode"
        continue
    fi

    valid_env="$TMP_DIR/$mode.valid.env"
    rendered="$TMP_DIR/$mode.json"
    write_env "$valid_env"

    direct_project="$TMP_DIR/direct-$mode"
    mkdir -p "$direct_project"
    cp "$DEPLOYMENT_DIR/$compose_file" "$direct_project/$compose_file"
    write_env "$direct_project/.env"
    if ! (
        unset IDP_ENV_FILE
        cd "$direct_project"
        docker compose --env-file .env -f "$compose_file" \
            config --format json >"$direct_project/render.json" 2>"$direct_project/render.err"
    ); then
        fail "direct-compose-compatibility" "$mode"
    fi

    if render_compose "$compose_file" "$valid_env" "$rendered"; then
        assert_render_contract "$rendered" "$mode" "${MODE_VOLUMES[$index]}"
    else
        fail "valid-render" "$mode"
    fi

    while IFS= read -r required; do
        for state in absent empty; do
            invalid_env="$TMP_DIR/$mode.$state.env"
            diagnostic="$TMP_DIR/$mode.$state.err"
            write_env "$invalid_env" "$required" "$state"
            if IDP_ENV_FILE="$invalid_env" docker compose \
                --env-file "$invalid_env" \
                -f "$DEPLOYMENT_DIR/$compose_file" \
                config --format json >"$TMP_DIR/invalid.json" 2>"$diagnostic"; then
                fail "required-input" "$mode/$required/$state"
            elif ! grep -Fq "$required" "$diagnostic"; then
                fail "required-diagnostic" "$mode/$required/$state"
            fi
            if grep -Fq "$SENTINEL" "$diagnostic"; then
                fail "diagnostic-value-disclosure" "$mode/$required/$state"
            fi
        done
    done < <(printf '%s\n' ${MODE_REQUIRED[$index]})

    if ! database_password_policy_allows_file "$DEPLOYMENT_DIR/$compose_file"; then
        fail "database-password-fallback" "$mode"
    fi
done

LOCAL_OVERRIDE="$DEPLOYMENT_DIR/docker-compose.local-ports.yml"
if [[ ! -f "$LOCAL_OVERRIDE" ]]; then
    fail "local-port-override" "file-missing"
else
    local_env="$TMP_DIR/local.env"
    local_render="$TMP_DIR/local.json"
    write_env "$local_env"
    if render_compose "docker-compose.internal.yml" "$local_env" "$local_render" -f "$LOCAL_OVERRIDE"; then
        local_status=0
        if [[ "$JSON_READER" == "jq" ]]; then
            if jq -e '
                (.services // {}) as $services
                | {"mssql-service": 1433, "postgres-service": 5432, "redis-service": 6379}
                  | to_entries
                  | all(.[];
                      ($services[.key].ports // []) as $ports
                      | ($ports | length) == 1
                        and ($ports[0].target == .value)
                        and (($ports[0].published | tonumber) == .value)
                        and ($ports[0].host_ip == "127.0.0.1"))
            ' <"$local_render" >/dev/null 2>&1; then
                :
            else
                local_status=$?
            fi
        else
            "$JSON_READER" -c '
import json, sys
services = json.load(sys.stdin).get("services", {})
expected = {"mssql-service": 1433, "postgres-service": 5432, "redis-service": 6379}
for name, target in expected.items():
    ports = services.get(name, {}).get("ports", [])
    if (
        len(ports) != 1
        or ports[0].get("target") != target
        or int(ports[0].get("published", 0)) != target
    ):
        raise SystemExit(1)
    if ports[0].get("host_ip") != "127.0.0.1":
        raise SystemExit(1)
' <"$local_render" || local_status=$?
        fi
        if (( local_status != 0 )); then
            fail "local-port-override" "unexpected-publication"
        fi
    else
        fail "local-port-override" "render"
    fi
fi

ghcr_env="$TMP_DIR/ghcr.env"
ghcr_render="$TMP_DIR/ghcr.json"
write_env "$ghcr_env"
if IDP_IMAGE="ghcr.invalid/hybrididp:test" render_compose \
    "docker-compose.splithost-nginx-nodb.yml" "$ghcr_env" "$ghcr_render" \
    -f "$DEPLOYMENT_DIR/docker-compose.ghcr-image.yml"; then
    ghcr_status=0
    if [[ "$JSON_READER" == "jq" ]]; then
        if jq -e '
            .services["idp-service"] as $service
            | $service.image == "ghcr.invalid/hybrididp:test"
              and $service.pull_policy == "always"
              and ($service | has("build") | not)
        ' <"$ghcr_render" >/dev/null 2>&1; then
            :
        else
            ghcr_status=$?
        fi
    else
        "$JSON_READER" -c '
import json, sys
service = json.load(sys.stdin)["services"]["idp-service"]
if service.get("image") != "ghcr.invalid/hybrididp:test":
    raise SystemExit(1)
if service.get("pull_policy") != "always":
    raise SystemExit(1)
if service.get("build") is not None:
    raise SystemExit(1)
' <"$ghcr_render" || ghcr_status=$?
    fi
    if (( ghcr_status != 0 )); then
        fail "ghcr-contract" "rendered-override"
    fi
else
    fail "ghcr-contract" "render"
fi
if ! grep -Fq 'IDP_IMAGE:?' "$DEPLOYMENT_DIR/docker-compose.ghcr-image.yml"; then
    fail "ghcr-contract" "required-image"
fi

STUB_BIN="$TMP_DIR/bin"
DOCKER_LOG="$TMP_DIR/docker.log"
mkdir -p "$STUB_BIN"
REAL_DOCKER="$(command -v docker)"
export DOCKER_LOG REAL_DOCKER
cat >"$STUB_BIN/docker" <<'STUB'
#!/usr/bin/env bash
printf 'IDP_IMAGE=%s DATABASE_PROVIDER=%s %s\n' "${IDP_IMAGE:-}" "${DATABASE_PROVIDER:-}" "$*" >>"$DOCKER_LOG"
if [[ " $* " == *" config "* ]]; then
    exec "$REAL_DOCKER" "$@"
fi
if [[ " ${READINESS_SCENARIO:-ready} " == *" early-exit "* ]] &&
   [[ " $* " == *" ps --status exited --services idp-service "* ]]; then
    printf '%s\n' 'idp-service'
elif [[ " ${READINESS_SCENARIO:-ready} " == *" unhealthy "* ]] &&
     [[ " $* " == *" ps --format {{.Health}} idp-service "* ]]; then
    printf '%s\n' 'unhealthy'
elif [[ " $* " == *" exec -T nginx-gateway wget "*" http://idp-service/health/ready "* ]]; then
    header_found=false
    for argument in "$@"; do
        [[ "$argument" == "Host: ${READINESS_EXPECTED_AUTHORITY:-idp.synthetic.invalid}" ]] && header_found=true
    done
    [[ "$header_found" == true ]] || exit 1
    if [[ "${READINESS_SCENARIO:-ready}" != "ready" ]]; then
        exit 1
    fi
elif [[ " $* " == *" run "* ]]; then
    exit "${MIGRATION_EXIT_CODE:-0}"
fi
exit 0
STUB
chmod +x "$STUB_BIN/docker"

cat >"$STUB_BIN/curl" <<'STUB'
#!/usr/bin/env bash
printf '%s\n' "$*" >>"${CURL_LOG:-/dev/null}"
header_found=false
for argument in "$@"; do
    [[ "$argument" == "Host: ${READINESS_EXPECTED_AUTHORITY:-idp.synthetic.invalid}" ]] && header_found=true
done
[[ "$header_found" == true ]] || exit 1
[[ "${READINESS_SCENARIO:-ready}" == "ready" ]]
STUB
chmod +x "$STUB_BIN/curl"

missing_override="$TMP_DIR/no-override.yml"

has_lifecycle_action() {
    grep -Eq '(^| )(pull|build|up|create|run|start)( |$)' "$DOCKER_LOG"
}

run_migration_preflight_case() {
    local name="$1"
    shift
    local status=0

    : >"$DOCKER_LOG"
    PATH="$STUB_BIN:$PATH" bash "$DEPLOYMENT_DIR/migrate-db.sh" "$@" \
        >"$TMP_DIR/migrate-$name.out" 2>&1 || status=$?
    if (( status == 0 )); then
        fail "migrate-preflight" "$name/exit"
    elif has_lifecycle_action; then
        fail "migrate-preflight-order" "$name/lifecycle"
    fi
    if grep -Fq "$SENTINEL" "$TMP_DIR/migrate-$name.out"; then
        fail "migrate-diagnostic-value-disclosure" "$name"
    fi
}

migration_invalid_env="$TMP_DIR/migration-invalid.env"
migration_unsupported_provider_env="$TMP_DIR/migration-unsupported-provider.env"
write_env "$migration_invalid_env" "ENCRYPTION_CERT_PASSWORD" "empty"
write_env "$migration_unsupported_provider_env"
sed -i 's/^DATABASE_PROVIDER=.*/DATABASE_PROVIDER=Unsupported/' "$migration_unsupported_provider_env"
run_migration_preflight_case "missing-confirmation" \
    --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
    --compose "docker-compose.splithost-nginx-nodb.yml" --override "$missing_override" \
    --env-file "$ghcr_env"
run_migration_preflight_case "missing-env" \
    --confirm-backup --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
    --env-file "$TMP_DIR/missing.env"
run_migration_preflight_case "invalid-env" \
    --confirm-backup --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
    --compose "docker-compose.splithost-nginx-nodb.yml" --override "$missing_override" \
    --env-file "$migration_invalid_env"
run_migration_preflight_case "unsupported-provider" \
    --confirm-backup --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
    --env-file "$migration_unsupported_provider_env"
run_migration_preflight_case "floating-image" \
    --confirm-backup --source ghcr --image "ghcr.invalid/hybrididp:latest" \
    --env-file "$ghcr_env"
run_migration_preflight_case "missing-image" \
    --confirm-backup --source ghcr --env-file "$ghcr_env"

run_migration_provider_case() {
    local case_name="$1"
    local env_file="$2"
    local expected_status="${3:-0}"
    local provider="${4:-$case_name}"
    local status=0

    : >"$DOCKER_LOG"
    PATH="$STUB_BIN:$PATH" MIGRATION_EXIT_CODE="$expected_status" \
        bash "$DEPLOYMENT_DIR/migrate-db.sh" \
        --confirm-backup --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
        --compose "docker-compose.splithost-nginx-nodb.yml" --override "$missing_override" \
        --env-file "$env_file" >"$TMP_DIR/migrate-$case_name.out" 2>&1 || status=$?
    if (( status != expected_status )); then
        fail "migrate-exit-propagation" "$case_name/$status"
    fi
    if [[ $(grep -Ec '(^| )run --rm --no-deps idp-service --migrate-only$' "$DOCKER_LOG") -ne 1 ]]; then
        fail "migrate-one-off-command" "$case_name/run-argv"
    elif ! grep -Fq "IDP_IMAGE=ghcr.invalid/hybrididp:1.2.3 DATABASE_PROVIDER=$provider" "$DOCKER_LOG"; then
        fail "migrate-image-provider-contract" "$case_name"
    elif grep -Eq '(^| )(up|start)( |$)' "$DOCKER_LOG"; then
        fail "migrate-no-normal-startup" "$case_name"
    fi
    if grep -Fq "$SENTINEL" "$TMP_DIR/migrate-$case_name.out"; then
        fail "migrate-diagnostic-value-disclosure" "$case_name"
    fi
}

migration_sql_env="$TMP_DIR/migration-sqlserver.env"
migration_postgres_env="$TMP_DIR/migration-postgresql.env"
write_env "$migration_sql_env"
write_env "$migration_postgres_env"
sed -i 's/^DATABASE_PROVIDER=.*/DATABASE_PROVIDER=PostgreSQL/' "$migration_postgres_env"
run_migration_provider_case "SqlServer" "$migration_sql_env"
run_migration_provider_case "PostgreSQL" "$migration_postgres_env"
run_migration_provider_case "SqlServer-failure" "$migration_sql_env" 23 "SqlServer"

for index in "${!COMPOSE_FILES[@]}"; do
    mode="${MODE_NAMES[$index]}"
    compose_file="${COMPOSE_FILES[$index]}"
    invalid_env="$TMP_DIR/$mode.deploy-invalid.env"
    write_env "$invalid_env" "ENCRYPTION_CERT_PASSWORD" "empty"
    : >"$DOCKER_LOG"
    status=0
    PATH="$STUB_BIN:$PATH" bash "$DEPLOYMENT_DIR/deploy-idp.sh" \
        --source local --compose "$compose_file" --override "$missing_override" \
        --env-file "$invalid_env" >"$TMP_DIR/deploy.out" 2>&1 || status=$?
    if (( status == 0 )); then
        fail "deploy-preflight" "$mode/empty"
    elif ! grep -Fq "ENCRYPTION_CERT_PASSWORD" "$TMP_DIR/deploy.out"; then
        fail "deploy-preflight-diagnostic" "$mode/empty"
    fi
    if grep -Eq '(^| )(pull|build|up|create|run)( |$)' "$DOCKER_LOG"; then
        fail "deploy-preflight-order" "$mode"
    fi
    if grep -Fq "$SENTINEL" "$TMP_DIR/deploy.out"; then
        fail "diagnostic-value-disclosure" "$mode/deploy"
    fi
done

: >"$DOCKER_LOG"
status=0
PATH="$STUB_BIN:$PATH" bash "$DEPLOYMENT_DIR/deploy-idp.sh" \
    --source ghcr --image "ghcr.invalid/hybrididp:test" \
    --compose "docker-compose.splithost-nginx-nodb.yml" \
    --override "$missing_override" --env-file "$ghcr_env" \
    >"$TMP_DIR/deploy-valid.out" 2>&1 || status=$?
if (( status != 0 )); then
    fail "deploy-ghcr-order" "valid-exit"
else
    mapfile -t lifecycle < <(awk '
        { for (i = 1; i <= NF; i++) if ($i ~ /^(pull|build|up|create|run|ps)$/) print $i }
    ' "$DOCKER_LOG")
    if [[ "${lifecycle[0]:-} ${lifecycle[1]:-} ${lifecycle[2]:-}" != "pull up ps" ]]; then
        fail "deploy-ghcr-order" "action-sequence"
    elif ! grep -Eq '(^| )up -d --no-build( |$)' "$DOCKER_LOG"; then
        fail "deploy-ghcr-order" "up-flags"
    elif ! grep -Eq '(^| )up -d --no-build idp-service nginx-gateway$' "$DOCKER_LOG"; then
        fail "deploy-gateway-reconcile" "up-services"
    elif ! grep -Eq '(^| )ps idp-service nginx-gateway$' "$DOCKER_LOG"; then
        fail "deploy-gateway-reconcile" "status-services"
    fi
fi

run_deploy_readiness_case() {
    local scenario="$1"
    local expected_category="$2"
    local expected_status="$3"
    local env_file="${4:-$ghcr_env}"
    local expected_authority="${5:-idp.synthetic.invalid}"
    local status=0

    : >"$DOCKER_LOG"
    CURL_LOG="$TMP_DIR/readiness-$scenario.curl.log"
    : >"$CURL_LOG"
    PATH="$STUB_BIN:$PATH" CURL_LOG="$CURL_LOG" READINESS_SCENARIO="$scenario" \
        READINESS_EXPECTED_AUTHORITY="$expected_authority" \
        IDP_READINESS_ATTEMPTS=2 IDP_READINESS_DELAY_SECONDS=0 \
        bash "$DEPLOYMENT_DIR/deploy-idp.sh" \
        --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
        --compose "docker-compose.splithost-nginx-nodb.yml" \
        --override "$missing_override" --env-file "$env_file" \
        >"$TMP_DIR/readiness-$scenario.out" 2>&1 || status=$?
    if (( status != expected_status )); then
        fail "deploy-readiness-$scenario" "exit-$status"
    elif [[ "$expected_status" == "0" ]]; then
        if [[ $(grep -Fc "exec -T nginx-gateway wget -q -O /dev/null --header Host: $expected_authority http://idp-service/health/ready" "$DOCKER_LOG") -ne 1 ]] ||
           [[ -s "$CURL_LOG" ]]; then
            fail "deploy-readiness-success" "gateway-health-surface"
        fi
    elif ! grep -Fq "Category: $expected_category." "$TMP_DIR/readiness-$scenario.out"; then
        fail "deploy-readiness-$scenario" "category"
    fi
    if grep -Fq "$SENTINEL" "$TMP_DIR/readiness-$scenario.out"; then
        fail "deploy-readiness-secret-output" "$scenario"
    fi
}

run_deploy_readiness_case "ready" "" 0
run_deploy_readiness_case "timeout" "timeout" 1
run_deploy_readiness_case "unhealthy" "unhealthy" 1
run_deploy_readiness_case "early-exit" "service-exited" 1

quoted_authority_env="$TMP_DIR/quoted-authority.env"
write_env "$quoted_authority_env"
sed -i "s|^OpenIddict__Issuer=.*|OpenIddict__Issuer='https://idp.synthetic.invalid:8443/'|; s/^PUBLIC_AUTHORITY=.*/PUBLIC_AUTHORITY='idp.synthetic.invalid:8443'/" "$quoted_authority_env"
run_deploy_readiness_case "ready" "" 0 "$quoted_authority_env" "idp.synthetic.invalid:8443"

run_internal_readiness_case() {
    local env_file="$TMP_DIR/internal-no-internal-ip.env"
    local status=0

    write_env "$env_file"
    sed -i '/^INTERNAL_IP=/d' "$env_file"
    : >"$DOCKER_LOG"
    CURL_LOG="$TMP_DIR/readiness-internal.curl.log"
    : >"$CURL_LOG"
    PATH="$STUB_BIN:$PATH" CURL_LOG="$CURL_LOG" READINESS_SCENARIO="ready" \
        IDP_READINESS_ATTEMPTS=2 IDP_READINESS_DELAY_SECONDS=0 \
        bash "$DEPLOYMENT_DIR/deploy-idp.sh" \
        --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
        --compose "docker-compose.internal.yml" --override "$missing_override" \
        --env-file "$env_file" >"$TMP_DIR/readiness-internal.out" 2>&1 || status=$?
    if (( status != 0 )); then
        fail "deploy-readiness-internal" "exit-$status"
    elif [[ $(wc -l <"$CURL_LOG") -ne 1 ]] ||
         ! grep -Fq 'http://127.0.0.1:8080/health/ready' "$CURL_LOG" ||
         ! grep -Fq -- '--header Host: idp.synthetic.invalid' "$CURL_LOG" ||
         grep -Fq 'exec -T nginx-gateway' "$DOCKER_LOG"; then
        fail "deploy-readiness-internal" "fallback-health-surface"
    fi
    if grep -Fq "$SENTINEL" "$TMP_DIR/readiness-internal.out"; then
        fail "deploy-readiness-secret-output" "internal"
    fi
}

run_internal_readiness_case

run_split_host_direct_readiness_case() {
    local env_file="$TMP_DIR/splithost-specific-internal-ip.env"
    local selected_internal_ip="198.51.100.20"
    local status=0

    write_env "$env_file"
    sed -i "s/^INTERNAL_IP=.*/INTERNAL_IP=$selected_internal_ip/" "$env_file"
    sed -i 's|^OpenIddict__Issuer=.*|OpenIddict__Issuer="https://idp.synthetic.invalid:8443/"|; s/^PUBLIC_AUTHORITY=.*/PUBLIC_AUTHORITY="idp.synthetic.invalid:8443"/' "$env_file"
    : >"$DOCKER_LOG"
    CURL_LOG="$TMP_DIR/readiness-splithost.curl.log"
    : >"$CURL_LOG"
    PATH="$STUB_BIN:$PATH" CURL_LOG="$CURL_LOG" READINESS_SCENARIO="ready" \
        READINESS_EXPECTED_AUTHORITY="idp.synthetic.invalid:8443" \
        INTERNAL_IP="127.0.0.1" IDP_READINESS_ATTEMPTS=2 IDP_READINESS_DELAY_SECONDS=0 \
        bash "$DEPLOYMENT_DIR/deploy-idp.sh" \
        --source ghcr --image "ghcr.invalid/hybrididp:1.2.3" \
        --compose "docker-compose.splithost.yml" --override "$missing_override" \
        --env-file "$env_file" >"$TMP_DIR/readiness-splithost.out" 2>&1 || status=$?
    if (( status != 0 )); then
        fail "deploy-readiness-splithost" "exit-$status"
    elif [[ $(wc -l <"$CURL_LOG") -ne 1 ]] ||
         ! grep -Fq "http://$selected_internal_ip:8080/health/ready" "$CURL_LOG" ||
         ! grep -Fq -- '--header Host: idp.synthetic.invalid:8443' "$CURL_LOG" ||
         grep -Fq 'http://127.0.0.1:8080/health/ready' "$CURL_LOG" ||
         grep -Fq 'exec -T nginx-gateway' "$DOCKER_LOG"; then
        fail "deploy-readiness-splithost" "env-health-surface"
    fi
    if grep -Fq "$SENTINEL" "$TMP_DIR/readiness-splithost.out" ||
       grep -Fq "$selected_internal_ip" "$TMP_DIR/readiness-splithost.out"; then
        fail "deploy-readiness-output" "splithost"
    fi
}

run_split_host_direct_readiness_case

if (( HARNESS_ERRORS > 0 )); then
    exit 2
fi
if (( FAILURES > 0 )); then
    for contract in "${!FAILURE_COUNTS[@]}"; do
        printf '[FAIL] %s: %d case(s); first=%s\n' \
            "$contract" "${FAILURE_COUNTS[$contract]}" "${FIRST_FAILURE[$contract]}"
    done | sort
    printf '[RESULT] deployment hardening contracts failed: %d\n' "$FAILURES"
    exit 1
fi

printf '[PASS] deployment hardening contracts passed for all production modes\n'
