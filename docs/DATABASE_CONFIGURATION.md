# 🗄️ Database Configuration Guide

> HybridIdP 支援雙資料庫：**Microsoft SQL Server** 與 **PostgreSQL**。本文件說明如何設定、切換、部署資料庫。

內建 PostgreSQL 的小版更新、17 升 19 與回復步驟請見 [PostgreSQL 升級指南](POSTGRESQL_UPGRADE.md)。

## 📋 目錄

API usage policy adds two non-null, false-default columns to `ApiResources`:
`IsUsageOpen` and `IsCatalogVisible`. Both provider migration sources use the
same restricted/private defaults. Existing updates that omit either policy
field preserve its saved value. Apply the selected provider's migration only
through the established operator-controlled deployment process.

Exact scope/resource approval receipts use the existing OpenIddict application
properties JSON under the server-owned `IdpApiScopeUsageApprovals` key; no new
approval table or guessed legacy backfill is required. Existing application
permissions and credentials are retained. Until explicit owner/Admin approval
or an explicit resource opening, legacy API permissions (including samples)
cannot produce new API tokens. Resource ownership/mapping changes can invalidate
the applicable receipt; plan the corresponding explicit reapproval. This source
change does not run a migration or connect to an operational database.

- [🚀 快速開始](#-快速開始)
- [🏗️ 資料庫架構](#-資料庫架構)
- [💻 本地開發環境](#-本地開發環境)
- [🚢 Production 部署](#-production-部署)
- [🔄 Migration 管理](#-migration-管理)
- [🧪 測試資料設定](#-測試資料設定)
- [🌍 遠端資料庫更新 (Remote Update)](#-遠端資料庫更新-remote-update)
- [🔧 故障排除](#-故障排除)

> **⚠️ 重要提醒**: 
> 1. 專案有獨立的 migrations 專案（`Infrastructure.Migrations.SqlServer` 和 `Infrastructure.Migrations.Postgres`）
> 2. 兩個資料庫都使用相同的 `ApplicationDbContext`
> 3. 執行 EF Core 命令時**必須在正確的 migrations 專案目錄**並指定 `--context ApplicationDbContext` 參數

---

## 🚀 快速開始

### 使用 SQL Server (預設)

```powershell
# 1. 啟動 Docker 容器
docker-compose -f docker-compose.dev.yml up -d

# 2. 套用 Migrations（注意：是 Infrastructure.Migrations.SqlServer，不是 Infrastructure）
cd Infrastructure.Migrations.SqlServer
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# 3. 註冊 TestClient (用於 E2E 測試)
Get-Content ..\create-testclient-mssql.sql | docker exec -i hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C

# 4. 啟動應用程式
cd ..\Web.IdP
dotnet run
```

### 使用 PostgreSQL

```powershell
# 1. 啟動 Docker 容器
docker-compose -f docker-compose.dev.yml up -d

# 2. 設定環境變數
$env:DATABASE_PROVIDER="PostgreSQL"

# 3. 套用 Migrations（注意：是 Infrastructure.Migrations.Postgres，不是 Infrastructure）
cd Infrastructure.Migrations.Postgres
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# 4. 註冊 TestClient (用於 E2E 測試)
Get-Content ..\create-testclient.sql | docker exec -i hybrididp-postgres-service-1 psql -U user -d hybridauth_idp

# 5. 啟動應用程式
cd ..\Web.IdP
dotnet run
```

---

## 🏗️ 資料庫架構

### 為什麼支援兩種資料庫？

- **SQL Server**: 企業標準、Windows 生態系統整合、高可用性方案成熟
- **PostgreSQL**: 開源免費、跨平台、雲端友善、成本效益高

### 架構設計原則

1. **Migrations 分離**: 
   - `Infrastructure.Migrations.SqlServer/` - SQL Server 專用
   - `Infrastructure.Migrations.Postgres/` - PostgreSQL 專用
   - 避免 EF Core 偵測衝突

2. **Provider 選擇**: 
   - 環境變數 `DATABASE_PROVIDER` 優先
   - `appsettings.json` 中 `DatabaseProvider` 為後備
   - 預設: `SqlServer`

3. **Connection Strings**:
   - `SqlServerConnection` - SQL Server 連線字串
   - `PostgreSqlConnection` - PostgreSQL 連線字串

### 專案結構

```
HybridIdP/
├── Infrastructure/                    # 核心 DbContext
│   └── ApplicationDbContext.cs
├── Infrastructure.Migrations.SqlServer/  # SQL Server Migrations
│   ├── SqlServerDbContextFactory.cs
│   └── Migrations/
│       └── 20251124061302_InitialCreate.cs
├── Infrastructure.Migrations.Postgres/   # PostgreSQL Migrations
│   ├── PostgresDbContextFactory.cs
│   └── Migrations/
│       └── 20251124073027_InitialCreate.cs
├── Web.IdP/                          # Startup 專案
│   └── Program.cs                    # Provider 選擇邏輯
└── docker-compose.yml                # 本地開發資料庫
```

---

## 💻 本地開發環境

### Docker Compose 設定

The Docker example below uses SQL Server 2022 for development. Choose an
engine version that matches the deployment when validating operator SQL;
a successful run on 2022 does not establish SQL Server 2019 compatibility.
For SQL Server 2019, JSON object checks must use syntax supported by that
engine: the second `ISJSON` type-constraint argument (for example,
`ISJSON(value, OBJECT)`) requires SQL Server 2022. A one-argument `ISJSON`
check alone also accepts arrays and is insufficient when an object is required.
Validate the object shape separately and reject invalid or non-object input.
This guidance is not certification of the entire application on SQL Server 2019.

```yaml
# docker-compose.yml
services:
  # SQL Server (Port 1433)
  mssql-service:
    image: mcr.microsoft.com/mssql/server:2022-latest
    environment:
      - ACCEPT_EULA=Y
      - SA_PASSWORD=YourStrong!Passw0rd
    ports:
      - "1433:1433"
    volumes:
      - mssql-data:/var/opt/mssql

  # PostgreSQL (Port 5432)
  postgres-service:
    image: postgres:17
    environment:
      - POSTGRES_USER=user
      - POSTGRES_PASSWORD=password
      - POSTGRES_DB=hybridauth_idp
    ports:
      - "5432:5432"
    volumes:
      - postgres-data:/var/lib/postgresql/data

  # Redis (Port 6379)
  redis-service:
    image: redis:alpine
    ports:
      - "6379:6379"
```

### 環境變數設定

**方式 1: PowerShell Session**
```powershell
# 使用 SQL Server
$env:DATABASE_PROVIDER="SqlServer"

# 使用 PostgreSQL
$env:DATABASE_PROVIDER="PostgreSQL"
```

**方式 2: appsettings.Development.json**
```json
{
  "DatabaseProvider": "SqlServer",  // 或 "PostgreSQL"
  "ConnectionStrings": {
    "SqlServerConnection": "Server=localhost,1433;Database=hybridauth_idp;User Id=SA;Password=YourStrong!Passw0rd;Encrypt=False;TrustServerCertificate=True",
    "PostgreSqlConnection": "Host=localhost;Port=5432;Database=hybridauth_idp;Username=user;Password=password"
  }
}
```

**方式 3: User Secrets (推薦開發環境)**
```powershell
cd Web.IdP
dotnet user-secrets set "DatabaseProvider" "PostgreSQL"
dotnet user-secrets set "ConnectionStrings:PostgreSqlConnection" "Host=localhost;Port=5432;Database=hybridauth_idp;Username=user;Password=password"
```

---

## 🚢 Production 部署

### 新 External DB 的 TLS 驗證

部署 wizard 只對**新產生的外部資料庫**連線字串強制 TLS server 驗證。SQL Server 使用 `Encrypt=True;TrustServerCertificate=False`。PostgreSQL 使用 `Ssl Mode=VerifyFull`，並要求 operator 明確選擇已信任資料庫 CA 的 container system trust store，或在執行 wizard 前把 CA 檔放入 `deployment/certs`。後者只能使用簡單的 `.crt` 或 `.pem` 檔名，wizard 會輸出 Linux container 路徑 `Root Certificate=/app/certs/<filename>`；不要使用 Windows host path。

這項檢查在寫入新的 `.env` 前失敗關閉，不會變更 internal Docker database 的 service name、networking 或既有 TLS 相容性。既有 deployment 的 operator-managed external connection string 保持不變，wizard 不會解析、正規化或追溯拒絕它；若重新執行時不確認 overwrite，原 `.env` 會保持 byte-for-byte 不變。

### 環境變數設定 (推薦)

**原因:**
- ✅ 不會將敏感資料 commit 到 Git
- ✅ 符合 12-Factor App 原則
- ✅ 支援 Container Orchestration (Kubernetes, Docker Swarm)
- ✅ 易於在 CI/CD 中設定

#### Azure App Service

```bash
# Azure CLI
az webapp config appsettings set \
  --resource-group MyResourceGroup \
  --name MyAppName \
  --settings \
    DATABASE_PROVIDER=SqlServer \
    ConnectionStrings__SqlServerConnection="Server=myserver.database.windows.net;Database=hybridauth_idp;User Id=admin;Password=SecurePassword123!;Encrypt=True"
```

**Azure Portal:**
1. App Service > Configuration > Application Settings
2. 新增:
   - `DATABASE_PROVIDER` = `SqlServer`
   - `ConnectionStrings__SqlServerConnection` = `Server=...`
3. Save > Restart

#### Docker / Docker Compose

```yaml
# docker-compose.production.yml
services:
  web:
    image: hybrididp:latest
    environment:
      - DATABASE_PROVIDER=PostgreSQL
      - ConnectionStrings__PostgreSqlConnection=Host=prod-db;Database=hybridauth_idp;Username=idp_user;Password=${DB_PASSWORD}
    env_file:
      - .env.production  # 敏感資料存放處
```

**.env.production** (不要 commit!)
```bash
DB_PASSWORD=SuperSecureProductionPassword!
```

#### Kubernetes

```yaml
# deployment.yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: hybrididp
spec:
  template:
    spec:
      containers:
      - name: web
        image: hybrididp:latest
        env:
        - name: DATABASE_PROVIDER
          value: "SqlServer"
        - name: ConnectionStrings__SqlServerConnection
          valueFrom:
            secretKeyRef:
              name: db-secret
              key: connection-string
---
apiVersion: v1
kind: Secret
metadata:
  name: db-secret
type: Opaque
stringData:
  connection-string: "Server=prod-sql;Database=hybridauth_idp;User Id=sa;Password=ProductionPassword!"
```

**建立 Secret:**
```bash
kubectl create secret generic db-secret \
  --from-literal=connection-string="Server=prod-sql;Database=hybridauth_idp;User Id=sa;Password=ProductionPassword!"
```

#### Linux Systemd Service

```ini
# /etc/systemd/system/hybrididp.service
[Unit]
Description=HybridIdP Identity Provider
After=network.target

[Service]
Type=notify
WorkingDirectory=/opt/hybrididp
ExecStart=/usr/bin/dotnet Web.IdP.dll
Environment="ASPNETCORE_ENVIRONMENT=Production"
Environment="DATABASE_PROVIDER=PostgreSQL"
Environment="ConnectionStrings__PostgreSqlConnection=Host=localhost;Database=hybridauth_idp;Username=idp_user;Password=ProductionPassword"
User=hybrididp
Restart=always
RestartSec=10

[Install]
WantedBy=multi-user.target
```

### Azure Key Vault (企業推薦)

**優勢:**
- 🔐 中央化密鑰管理
- 📜 完整審計日誌
- 🔄 密鑰輪換支援
- 🛡️ Managed Identity 整合

**設定步驟:**

1. **安裝套件**
```powershell
cd Web.IdP
dotnet add package Azure.Identity
dotnet add package Azure.Extensions.AspNetCore.Configuration.Secrets
```

2. **修改 Program.cs**
```csharp
// Program.cs (在 var builder = WebApplication.CreateBuilder(args); 之後)
if (builder.Environment.IsProduction())
{
    var keyVaultName = builder.Configuration["KeyVault:Name"];
    var keyVaultUri = new Uri($"https://{keyVaultName}.vault.azure.net/");
    
    builder.Configuration.AddAzureKeyVault(
        keyVaultUri,
        new DefaultAzureCredential());
}
```

3. **Key Vault 設定**
```bash
# 建立 Key Vault
az keyvault create \
  --name MyHybridIdPVault \
  --resource-group MyResourceGroup \
  --location eastus

# 設定 Secrets
az keyvault secret set \
  --vault-name MyHybridIdPVault \
  --name "DATABASE-PROVIDER" \
  --value "SqlServer"

az keyvault secret set \
  --vault-name MyHybridIdPVault \
  --name "ConnectionStrings--SqlServerConnection" \
  --value "Server=myserver.database.windows.net;Database=hybridauth_idp;..."
```

4. **App Service Managed Identity**
```bash
# 啟用 Managed Identity
az webapp identity assign \
  --resource-group MyResourceGroup \
  --name MyAppName

# 授權存取 Key Vault
az keyvault set-policy \
  --name MyHybridIdPVault \
  --object-id <managed-identity-principal-id> \
  --secret-permissions get list
```

5. **appsettings.Production.json**
```json
{
  "KeyVault": {
    "Name": "MyHybridIdPVault"
  }
}
```

### AWS Secrets Manager

```csharp
// 安裝套件
// dotnet add package Amazon.Extensions.Configuration.SystemsManager

if (builder.Environment.IsProduction())
{
    builder.Configuration.AddSystemsManager($"/hybrididp/{builder.Environment.EnvironmentName}");
}
```

**設定 Secrets:**
```bash
aws secretsmanager create-secret \
  --name /hybrididp/Production/DATABASE_PROVIDER \
  --secret-string "SqlServer"

aws secretsmanager create-secret \
  --name /hybrididp/Production/ConnectionStrings__SqlServerConnection \
  --secret-string "Server=prod-rds.amazonaws.com;Database=hybridauth_idp;..."
```

### One-Time First-Administrator Data Safety

The optional operational first-administrator capability is disabled by default and does not require a migration. When explicitly enabled for a genuinely fresh deployment, both SQL Server and PostgreSQL execute the creation of the one initial Admin account and the system-owned completion marker in a serializable, all-or-nothing transaction. Existing or ambiguous identity data fails closed.

Do not reset, delete, or alter database data to reuse this capability, including the completion marker. It is unrelated to the fixed Development/Test privileged administrator fixture and to ordinary post-login administrator management. See [Deployment Guide: One-Time Operational First Administrator](DEPLOYMENT_GUIDE.md#one-time-operational-first-administrator) for the secure operator procedure.

---

### Production Operator-Controlled Schema Migration

For both SQL Server and PostgreSQL production deployments, set
`DatabaseMigration__ApplyOnStartup=false` in `deployment/.env`. Back up the
selected database, run `deployment/migrate-db.sh --confirm-backup` with that
environment file and the exact pinned release image, verify success, then
deploy the same image and wait for readiness. The detailed command sequence is
in [Deployment Guide: Operator-Controlled Schema Migration](DEPLOYMENT_GUIDE.md#operator-controlled-schema-migration).

`--migrate-only` applies schema changes only. It does not seed data, start an
HTTP listener, or run AD, provider, or credential-migration workflows. With
startup migration disabled, a normal application instance finds pending
migrations and fails before readiness; it must not be used as the migration
runner.

Application-image rollback and database rollback are separate operations. Do
not run EF Core `Down` migrations automatically. Restore the operator backup
only if a schema rollback is truly required.

### Existing Legacy API Account Links (SQL Server)

Schema migration does not convert `AspNetUserLogins` identity authority. The
operator-controlled `deployment/backfill-legacy-proof-links.sql` is a separate,
preview-first data operation for a verified same-subject Legacy-to-Proof
transition. It inserts the approved namespace with the exact existing
`ProviderKey` and `UserId`, retaining Legacy and other provider links, users,
Person records and MFA/Passkey/recovery data. Existing contradictory target
bindings reject the entire operation; an unchanged repeat inserts nothing.

The 1.4.3 reader used `ssoUuid ?? userId`. A row count, GUID format, email or
account name does not prove identity equivalence. The source owner must confirm
the complete selected Legacy cohort before apply; unresolved historical
fallback identifiers cannot be bulk reinterpreted as SSO or profile subjects.
Use the protected working copy, explicit target/database/count checks and
backup/source confirmations described in
[Upgrading Existing Legacy API Accounts](DEPLOYMENT_GUIDE.md#upgrading-existing-legacy-api-accounts).
The script is SQL Server-specific and is not an EF migration or an automatic
startup action. Keep additive links during application rollback.

---

## 🔄 Migration 管理

### 新增 Migration

**SQL Server:**
```powershell
cd Infrastructure.Migrations.SqlServer; dotnet ef migrations add YourMigrationName --startup-project ..\Web.IdP; cd ..
```

**PostgreSQL:**
```powershell
$env:DATABASE_PROVIDER="PostgreSQL"; cd Infrastructure.Migrations.Postgres; dotnet ef migrations add YourMigrationName --startup-project ..\Web.IdP; cd ..; $env:DATABASE_PROVIDER=$null
```

> **重要**: PostgreSQL migrations 需要設定 `DATABASE_PROVIDER` 環境變數，否則會使用預設的 SQL Server 設定。

### 檢查 Migration 狀態

**SQL Server:**
```powershell
cd Infrastructure.Migrations.SqlServer; dotnet ef migrations list --startup-project ..\Web.IdP; cd ..
```

**PostgreSQL:**
```powershell
$env:DATABASE_PROVIDER="PostgreSQL"; cd Infrastructure.Migrations.Postgres; dotnet ef migrations list --startup-project ..\Web.IdP; cd ..; $env:DATABASE_PROVIDER=$null
```

### 套用 Migration

**SQL Server:**
```powershell
cd Infrastructure.Migrations.SqlServer; dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext; cd ..
```

**PostgreSQL:**
```powershell
$env:DATABASE_PROVIDER="PostgreSQL"; cd Infrastructure.Migrations.Postgres; dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext; cd ..; $env:DATABASE_PROVIDER=$null
```

> **注意**: `--context` 參數必須指定，因為 Infrastructure 專案包含兩個 DbContext。

### 重新產生 Migration (清空資料庫)

**SQL Server:**
```powershell
# 1. 刪除舊 Migrations
cd Infrastructure.Migrations.SqlServer
Remove-Item -Recurse Migrations\

# 2. 刪除資料庫 (Docker)
docker exec hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -C -Q "DROP DATABASE hybridauth_idp; CREATE DATABASE hybridauth_idp;"

# 3. 重新產生 Migration
dotnet ef migrations add InitialCreate --startup-project ..\Web.IdP

# 4. 套用 Migration
dotnet ef database update --startup-project ..\Web.IdP

# 5. 註冊 TestClient (E2E 測試用)
Get-Content ..\create-testclient-mssql.sql | docker exec -i hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C
```

**PostgreSQL:**
```powershell
# 1. 刪除舊 Migrations
cd Infrastructure.Migrations.Postgres
Remove-Item -Recurse Migrations\

# 2. 刪除資料庫 (Docker)
docker exec hybrididp-postgres-service-1 psql -U user -d postgres -c "DROP DATABASE hybridauth_idp;"
docker exec hybrididp-postgres-service-1 psql -U user -d postgres -c "CREATE DATABASE hybridauth_idp;"

# 3. 重新產生 Migration
dotnet ef migrations add InitialCreate --startup-project ..\Web.IdP --context ApplicationDbContext

# 4. 套用 Migration
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# 5. 註冊 TestClient (E2E 測試用)
Get-Content ..\create-testclient.sql | docker exec -i hybrididp-postgres-service-1 psql -U user -d hybridauth_idp
```

---

## 🧪 測試資料設定

### E2E 測試所需資料

E2E 測試需要 TestClient OAuth 應用程式註冊。

**SQL Server:**
```powershell
Get-Content create-testclient-mssql.sql | docker exec -i hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C
```

**PostgreSQL:**
```powershell
Get-Content create-testclient.sql | docker exec -i hybrididp-postgres-service-1 psql -U user -d hybridauth_idp
```

**驗證:**
```powershell
# SQL Server
docker exec hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C -Q "SELECT ClientId, DisplayName FROM OpenIddictApplications WHERE ClientId = 'testclient-public'"

# PostgreSQL
docker exec hybrididp-postgres-service-1 psql -U user -d hybridauth_idp -c "SELECT \"ClientId\", \"DisplayName\" FROM \"OpenIddictApplications\" WHERE \"ClientId\" = 'testclient-public'"
```

### 特權測試管理員（需明確選擇加入）

固定的特權測試管理員預設不會建立或更新；缺少或為 `false` 的 `SeedData:PrivilegedTestAdminBootstrap:Enabled` 在任何環境都保持停用。只有在環境名稱完全為 `Development` 或 `Test`，且將 `SeedData:PrivilegedTestAdminBootstrap:Enabled=true`（環境變數：`SeedData__PrivilegedTestAdminBootstrap__Enabled=true`）明確啟用時，才會建立或更新它。

Production、Staging、空白/預設、未知及其他所有環境即使設定為 `true` 也不會受到影響。一般資料初始化與此特權測試管理員選擇加入機制彼此獨立；`Tests.SystemTests/WebIdPServerFixture` 只為其允許的 Development 測試 fixture 明確啟用此選項。

### 執行 E2E 測試

```powershell
# Terminal 1: IdP
cd Web.IdP
dotnet run

# Terminal 2: TestClient
cd TestClient
dotnet run

# Terminal 3: E2E Tests
cd e2e
npm test
```

### 重置測試資料 (reset-database.ps1)

在執行 E2E 測試前，可以使用 `scripts/reset-database.ps1` 腳本將資料庫重置到乾淨狀態：

```powershell
# 只清理資料，保留資料庫結構 (預設)
.\scripts\reset-database.ps1

# 完全重建資料庫 (DROP + CREATE + Migration)
.\scripts\reset-database.ps1 -DropDatabase $true

# 使用 PostgreSQL
.\scripts\reset-database.ps1 -Provider PostgreSQL

# 清理資料但跳過 seeder (快速模式)
.\scripts\reset-database.ps1 -SkipSeeder $true
```

**腳本會執行：**
1. 按 FK 順序清理所有資料表
2. 執行 DataSeeder 重建必要的一般資料（角色、設定等；特權測試管理員仍需上述明確選擇加入）
3. 註冊 TestClient (E2E 測試用)

---

## 🌍 遠端資料庫更新 (Remote Update)

如果您需要對遠端主機（例如 Staging 或 Production 環境）執行資料庫 Migration 更新，可以使用我們提供的自動化腳本。

### 使用 `update-db.ps1` 腳本

位於 `deployment/` 目錄下的 `update-db.ps1` 會設定本次執行所需的環境變數，並呼叫應用程式的 `--migrate-only` 入口。需要 .NET 11 SDK；不需要 Docker、`dotnet-ef`、網站 issuer 或 PFX 憑證。

目前 checkout 決定 migration 版本，連線字串決定目標資料庫。執行前請確認已有可還原的備份，且本機可連線至目標資料庫。腳本只更新 schema，不執行 seed、不啟動網站、不部署或重啟現有 IdP。

**腳本位置:** `deployment/update-db.ps1`

**參數說明:**
- `-Provider`: 資料庫類型 (`SqlServer` 或 `PostgreSQL`)
- `-ConnectionString`: 完整的連線字串

#### 使用範例

從 repository 根目錄執行以下範例。SQL Server 使用 `SqlServer`；PostgreSQL 則將 `$provider` 改為 `PostgreSQL`，並輸入該資料庫的完整連線字串。

```powershell
$provider = 'SqlServer'
$secret = Read-Host 'Database connection string' -AsSecureString
$connection = [System.Net.NetworkCredential]::new('', $secret).Password
try {
    .\deployment\update-db.ps1 -Provider $provider -ConnectionString $connection
} finally {
    Remove-Variable connection, secret
}
```

腳本內部的 `try/finally` 會在成功或失敗時還原原本的 process 環境變數及工作目錄；migration 失敗會拋出錯誤。範例外層的 `finally` 則移除本機連線字串變數的參考。這些清理不會還原資料庫，也不會撤銷已提交的 migration。

Linux／Docker 的 `deployment/migrate-db.sh` 使用 `set -euo pipefail`，migration 容器失敗時會回傳非零 exit code；使用 `bash` 或直接執行，不要以 `source` 載入目前 shell。它只啟動一次性的 schema migration 容器，不重啟現有 IdP。完整參數、固定 image 與備份確認方式請見[部署指南的 schema migration 步驟](DEPLOYMENT_GUIDE.md#operator-controlled-schema-migration)。只做 DB migration 時，成功完成後即可結束，不需要接著部署。

### 手動執行步驟

腳本底層使用以下 schema-only 命令，取代舊的 `dotnet ef database update --startup-project ..\Web.IdP` 執行方式：

```powershell
# 從 Web.IdP 目錄執行；須先設定目標 Provider 與完整連線字串。
dotnet run --no-launch-profile -- --migrate-only
```

手動呼叫須自行管理 `DATABASE_PROVIDER`、所選的 `ConnectionStrings__SqlServerConnection` 或 `ConnectionStrings__PostgreSqlConnection`，以及 Production 環境設定與執行後清理。一般操作請使用上方腳本，讓它負責設定及還原這些值。失敗時先檢查錯誤與 migration history，再決定後續處理。

---

## 🔧 故障排除

### 問題 1: EF Core 偵測到 Pending Model Changes

**症狀:**
```
The model was not created by the same version of EF Core as this tooling...
```

**原因:** 兩個 Migration 專案在同一目錄下，EF Core 掃描到多個 Migration 資料夾。

**解決方案:** ✅ **已實作** - 使用獨立 Migration 專案:
- `Infrastructure.Migrations.SqlServer/`
- `Infrastructure.Migrations.Postgres/`

### 問題 2: TestClient 認證失敗

**症狀:**
```
E2E tests timeout waiting for #Input_Login
OAuth flow fails with "invalid_client"
```

**原因:** `testclient-public` 未在資料庫中註冊。

**解決方案:**
```powershell
# SQL Server
Get-Content create-testclient-mssql.sql | docker exec -i hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C

# PostgreSQL
Get-Content create-testclient.sql | docker exec -i hybrididp-postgres-service-1 psql -U user -d hybridauth_idp
```

### 問題 3: Connection String 錯誤

**症狀:**
```
A network-related or instance-specific error occurred...
could not connect to server: Connection refused
```

**檢查清單:**
1. Docker 容器是否執行?
   ```powershell
   docker ps
  # 應該看到 hybrididp-mssql-service-1 或 hybrididp-postgres-service-1
   ```

2. Port 是否正確?
   - SQL Server: `1433`
   - PostgreSQL: `5432`

3. 連線字串格式正確?
   - SQL Server: `Server=localhost,1433;...`
   - PostgreSQL: `Host=localhost;Port=5432;...`

4. 環境變數是否設定?
   ```powershell
   $env:DATABASE_PROVIDER
   # 應該顯示 "SqlServer" 或 "PostgreSQL"
   ```

### 問題 4: "No migrations were found in assembly" 錯誤

**症狀:**
```
No migrations were found in assembly 'Infrastructure'. 
A migration needs to be added before the database can be updated.
```

**原因 1:** 在錯誤的目錄執行命令（migrations 在 `Infrastructure.Migrations.SqlServer` 或 `Infrastructure.Migrations.Postgres`，不是 `Infrastructure`）

**原因 2:** `IDesignTimeDbContextFactory` 沒有正確設定 `MigrationsAssembly`（已在 Infrastructure\DesignTime\ApplicationDbContextFactory.cs 中修正）

**解決方案:**
```powershell
# ❌ 錯誤 1 - 在 Infrastructure 目錄執行
cd Infrastructure
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# ❌ 錯誤 2 - 缺少 --context 參數
dotnet ef database update --startup-project ..\Web.IdP

# ✅ 正確方式 1 - 切換到正確的 migrations 專案目錄
cd Infrastructure.Migrations.SqlServer
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# ✅ 正確方式 2 - 使用 --project 參數指定 migrations 專案
cd .
dotnet ef database update --project Infrastructure.Migrations.SqlServer --startup-project Web.IdP --context ApplicationDbContext

# PostgreSQL 同理
cd Infrastructure.Migrations.Postgres
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext
```

**記憶要點:**
- 必須在 `Infrastructure.Migrations.SqlServer` 或 `Infrastructure.Migrations.Postgres` 目錄
- **不是** `Infrastructure` 目錄
- 或使用 `--project` 參數明確指定 migrations 專案

> **重要**: 所有 EF Core 命令都必須：
> 1. 在正確的 migrations 專案目錄執行（`Infrastructure.Migrations.SqlServer` 或 `Infrastructure.Migrations.Postgres`）
> 2. 加上 `--context ApplicationDbContext` 參數（兩個資料庫都用相同的 context 名稱）
> 
> **範例:**
> - `dotnet ef migrations add YourMigration --startup-project ..\Web.IdP --context ApplicationDbContext`
> - `dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext`
> - `dotnet ef migrations list --startup-project ..\Web.IdP --context ApplicationDbContext`

### 問題 5: Migration 套用失敗

**症狀:**
```
Build failed with 1 error(s).
Could not execute because the specified command or file was not found.
```

**解決方案:**
```powershell
# 確保在正確的目錄
cd Infrastructure.Migrations.SqlServer  # 或 Postgres

# 確保專案可建置
dotnet build

# 確保 EF Core CLI 已安裝
dotnet tool install --global dotnet-ef
dotnet tool update --global dotnet-ef

# 重試 Migration (記得加 --context)
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext
```

### 問題 6: SQL Server QUOTED_IDENTIFIER 錯誤

**症狀:**
```
INSERT failed because the following SET options have incorrect settings: 'QUOTED_IDENTIFIER'
```

**解決方案:** ✅ **已實作** - `create-testclient-mssql.sql` 包含:
```sql
SET QUOTED_IDENTIFIER ON;
GO
```

### 問題 7: Git Clone 後舊資料庫與新 Migrations 不同步

**情境描述:**

當您重新 `git clone` 專案到新環境，但 Docker 容器中的舊資料庫仍然存在時，執行 `dotnet ef database update` 可能會遇到以下問題:

1. **Migration 歷史不一致**：舊資料庫的 `__EFMigrationsHistory` 表可能與新程式碼的 migrations 不一致
2. **Schema 不匹配**：資料庫結構可能與最新的程式碼不符
3. **測試資料過期**：舊的測試資料（如 TestClient）可能與新程式碼不相容

**症狀:**
```
The model for context 'ApplicationDbContext' has pending changes...
There is already an object named 'AspNetUsers' in the database
The database is already up to date
No migrations were applied. The database is already up to date.
```

**解決方案：選擇以下任一方法**

#### 方法 1: 完全重置資料庫 (推薦 - 最乾淨)

這會刪除所有舊資料，從頭開始建立資料庫。

**SQL Server:**
```powershell
# 1. 停止應用程式（如果正在執行）
# Ctrl+C 終止 dotnet run

# 2. 刪除並重建資料庫
docker exec hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -C -Q "DROP DATABASE IF EXISTS hybridauth_idp; CREATE DATABASE hybridauth_idp;"

# 3. 切換到正確的 migrations 專案目錄
cd Infrastructure.Migrations.SqlServer

# 4. 重新套用所有 migrations
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# 5. 註冊 TestClient（E2E 測試需要）
cd ..
Get-Content create-testclient-mssql.sql | docker exec -i hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C

# 6. 重新啟動應用程式
cd Web.IdP
dotnet run
```

**PostgreSQL:**
```powershell
# 1. 停止應用程式（如果正在執行）
# Ctrl+C 終止 dotnet run

# 2. 刪除並重建資料庫
docker exec hybrididp-postgres-service-1 psql -U user -d postgres -c "DROP DATABASE IF EXISTS hybridauth_idp;"
docker exec hybrididp-postgres-service-1 psql -U user -d postgres -c "CREATE DATABASE hybridauth_idp;"

# 3. 切換到正確的 migrations 專案目錄
cd Infrastructure.Migrations.Postgres

# 4. 重新套用所有 migrations
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# 5. 註冊 TestClient（E2E 測試需要）
cd ..
Get-Content create-testclient.sql | docker exec -i hybrididp-postgres-service-1 psql -U user -d hybridauth_idp

# 6. 重新啟動應用程式
cd Web.IdP
dotnet run
```

#### 方法 2: 強制同步 Migration 歷史記錄

如果您想保留現有資料（例如測試用戶），可以強制將 migration 歷史標記為「已套用」，而不實際執行 SQL。

**警告:** 只有當您確定資料庫結構已經與最新程式碼一致時才使用此方法！

```powershell
# SQL Server
cd Infrastructure.Migrations.SqlServer

# 查看哪些 migrations 尚未套用
dotnet ef migrations list --startup-project ..\Web.IdP --context ApplicationDbContext

# 如果顯示「Pending」的 migration，但您確定資料庫已經是最新的
# 可以手動在資料庫中插入 migration 記錄（⚠️ 高風險操作）
docker exec hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C -Q "INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('20251124061302_InitialCreate', '9.0.0')"

# PostgreSQL 同理
docker exec hybrididp-postgres-service-1 psql -U user -d hybridauth_idp -c "INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ('20251124073027_InitialCreate', '9.0.0')"
```

#### 方法 3: 建立全新的資料庫（使用不同名稱）

如果您想保留舊資料庫作為參考，可以建立新的資料庫：

```powershell
# 修改 appsettings.Development.json 或設定環境變數
# SQL Server
$env:ConnectionStrings__SqlServerConnection = "Server=localhost,1433;Database=hybridauth_idp_new;User Id=SA;Password=YourStrong!Passw0rd;Encrypt=False;TrustServerCertificate=True"

# PostgreSQL
$env:ConnectionStrings__PostgreSqlConnection = "Host=localhost;Port=5432;Database=hybridauth_idp_new;Username=user;Password=password"

# 然後按照正常流程套用 migrations
cd Infrastructure.Migrations.SqlServer  # 或 Postgres
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext
```

**最佳實務建議:**

1. **開發環境**：建議使用**方法 1 (完全重置)**，確保每次都有乾淨的環境
2. **保留測試資料**：如果需要保留特定測試資料，考慮將資料匯出成 SQL script，重置後再匯入
3. **Docker Volume 管理**：如果經常遇到此問題，可以在 `docker-compose down` 時加上 `-v` 參數刪除 volumes:
   ```powershell
   docker-compose down -v  # 刪除所有 volumes，包括資料庫資料
   docker-compose up -d    # 重新建立全新環境
   ```
4. **檢查 Migration 歷史**：每次 clone 後先執行 `dotnet ef migrations list` 確認狀態

**驗證資料庫已正確更新:**
```powershell
# SQL Server - 檢查 migrations 歷史
docker exec hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C -Q "SELECT * FROM __EFMigrationsHistory"

# PostgreSQL - 檢查 migrations 歷史
docker exec hybrididp-postgres-service-1 psql -U user -d hybridauth_idp -c "SELECT * FROM \"__EFMigrationsHistory\""

# 僅在允許的 Development 或 Test 環境明確啟用特權測試管理員 bootstrap 後，檢查該帳號是否存在
# SQL Server
docker exec hybrididp-mssql-service-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U SA -P 'YourStrong!Passw0rd' -d hybridauth_idp -C -Q "SELECT Email FROM AspNetUsers WHERE Email = 'admin@hybridauth.local'"

# PostgreSQL
docker exec hybrididp-postgres-service-1 psql -U user -d hybridauth_idp -c "SELECT \"Email\" FROM \"AspNetUsers\" WHERE \"Email\" = 'admin@hybridauth.local'"
```

### 問題 8: PostgreSQL "operator does not exist: character varying = uuid"

**情境描述:**

當在 PostgreSQL 上執行 migrations 時，可能會遇到類型比較錯誤。

**症狀:**
```
42883: operator does not exist: character varying = uuid
POSITION: 118
WHERE "Name" IN ('openid', 'profile', 'email',
FROM "OpenIddictScopes"
```

**原因:**

PostgreSQL migrations 中存在類型不匹配：
- 某些表（如 `ScopeExtensions.ScopeId`, `ScopeClaim.ScopeId`）使用 `character varying`（字串）
- `OpenIddictScopes.Id` 使用 `uuid` 類型
- PostgreSQL 無法直接比較這兩種類型

**解決方案:**

此問題已在 migration 檔案中修復。如果您遇到此問題，請確保：

1. **確認 migration 檔案已包含類型轉換**：
   ```powershell
   # 檢查 20251205140958_AddIsPublicToScopeExtension.cs
   code Infrastructure.Migrations.Postgres\Migrations\20251205140958_AddIsPublicToScopeExtension.cs
   ```

2. **SQL 查詢應包含 CAST**：
   ```sql
   WHERE "ScopeId" IN (
       SELECT CAST("Id" AS TEXT)  -- 必須有這個 CAST
       FROM "OpenIddictScopes" 
       WHERE "Name" IN ('openid', 'profile', 'email', 'roles')
   );
   ```

3. **如果問題仍然存在，手動修復**：
   - 編輯 migration 檔案
   - 在所有將 UUID 與 VARCHAR 比較的地方添加 `CAST("Id" AS TEXT)`
   - 重新套用 migrations

4. **完全重置並重新套用**：
   ```powershell
   # 刪除並重建資料庫
   docker exec hybrididp-postgres-service-1 psql -U user -d postgres -c "DROP DATABASE IF EXISTS hybridauth_idp;"
   docker exec hybrididp-postgres-service-1 psql -U user -d postgres -c "CREATE DATABASE hybridauth_idp;"
   
   # 設定環境變數並套用所有 migrations
   cd Infrastructure.Migrations.Postgres
   $env:DATABASE_PROVIDER="PostgreSQL"
   dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext
   ```

**預防措施:**

未來在建立新的 migrations 時，如果需要比較 `OpenIddictScopes.Id` 與字串欄位：
- 始終使用 `CAST("Id" AS TEXT)` 進行類型轉換
- 或考慮將相關外鍵欄位改為 `uuid` 類型（需要重新設計 schema）

---

## 📊 性能考量

### 索引策略

兩種資料庫都使用相同的 EF Core 配置，OpenIddict 會自動建立所需索引:
- `OpenIddictApplications.ClientId` (唯一索引)
- `OpenIddictAuthorizations.Subject + ClientId`
- `AspNetUsers.Email` (唯一索引)
- `AspNetUsers.NormalizedEmail`

### Connection Pooling

**SQL Server:**
```json
"SqlServerConnection": "Server=...;Max Pool Size=100;Min Pool Size=5;..."
```

**PostgreSQL:**
```json
"PostgreSqlConnection": "Host=...;Maximum Pool Size=100;Minimum Pool Size=5;..."
```

### Production 建議

1. **使用 Connection Pooling** (預設已啟用)
2. **設定適當的 Timeout**:
   - Command Timeout: 30 秒
   - Connection Timeout: 15 秒
3. **監控 Connection Pool**:
   - Azure: Application Insights
   - AWS: CloudWatch
   - Self-hosted: Prometheus + Grafana

---

## 📝 快速參考命令

### Client ownership migration

`BindClientOwnershipToApplication` adds nullable `ClientOwnerships.ApplicationId`
for the immutable OpenIddict application key. New delegated clients bind this key
atomically with creation. Client ID changes and reuse do not transfer ownership.
`ClientId` in an ownership row is retained only as an operator reference.

Existing rows remain unbound and grant no delegated access after migration.
Do not backfill them by joining the current ClientId: historic renames/reuse can
make that join assign another person's client. An administrator must verify the
application key and Person against independent creation/audit evidence, then
explicitly bind the verified row to that key (one owner per application). Leave
ambiguous rows unbound and use the administrator workflow for those clients.
Review this requirement before deployment. No production migration or owner
assignment is performed by the local security fix. Rolling back the application
requires the migration/restore policy above; `Down` cannot safely reconstruct
the former unique ClientId index when identifiers have been reused.

### Passkey retirement migration

Factor removal uses the existing `DisabledAtUtc`, Identity `ConcurrencyStamp`,
`LastTotpValidatedWindow` and recovery-code storage; it adds no schema migration.
Dependent passkey retirements and factor changes share the user update's save
boundary. One-time proof conflicts discard failed tracked user/token state so
later writes cannot persist a rejected consumption.

`AddPasskeyDisabledAtUtc` adds nullable `UserCredentials.DisabledAtUtc` in both
provider migration projects. Null means active; a UTC timestamp means retired.
The migration leaves existing credentials active and contains no bulk data
update. The application treats this field as a concurrency token so retirement
during assertion verification prevents its usage update from committing.

Before an operator retires selected credentials, back up the database, confirm
another usable sign-in method for each affected user, apply the schema migration,
and run only application versions that honor this field on every instance.
Use an explicit reviewed credential ID and user ID inventory; never infer
retirement from date, authenticator model, or credential type. Retire rows by
setting the timestamp, retain their records, and leave newly registered keys
active. A stored external-login binding alone does not prove usable sign-in.

Old application versions ignore retirement. Rolling back to an old binary or
dropping the column can therefore allow retired keys to authenticate again.
Do not use the migration's `Down` as an operational reactivation procedure.
Registration creates a new credential; it does not clear retirement timestamps.

### SQL Server 常用命令

```powershell
# 檢查當前目錄
pwd

# ⚠️ 重要：必須切換到 Infrastructure.Migrations.SqlServer 目錄（不是 Infrastructure）
cd .\Infrastructure.Migrations.SqlServer

# 列出 migrations（驗證設定正確）
dotnet ef migrations list --startup-project ..\Web.IdP --context ApplicationDbContext

# 套用 migrations
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# 或者從專案根目錄執行（使用 --project 參數）
# cd .
# dotnet ef database update --project Infrastructure.Migrations.SqlServer --startup-project Web.IdP --context ApplicationDbContext

# 建立新 migration
dotnet ef migrations add MigrationName --startup-project ..\Web.IdP --context ApplicationDbContext

# 列出所有 migrations
dotnet ef migrations list --startup-project ..\Web.IdP --context ApplicationDbContext

# 移除最後一個 migration
dotnet ef migrations remove --startup-project ..\Web.IdP --context ApplicationDbContext

# 回滾到指定 migration
dotnet ef database update PreviousMigrationName --startup-project ..\Web.IdP --context ApplicationDbContext

# 重置資料庫（移除所有 migrations）
dotnet ef database update 0 --startup-project ..\Web.IdP --context ApplicationDbContext
```

### PostgreSQL 常用命令

```powershell
# 檢查當前目錄
pwd

# ⚠️ 重要：必須切換到 Infrastructure.Migrations.Postgres 目錄（不是 Infrastructure）
cd .\Infrastructure.Migrations.Postgres

# 列出 migrations（驗證設定正確）
dotnet ef migrations list --startup-project ..\Web.IdP --context ApplicationDbContext

# 套用 migrations（注意：PostgreSQL 也是用 ApplicationDbContext，不是 ApplicationDbContext）
dotnet ef database update --startup-project ..\Web.IdP --context ApplicationDbContext

# 或者從專案根目錄執行（使用 --project 參數）
# cd .
# dotnet ef database update --project Infrastructure.Migrations.Postgres --startup-project Web.IdP --context ApplicationDbContext

# 建立新 migration
dotnet ef migrations add MigrationName --startup-project ..\Web.IdP --context ApplicationDbContext

# 列出所有 migrations
dotnet ef migrations list --startup-project ..\Web.IdP --context ApplicationDbContext

# 移除最後一個 migration
dotnet ef migrations remove --startup-project ..\Web.IdP --context ApplicationDbContext

# 回滾到指定 migration
dotnet ef database update PreviousMigrationName --startup-project ..\Web.IdP --context ApplicationDbContext

# 重置資料庫（移除所有 migrations）
dotnet ef database update 0 --startup-project ..\Web.IdP --context ApplicationDbContext
```

### 記憶口訣

**所有 EF Core 命令都要加 `--context`！**

- SQL Server → `--context ApplicationDbContext`
- PostgreSQL → `--context ApplicationDbContext`

---

## 🔗 相關文件

- [DEVELOPMENT_GUIDE.md](./DEVELOPMENT_GUIDE.md) - 開發工作流程
- [PROJECT_STATUS.md](./archive/historical/PROJECT_STATUS.md) - 專案進度 (archived)
- [ARCHITECTURE.md](./ARCHITECTURE.md) - 架構說明

---

**建立時間:** 2025-11-24  
**最後更新:** 2025-12-11  
**維護者:** HybridIdP Team  
**版本:** 1.3

## Native-field authority storage

Editable native mappings add no migration. One system-managed Settings row,
`system.nativeFieldMappings`, stores the full revisioned mapping/fallback JSON
and optional exact-source `UserNamePolicies` array. Missing naming selections
retain canonical-account defaults. Naming selection adds no schema migration.
Only the native-field mapping service may write it; the generic settings API
rejects this key, including database-collation equivalents. A missing row keeps
legacy fixed mappings; an explicitly saved empty array disables those writes.
Mapping saves use a serializable transaction and advance the existing source
policy revisions. Normal native writes check those revisions atomically with
User/Person values; manual preview/apply also binds the mapping configuration.
Existing native authority/fallback migrations below are still prerequisites.

Validated independent Proof logins retain lookup-only source-login metadata in
the existing `AspNetUserTokens` table: `LoginProvider` is `HybridIdP.ProofLogin`,
`Name` is the uppercase SHA256 hex of the exact namespace encoded as UTF-8, and
`Value` is JSON with `ProviderNamespace`, `StableSubject`, and `CanonicalAccount`.
This is not a credential or identity authority. The containing UserId and
embedded tuple must match the selected existing login, and fresh Proof must
match that tuple and account. Application code manages it; browser profile
data and generic settings cannot supply it. Historical username repair is a
separate operator-reviewed private operation, never an application migration
or automatic Email matching procedure.

SQL Server migration `20261020030913_AddNativeFieldAuthority` and PostgreSQL
migration `20261020030931_AddNativeFieldAuthority` add nullable
`AspNetUsers.NativeFieldStateJson` and `Persons.NativeFieldStateJson`, plus
`NativeFieldSourcePolicies` (`Source`, `Paused`, `Revision`). User and Person
field ownership/protection are independent. State JSON is a concurrency token;
native values and protection state are saved together. These migrations contain
no historical data rewrite or inferred source attribution/binding.

`AddFirstNameDisplayNameFallback` adds `FirstNameDisplayNameFallback` (false
for existing rows) and nullable `FirstNameFallbackProviderNamespace` (maximum
200 characters) to that source policy table. SQL Server migration
`20261020091155_AddFirstNameDisplayNameFallback` and PostgreSQL migration
`20261020091320_AddFirstNameDisplayNameFallback` preserve existing pause/revision
state and all native values. Apply the additive schema before activating the
new application; do not drop these columns while the new binary is running.
The Down migration removes only the strategy settings, not names already filled.

Apply the selected provider's migration before activating the updated app using
the existing operator-controlled tools above. Preserve the original environment
and verified backup; application rollback and database rollback remain separate.
See the [configuration and upgrade notes](DEPLOYMENT_GUIDE.md#native-field-policy-configuration-and-upgrade)
for the explicit Stage 1 native opt-in and namespace allowlist requirement.

## Provider Profile and conditional claim storage

Both provider assemblies include `AddProviderProfilesAndClaimConditions`.
The additive nullable columns are `Persons.ProviderProfilesJson`,
`ClaimDefinitions.ProviderProfileSource` and `ClaimDefinitions.ConditionJson`.
Existing rows remain null; no provider values or identity matches are inferred.
Person JSON is an optimistic-concurrency token to avoid losing another source's
snapshot during concurrent refresh. Tuple/account association is checked separately
at projection and after the upstream await. Generate migration sources with the
migration project as both --project and --startup-project; its design-time factory
needs no live database. Applying a migration remains an operator deployment step.
