# HybridIdP 開發指南

## 🎯 簡介與文件結構

本文件旨在提供 HybridAuthIdP 專案的開發規範、工作流程、最佳實踐和實作範本。它整合了原有的 `WORKFLOW.md`、`dev_testing_guide.md` 和 `implementation_guidelines.md`，以提供更集中、高效的資訊查閱體驗。

### 📚 文件結構總覽

```
docs/
├── DEVELOPMENT_GUIDE.md           # 👈 你在這裡 - 開發工作流程、規範、測試指南
├── ARCHITECTURE.md                # 📐 架構決策與技術棧詳解
├── FEATURES.md                    # ✨ 未來增強功能與特定功能整合
├── PROJECT_PROGRESS.md            # ✅ 專案里程碑與已完成摘要
├── TODOS.md                       # 待辦事項與啟用條件
├── README.md                      # 📚 專案總覽與文件快速導航
├── archive/historical/idp_req_details.md # 歷史需求（參考用）
└── examples/                      # 程式碼範例目錄
    └── ...
```

---

## Neutral query implementation and bounded verification

Use the [neutral wire contract and schemas](NEUTRAL_QUERY_CONTRACT.md) for all
six non-login capabilities and the [configuration guide](DEPLOYMENT_GUIDE.md#neutral-non-login-query-configuration)
for actual QuerySources environment keys and the administrator workflow.
The `/Admin/DataSources` UI separates **Data sources and sync -> Sources and queries -> Manage query fields** from
**Data sources and sync -> Field mappings -> Manage field mappings**. Query selections choose
approved lookup inputs; native-field mappings choose supported output properties
and targets. Keep these contracts and their authority checks independent.
**Manual sync -> Choose accounts** directly opens selection, review and preview/apply.
The page requires the local application-cookie IdP Admin and `settings.read`.
Global query and mapping configuration adds `DataSourcesAdministration` to the
existing granular permissions and cookie CSRF checks; approved administrative
M2M retains its existing ceiling. Shared Native source-catalog reads, per-record
policies and query approvals retain their existing gates. General Settings keeps
branding, system, logging, Turnstile and mail; source cards appear below 768px.
Saved source/property changes require fresh review and applicable renewed query
approval; successful sync may invalidate approval for the next query.
Producer-specific setup belongs in optional integration recipes such as
[AuthProxy](integrations/authproxy.md), not in the core query resolver.
`INeutralQueryService` resolves persisted Settings selections and account approval
against deployment ceilings; the capability services retain their own operation
authority. Current real callers support persisted values only. Do not advertise
reserved runtime Proof/directory mappings as selectable functionality.

Existing product test projects cover strict wire correlation, persisted
selection/approval invalidation, actual capability request paths, legacy forms
and authority boundaries. For the focused cross-boundary case, run:

```powershell
dotnet test Tests.Infrastructure.UnitTests/Tests.Infrastructure.UnitTests.csproj --filter FullyQualifiedName~ProfilePreview_ShouldConsumeSavedApprovedQueryAndBlockChangedStoredValueWithoutLegacyFallback
dotnet build HybridAuthIdP.sln
```

The focused test uses SQLite Settings, the real query resolver and Profile
service/client with a captured HTTP handler. It proves approved values reach
the neutral request, read-only preview preserves state, and a changed stored
value blocks another request without falling back. It does not run a real
producer, connected source database or deployed TLS. Preserve existing per-path
tests for Native Profile, Profile, Metadata, Lifecycle, RIV and Password Sync;
do not sum overlapping filtered test runs as distinct coverage. Joint product
E2E, recording and deployment acceptance require their own observed evidence.

### Direct AD manual-sync development setup

The direct source is deployed through `DirectoryNativeProfile` (disabled and
untrusted by default), independently of Stage 1 authentication. Read the
[exact environment keys and protected transport setup](DEPLOYMENT_GUIDE.md#direct-ad-source-for-manual-profile-synchronization)
before enabling it. The root `.env.example` contains defaults and commented input
choices only. Host `dotnet run` uses process environment or local user-secrets;
it does not automatically read that `.env`. Root development Compose only forwards
its explicit environment whitelist: use a private override for the new source keys
and include that override explicitly. Production modes use their selected env_file.

Approve a deployed stored input and exact sAMAccountName semantics; never assume
EmployeeId is populated or alias an absent AD output. Select directory source and
property in the existing query/mapping dialogs. Saving only changes configuration;
manual preview and explicit apply each perform fresh read-only AD lookup. No
next-login AD data sync is scheduled. Existing Stage 1 login/binding, HTTP legacy/v2,
field protections and the separate Proof fallback keep their existing boundaries.
Focused product tests establish bounded behavior; connected AD, rendered recording
and deployment behavior require their own observed evidence.

## 🚀 快速開始（新 Session）

### 1. 閱讀順序

**第一次進入專案:**
1.  `DEVELOPMENT_GUIDE.md` (本文件) - 了解工作流程、規範與測試
2.  `PROJECT_PROGRESS.md` - 了解已完成的部分與下一步要做什麼
3.  `ARCHITECTURE.md` - 學習專案架構與技術棧

**繼續開發時:**
1.  `PROJECT_PROGRESS.md` 與 `TODOS.md` - 確認進度與當前任務
2.  `DEVELOPMENT_GUIDE.md` - 查閱實作範本與測試指南

### 2. 環境啟動檢查清單與正確的啟動順序

在開始開發前，請確保所有必要的服務都已正確啟動。

**✅ 檢查清單**
-   □ PostgreSQL 資料庫運行中
-   □ IdP Backend 運行中
-   □ Vite Dev Server 運行中

**正確的啟動順序**

#### 1. 啟動資料庫（PostgreSQL/SQL Server）與 Redis

推薦使用 Docker Compose 啟動開發環境依賴服務：

```bash
docker compose -f docker-compose.dev.yml up -d
```

Development database, Redis, and Mailpit host ports bind to `127.0.0.1` by
default. Container-to-container service names are unchanged. For intentionally
shared development, set `DEV_DEPENDENCY_BIND_ADDRESS` to the intended host
interface in the invoking environment or local `.env`; `0.0.0.0` publishes on
all IPv4 interfaces. Remove that override to restore loopback binding. Review
`docker compose -f docker-compose.dev.yml config` locally before starting the
stack; its expanded output contains credentials and must not be shared.

或者使用 PowerShell 腳本（僅限 PostgreSQL）：
```powershell
// See docs/examples/development_guide_start_db.ps1.example
```

#### 2. 啟動 IdP 後端（ASP.NET Core）

```powershell
// See docs/examples/development_guide_start_idp_backend.ps1.example
```

**重要提示**:
-   IdP 會啟動在 `https://localhost:7035`
-   Vite **不會**自動啟動（已關閉 AutoRun）

#### 3. 手動啟動 Vite Dev Server

**⚠️ 重要注意事項：**
-   **只能啟動一次**：如果 Vite 已經在運行，**絕對不要**再次執行 `npm run dev`
-   **檢查方法**：查看終端機是否已有 Vite 運行中（顯示 `VITE vX.X.X ready in XXX ms`）
-   **錯誤徵兆**：重複啟動會導致連接埠衝突或 Vite HMR 失效
-   **🚫 禁止執行 `npm run build`**：
    -   開發時**永遠不需要**執行 build 指令
    -   Build 是用於正式環境部署，會覆蓋開發用的檔案
    -   如果誤執行了 build，請重新啟動 Vite dev server

**開啟新的終端機視窗**，執行：

```powershell
// See docs/examples/development_guide_start_vite.ps1.example
```

**驗證**:
-   Vite 應該啟動在 `http://localhost:5173`
-   終端機會顯示：`VITE v5.4.21 ready in XXX ms`
-   瀏覽器 console 應顯示：`[vite] connected`

#### 4. （可選）啟動 TestClient

如果需要測試 OIDC 流程，開啟另一個終端機：

```powershell
// See docs/examples/development_guide_start_testclient.ps1.example
```

-   TestClient 會啟動在 `https://localhost:7001`

### 3. Git 狀態確認

```bash
// See docs/examples/development_guide_git_status.bash.example
```

---

## 🎯 Git Commit 策略：Small Steps (Option A)

### 核心原則

**Philosophy:** Commit early, commit often - 每個邏輯單元一個 commit

### 實作順序

```text
// See docs/examples/idp_req_details_git_commit_strategy_implementation_order.txt.example
```

### Commit Message 格式

```text
// See docs/examples/idp_req_details_git_commit_message_format.txt.example
```

**Types:**
-   `feat`: 新功能
-   `fix`: Bug 修復
-   `test`: 測試
-   `docs`: 文件
-   `refactor`: 重構
-   `style`: 格式化
-   `chore`: 建置工具

**Scopes:**
-   `api`: Backend API
-   `ui`: Frontend UI
-   `auth`: 認證/授權
-   `db`: 資料庫
-   `test`: 測試

**範例:**

```bash
// See docs/examples/idp_req_details_git_commit_examples.bash.example
```

### 每個 Commit 前的檢查清單

-   ✅ 程式碼編譯無錯誤
-   ✅ 相關測試通過
-   ✅ 應用程式可正常運行
-   ✅ 沒有破壞現有功能

---

## 📋 開發工作流程

### Step-by-Step 流程

```text
// See docs/examples/development_guide_step_by_step_workflow.txt.example
```

### API 優先，後端先行

**規則：永遠先完成並測試 API，再開始 UI**

```text
// See docs/examples/development_guide_api_first_rule.txt.example
```

### UI 分層實作

```text
// See docs/examples/development_guide_ui_layered_approach.txt.example
```

### 🔧 Shared UI components — LoadingIndicator (Phase 9.6 ✅)

為了讓整個管理後台在「載入中」狀態顯示一致，我們提供了統一的載入 UI 方案，使用 **藍色 Tailwind spinner** 樣式（`animate-spin rounded-full border-b-2 border-blue-600`）。

**📁 檔案位置：**
- Component: `Web.IdP/ClientApp/src/components/common/LoadingIndicator.vue`
- Directive: `Web.IdP/ClientApp/src/directives/v-loading.js`

**🎨 統一樣式特點：**
- 藍色 spinner (`border-blue-600`)
- 三種尺寸：`sm` (h-8 w-8)、`md` (h-12 w-12)、`lg` (h-16 w-16)
- 支援顯示訊息文字（使用 i18n）
- 提供 `data-testid="loading-indicator"` 用於 E2E 測試

**🔧 註冊方式：**
所有 admin SPA 的 `main.js` 都已註冊 v-loading 指令：

```js
import vLoading from '@/directives/v-loading'
app.directive('loading', vLoading)
```

**📝 使用規範：**
1. **One primary indicator per operation**: choose the smallest readable scope. Use `LoadingPlaceholder` for an initially empty data region, `LoadingIndicator` for inline work, or `v-loading` when an existing content region must be locked. Do not stack them for the same request.
2. **Independent regions**: dashboard stats/health and each settings region own their loading state. Completed regions remain rendered and usable while another region loads. `SettingsApp` resolves permissions before mounting the independent settings regions.
3. **Initial data**: `LoadingPlaceholder.vue` requires a localized `message`; it reserves space with static gray lines and exposes `role="status"`, `aria-live="polite"` and `aria-busy="true"`. Initial dashboard, settings and monitoring data use this placeholder rather than a full-page overlay.
4. **Modal work**: `BaseModal :loading="busy"` owns the shared localized overlay and busy close lock. Keep submit guards, disabled actions and busy labels; do not add a footer spinner for that same operation. Independent list lookups may retain their own indicator. An action-only modal, such as SMTP test, may keep its existing action indicator when it does not pass modal loading.
5. **Audit**: `AuditLogViewer` owns result loading/locking; the outer `AuditApp` does not repeat that indicator. Independent filter/export controls remain usable.
6. **Monitoring refresh**: ActivityDashboard, SecurityMetrics and RealTimeAlerts retain successful data during refresh and show one localized refreshing/previous-results status with Refresh disabled. A failed refresh shows an error and explicitly stale retained data; it cannot imply current Healthy or successful empty/zero results. Initial failure, successful empty and initial loading are distinct states. Refresh retries; a valid SignalR update supplies new successful data and clears the prior HTTP error. Admin health keeps its existing clear-on-refresh behavior and uses the region placeholder, with its refresh button disabled.
7. **Preserve restrictions**: loading presentation does not replace duplicate-submit guards, busy close rules, permissions, authentication, MFA, session or CSRF checks. New visible feedback must exist in both en-US and zh-TW.

**組件用法範例（component-level）：**

```vue
<!-- 小尺寸，帶訊息 -->
<LoadingIndicator v-if="loading" :loading="loading" size="sm" :message="t('loading.message')" />

<!-- 中尺寸（預設） -->
<LoadingIndicator v-if="loading" :loading="loading" :message="t('loading.message')" />
```

### 🔁 v-loading 指令（需要鎖定既有內容時）✅

**用途：** 需要暫停互動的既有內容區域；範圍應限於該操作所屬區塊。

**優勢：**
- 保留頁面內容結構（不破壞布局）
- 一行代碼實現 overlay 效果
- 自動鎖定使用者互動
- 內部使用 `LoadingIndicator` 組件確保視覺一致性

**需要鎖定內容時的用法：**

```vue
<template>
  <div class="max-w-7xl mx-auto"
       v-loading="{ loading: loading, overlay: true, message: t('admin.xxx.loading') }">
    <!-- 頁面內容 -->
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'

const { t } = useI18n()
const loading = ref(true)  // 初次請求開始時即顯示載入狀態

onMounted(async () => {
  // 載入數據...
  loading.value = false
})
</script>
```

**⚠️ 重要注意事項：**
1. **初次請求立即顯示 loading**：初始資料未就緒時使用 placeholder 或其他唯一主要指示；不要將稍後才執行的獨立操作預設為 busy
2. **訊息使用 i18n**：所有顯示文字都應該使用 `t()` 函數翻譯
3. **指令已全域註冊**：所有 admin SPA 的 main.js 都已註冊，無需額外導入

**支援選項：**
- `loading`: boolean - 控制顯示/隱藏
- `overlay`: boolean (預設 true) - 是否使用覆蓋層模式
- `message`: string - 顯示的載入訊息
- `size`: 'sm' | 'md' | 'lg' (預設 'md') - spinner 尺寸

### 🧩 組件級載入 → 使用 LoadingIndicator 組件 ✅

**用途：** 單一組件或局部區域的載入狀態（卡片、表單、小區塊）

**標準用法：**

```vue
<template>
  <div class="component-container">
    <LoadingIndicator v-if="loading" :loading="loading" size="sm" :message="t('component.loading')" />
    
    <div v-else>
      <!-- 組件內容 -->
    </div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import LoadingIndicator from '@/components/common/LoadingIndicator.vue'

const { t } = useI18n()
const loading = ref(true)
</script>
```

**已遷移的組件：**
- ✅ `BrandingSettings.vue`
- ✅ `UserSessions.vue`
- ✅ `UserList.vue`
- ✅ `LoginHistoryDialog.vue`
- ✅ `RoleAssignment.vue`
- ✅ `AuditLogViewer.vue`

**最佳實踐：**
1. **使用 v-if 條件渲染**：`v-if="loading"` 確保載入完成後不佔用 DOM
2. **傳遞 i18n 訊息**：`:message="t('xxx.loading')"` 使用翻譯文字
3. **選擇適當尺寸**：`size="sm"` 適合小組件，`size="md"` 適合一般組件
4. **保持無障礙性**：組件內建 aria-label 和 role="status"

---

## 💻 程式碼規範與模式 (Coding Standards & Patterns)

### Configuration Management - Options Pattern

我們嚴格遵守 **Options Pattern** 來管理設定，禁止在 Service 或 UI Model 中直接使用 `IConfiguration`。

**為什麼？**
- **類型安全 (Type Safety)**：避免魔法字串 (magic strings) 並確保類型的正確性。
- **驗證 (Validation)**：允許在啟動時驗證設定值。
- **可測試性 (Testability)**：在單元測試中使用 `IOptions<T>` 更容易模擬設定。
- **關注點分離 (Separation of Concerns)**：將設定邏輯與業務邏輯解耦。

**實作方式：**

1.  **定義 Option Class** (位於 `Core.Application/Options/`)：
    ```csharp
    public class MyFeatureOptions
    {
        public const string Section = "MyFeature";
        public bool Enabled { get; set; }
        public string HeaderValue { get; set; } = string.Empty;
    }
    ```

2.  **在 `Web.IdP/Program.cs` 註冊與綁定**：
    ```csharp
    builder.Services.Configure<MyFeatureOptions>(builder.Configuration.GetSection(MyFeatureOptions.Section));
    ```

3.  **在 Service 中注入**：
    ```csharp
    public class MyService
    {
        private readonly MyFeatureOptions _options;

        public MyService(IOptions<MyFeatureOptions> options)
        {
            _options = options.Value;
        }
    }
    ```

4.  **在 Authorization Handler 中注入** (如果需要動態更新)：
    ```csharp
    public class MyHandler
    {
        private readonly IOptionsMonitor<MyFeatureOptions> _options;

        public MyHandler(IOptionsMonitor<MyFeatureOptions> options)
        {
            _options = options;
        }
        
        // 使用 _options.CurrentValue
    }
    ```

**注意**：如果你發現現有代碼直接使用 `IConfiguration`，請將其重構為 Options Pattern。

#### HIDP-13 Legacy Password Sync configuration

The implemented configuration section is `LegacyPasswordSync`, bound to
`Infrastructure.Options.LegacyPasswordSyncOptions`. Checked-in configuration
keeps the endpoint and all three cohorts off:

```json
"LegacyPasswordSync": {
  "Enabled": false,
  "CompletedDirectoryRecoveryEnabled": false,
  "CompletedDirectoryRequiredChangeEnabled": false,
  "Stage2MigrationEnabled": false,
  "AllowPrivateNetworkHttp": false,
  "Timeout": "00:00:05",
  "Mappings": []
}
```

`Enabled=false` is the endpoint gate. Dormant endpoint, secret, namespace,
version, cohort and mapping settings may be absent while it is off; the request
factory still refuses to construct a dispatch. Enabling it requires at least
one of the three cohort flags, an `Endpoint`, `SharedSecret`, exact
`TrustedProviderNamespace`, exact `ActiveMappingVersion`, and at least one
enabled `Mappings` entry. Each mapping contains `Enabled`,
`ProviderNamespace`, `StableSubject`, `AccountIdentity`, and `MappingVersion`.
Enabled source identities and account identities must both be unique, and
mapping namespaces/versions must match the active exact values.

The endpoint must use HTTPS unless `AllowPrivateNetworkHttp` is explicitly
approved for a protected private-network HTTP endpoint. `Timeout` must be more
than zero and no more than 30 seconds. Supply `SharedSecret` through the
deployment secret mechanism; do not place it in checked-in configuration,
diagnostics, logs, or an operator UI. The active request adds it only as the
`X-Internal-Secret` header and sends exactly `operationId`, the opaque
`accountIdentity`, and the active-request `password`. The response contains
exactly the correlated `operationId` and aggregate `outcome`; internal target
names, identifiers, counts, results and routing topology are not public.

Configuration alone does not authorize activation. Directory/AD and the one
Legacy Password Sync API endpoint are independently switchable. The destination
matrix is Directory/Legacy off/on = 0/1 calls, on/off = 1/0, on/on = 1/1 with
Directory first, and off/off = 0/0. A legacy-only dispatch must still come from
an authorized required-change attempt, consumed native proof challenge, or
consumed migration continuation; it is not a standalone reset authorization.
Protected transport, secret storage/rotation, offline migration review, a
connected pilot and exact external settlement evidence are separate gates.
`operationId` provides correlation only, so `PartialSuccess`, `CommitUnknown`
and any possible-send result remain quarantined and must not be automatically
retried or cleared by timing, acknowledgement, login or generic settlement
logic.

### Setting Keys Constants

為了避免硬編碼字串並確保類型安全，所有系統設定鍵值必須定義為常數。

1.  **Backend (C#)**:
    *   在 `Core.Domain.Constants.SettingKeys` 類別中定義常數。
    *   不要在 Service 中使用硬編碼字串 (例如 "Mail.Host")。
    *   **範例**:
        ```csharp
        // ✅ Correct
        var host = await _settings.GetValueAsync<string>(SettingKeys.Email.SmtpHost);

        // ❌ Avoid
        var host = await _settings.GetValueAsync<string>("Mail.Host");
        ```

2.  **Frontend (JS/Vue)**:
    *   使用 `Web.IdP/ClientApp/src/utils/settingKeys.js` 中定義的常數。
    *   新增設定時，請同時更新前後端的常數定義以保持一致。
    *   **範例**:
        ```javascript
        // ✅ Correct
        import { SettingKeys } from '@/utils/settingKeys'
        host.value = getVal(SettingKeys.Email.SmtpHost, '')

        // ❌ Avoid
        host.value = getVal('Mail.Host', '')
        ```

### Internationalization (i18n) Rules

前端開發必須遵守以下國際化規範，以確保代碼的一致性與可維護性。

#### 1. 檔案結構與位置
-   所有語系檔位於 `Web.IdP/ClientApp/src/locales/`
-   主要檔案：
    -   `en-US.json` (英文)
    -   `zh-TW.json` (繁體中文)

#### 2. Key Naming Conventions (鍵值命名規範)
-   **嚴禁使用 Monolithic Keys**：不要將所有 key 堆在根目錄，也不要使用通用名稱如 `title`, `name`。
-   **Feature-Based Nesting (功能巢狀結構)**：必須按照功能模組進行巢狀分類。
    -   ✅ Correct: `admin.users.list.columns.email`
    -   ❌ Avoid: `usersEmail`, `emailColumn`
-   **CamelCase**: Key 名稱使用小駝峰式命名 (camelCase)。
-   **Common Buttons/Actions**: 通用按鈕可放在 `common` 或 `actions` 下，但若有特定上下文應優先使用功能層級。

**Example Structure:**
```json
{
  "admin": {
    "users": {
      "title": "使用者管理",
      "actions": {
        "create": "新增使用者",
        "delete": "刪除"
      },
      "validation": {
        "emailRequired": "電子郵件為必填"
      }
    }
  },
  "common": {
    "loading": "載入中...",
    "save": "儲存",
    "cancel": "取消"
  }
}
```

#### 3. Vue Component Usage (組件使用規範)
-   **Composition API**: 必須使用 `useI18n` hook。
-   **Destructuring**: 在 `setup` 中解構 `t` 函數。

```javascript
import { useI18n } from 'vue-i18n'

setup() {
    const { t } = useI18n()
    
    // Usage in script
    const errorMessage = t('admin.users.validation.emailRequired')
    
    return { t }
}
```

-   **Template Usage**:
```html
<button>{{ t('common.save') }}</button>
<!-- 屬性綁定 -->
<input :placeholder="t('admin.users.form.emailPlaceholder')" />
```

---

## ⚠️ 關鍵注意事項

### 🔴 Tailwind CSS Setup - 每個 Vue SPA 必須

**每次建立新的 Vue SPA（例如：users/, roles/, clients/）時：**

1.  **創建 `style.css`**

```css
// See docs/examples/idp_req_details_tailwind_style_css.css.example
```

2.  **在 `main.js` 中 import**

```javascript
// See docs/examples/idp_req_details_tailwind_main_js_import.js.example
```

3.  **驗證：** 瀏覽器開發工具 Console 應該看到 `[vite] connected`，且 Tailwind 樣式正常運作

**❌ 如果忘記 import style.css → 整個排版會跑掉！**

### 🔴 Vite Dev Server 管理

**最常見錯誤：**

1.  **❌ 不要重複執行 `npm run dev`**
    -   Vite 已經在背景運行時，再執行會導致 port 衝突
    -   檢查方法：瀏覽器訪問 `http://localhost:5173` 看是否運行中

2.  **❌ 開發時絕對不要執行 `npm run build`**
    -   Build 是用於生產環境
    -   開發時只需要 `npm run dev`
    -   Build 會清空 dist/ 並影響開發流程

3.  **✅ 正確做法：**
    -   第一次啟動：`npm run dev`
    -   後續開發：保持 Vite 運行，不要關閉
    -   如果需要重啟：先 Ctrl+C 停止，再 `npm run dev`

---

## 🧪 測試指南

### 1. 測試流程總覽

```text
// See docs/examples/development_guide_testing_overview.txt.example
```

### 2. Admin Portal 架構說明

```text
// See docs/examples/development_guide_admin_portal_architecture.txt.example
```

### 3. 測試 Admin Layout（Bootstrap 5）

訪問：`https://localhost:7035/Admin`

**預期結果**：
-   ✅ 左側顯示 sidebar（固定 260px 寬）
-   ✅ 頂部顯示 breadcrumbs
-   ✅ 底部顯示 footer
-   ✅ Bootstrap 5 樣式正常加載（從 CDN）
-   ✅ Bootstrap Icons 圖示顯示正常

### 4. 測試 Vue.js 頁面（Clients 管理）

訪問：`https://localhost:7035/Admin/Clients`

**預期結果**：
-   ✅ Vue.js 應用正常掛載
-   ✅ Tailwind CSS 樣式正常（來自 Vite）
-   ✅ 瀏覽器 console 顯示 `[vite] connected`
-   ✅ Client 列表、搜尋、篩選、排序功能正常

### 5. 測試語系

訪問：`https://localhost:7035/Account/Login`

**預期結果**：
-   ✅ 預設語系為 zh-TW
-   ✅ 可透過語系切換器切換到 en-US
-   ✅ 登入頁面顯示「電子郵件或使用者名稱 / 密碼 / 記住我？」
-   ✅ 頁面品牌顯示為 `Branding.ProductName`

### 6. 常見問題排除

#### ⚠️ 最常見錯誤：重複啟動 Vite 或執行 build

**症狀**：
-   Vite HMR (Hot Module Replacement) 失效
-   樣式更新不生效
-   連接埠衝突錯誤
-   頁面空白或顯示舊版本

**原因**：
-   ❌ 在 Vite 已運行的情況下再次執行 `npm run dev`
-   ❌ 錯誤執行 `npm run build`（開發時不需要 build）

**解決方案**：
```powershell
// See docs/examples/development_guide_vite_troubleshooting.ps1.example
```

**預防措施**：
-   ✅ 使用專用終端機視窗運行 Vite，保持開啟
-   ✅ 檢查終端機標籤，確認 Vite 是否已運行
-   ✅ **永遠不要執行 `npm run build`**（除非要部署到正式環境）
-   ✅ 如果不確定，先執行 `taskkill /F /IM node.exe /T` 清理

#### 問題 1：Vite 樣式未加載

**症狀**：Vue.js 頁面沒有 Tailwind 樣式

**解決方案**：
1.  確認 Vite dev server 已啟動（`npm run dev`）
2.  檢查瀏覽器 console 是否有 `[vite] connected` 訊息
3.  確認 Vite 運行在 `http://localhost:5173`
4.  檢查 `main.js` 是否有導入 `import './style.css'`
5.  確認 `style.css` 包含 `@tailwind` 指令

#### 問題 2：Bootstrap 5 樣式未加載

**症狀**：Admin layout 排版錯亂

**解決方案**：
1.  檢查網路連線（Bootstrap 5 使用 CDN）
2.  確認 `_AdminLayout.cshtml` 的 `<link>` 標籤正確

#### 問題 3：資料庫連線失敗

**症狀**：應用啟動時出現資料庫錯誤

**解決方案**：
```powershell
// See docs/examples/development_guide_db_connection_troubleshooting.ps1.example
```

#### 問題 4：連接埠佔用

**症狀**：`dotnet run` 失敗，顯示連接埠已被使用

**解決方案**：
```powershell
// See docs/examples/development_guide_port_in_use_troubleshooting.ps1.example
```

### 7. 清理與重啟

**⚠️ 重要提醒：**
-   清理後重啟時，每個服務**只啟動一次**
-   特別注意 Vite：確認終端機 2 沒有重複執行 `npm run dev`
-   **絕對不要執行 `npm run build`**

```powershell
// See docs/examples/development_guide_cleanup_and_restart.ps1.example
```

**最佳實踐：**
-   ✅ 為每個服務使用**專用的終端機視窗**，並標記清楚（Database / IdP / Vite / TestClient）
-   ✅ 保持 Vite 終端機視窗開啟，不要關閉或重複執行
-   ✅ 需要重啟時先執行完整清理指令
-   ❌ 不要在多個終端機執行相同的指令

### 8. 特權測試管理員（需明確選擇加入）

固定的特權測試管理員預設停用。只有在環境名稱完全為 `Development` 或 `Test`，並明確設定 `SeedData:PrivilegedTestAdminBootstrap:Enabled=true`（環境變數：`SeedData__PrivilegedTestAdminBootstrap__Enabled=true`）時，才會建立或更新它。

Production、Staging、空白/預設、未知及其他所有環境不會因為這個設定而建立或更新該帳號。一般資料初始化不受此選項影響；系統測試 fixture 的明確選擇加入說明請參閱 `docs/TESTING.md`。

#### Operational First-Administrator Bootstrap Is Not a Test Fixture

`OperationalAdminBootstrap` is a separate, disabled-by-default production operation for a genuinely fresh deployment. Do not use it to create, repair, reset, or promote a development or test account, and do not alter the fixed privileged test administrator workflow above. Its secure deployment-only procedure is in [Deployment Guide: One-Time Operational First Administrator](DEPLOYMENT_GUIDE.md#one-time-operational-first-administrator).


### 9. 測試策略 (Testing Strategy)

由於我們移除了 E2E (Playwright) 測試，專案採用以下測試策略：

#### 1. Backend System Tests (Hybrid/API Tests) - **核心測試**
-   **位置**: `Tests.SystemTests`
-   **目的**: 驗證核心認證流程 (Login, Device Flow, M2M, Token Exchange) 與資料正確性。
-   **特點**: 使用 `HttpClient` 直接對 API 發送請求，不透過瀏覽器。比 E2E 更快、更穩定。
-   **重要性**: 這是我們最主要的自動化防線。
-   **執行指令**:
    ```bash
    dotnet test Tests.SystemTests/Tests.SystemTests.csproj
    ```

#### 2. Backend Unit Tests
-   **位置**: `Tests.Application.UnitTests`, `Tests.Web.IdP.UnitTests` 等
-   **目的**: 驗證商業邏輯與最小單元的正確性。

#### 3. Frontend Component Tests (Vitest) - **UI 邏輯**
-   **工具**: Vitest (推薦)
-   **目的**: 驗證 Vue 組件的互動邏輯 (e.g., 按鈕點擊、Store 狀態變更)。
-   **優點**: 不需啟動瀏覽器，執行速度極快。

#### 4. Manual "Smoke" Testing - **UI 外觀**
-   **目的**: 驗證 CSS 樣式、排版與使用者體驗。
-   **時機**: 在重大 UI 變更或 Release 前進行。



### 10. 失敗場景測試指南

#### 10.1 Authorization/Authentication Failures（授權/認證失敗）

##### 10.1.1 使用者拒絕授權 (User Denies Consent)

**測試步驟**：
1.  訪問 TestClient (`https://localhost:7001`)
2.  點擊 "Profile" 觸發 OIDC 登入
3.  在授權頁面點擊 **"Deny"** 按鈕

**預期結果**：
-   ❌ 應返回 TestClient 並顯示錯誤訊息
-   ❌ URL 包含 `error=access_denied`
-   ❌ 不應發放 token

**測試重點**：
-   驗證錯誤訊息是否友善
-   確認不會洩漏敏感資訊
-   檢查錯誤是否正確記錄

##### 10.1.2 無效的 Client ID

**測試步驟**：
1.  手動構建授權請求，使用不存在的 `client_id`
2.  訪問：`https://localhost:7035/connect/authorize?client_id=invalid_client&...`

**預期結果**：
-   ❌ 返回 400 Bad Request 或 OAuth 錯誤頁面
-   ❌ 錯誤：`error=invalid_client`
-   ❌ 不應重定向到 redirect_uri（因為 client 不可信）

##### 10.1.3 無效的 Redirect URI

**測試步驟**：
1.  使用有效 client_id 但未註冊的 redirect_uri
2.  訪問：`https://localhost:7035/connect/authorize?client_id=test_client&redirect_uri=https://evil.com/callback&...`

**預期結果**：
-   ❌ 返回錯誤頁面（不重定向到惡意網址）
-   ❌ 錯誤：`error=invalid_request`
-   ❌ 記錄安全警告日誌

##### 10.1.4 缺少必要的 Scope

**測試步驟**：
1.  發送授權請求但不包含 `openid` scope
2.  或請求未授權的 scope

**預期結果**：
-   ❌ 返回錯誤：`error=invalid_scope`
-   ❌ 不應進入授權頁面

##### 10.1.5 過期的 Authorization Code

**測試步驟**：
1.  完成授權流程獲取 code
2.  等待 code 過期（預設 5 分鐘）
3.  嘗試兌換 code

**預期結果**：
-   ❌ Token endpoint 返回錯誤
-   ❌ 錯誤：`error=invalid_grant`
-   ❌ Code 應標記為已使用/已過期

##### 10.1.6 PKCE Challenge 不匹配

**測試步驟**：
1.  使用正確的 `code_challenge` 獲取 code
2.  在 token 請求中使用錯誤的 `code_verifier`

**預期結果**：
-   ❌ Token endpoint 返回錯誤
-   ❌ 錯誤：`error=invalid_grant`
-   ❌ 詳細錯誤：code_verifier 驗證失敗

#### 10.2 Token Validation Failures（Token 驗證失敗）

##### 10.2.1 過期的 Access Token

**測試步驟**：
1.  獲取 access token
2.  修改系統時間或等待 token 過期（預設 1 小時）
3.  使用過期 token 呼叫 API

**預期結果**：
-   ❌ API 返回 401 Unauthorized
-   ❌ WWW-Authenticate header 包含 `error="invalid_token"`
-   ❌ 錯誤描述：token 已過期

##### 10.2.2 無效的 Token 簽章

**測試步驟**：
1.  獲取有效 token
2.  修改 token 的任意字元
3.  使用修改後的 token

**預期結果**：
-   ❌ 返回 401 Unauthorized
-   ❌ 錯誤：簽章驗證失敗
-   ❌ 記錄安全警告

##### 10.2.3 Token 在 nbf 之前使用

**測試步驟**：
1.  獲取 token
2.  如果 token 包含 `nbf`（not before），修改系統時間到 nbf 之前
3.  使用 token

**預期結果**：
-   ❌ 返回 401 Unauthorized
-   ❌ 錯誤：token 尚未生效

##### 10.2.4 已撤銷的 Token

**測試步驟**：
1.  獲取 token
2.  透過管理介面或 API 撤銷該 token
3.  嘗試使用被撤銷的 token

**預期結果**：
-   ❌ 返回 401 Unauthorized
-   ❌ 錯誤：token 已被撤銷

#### 10.3 Scope-Mapped Claims Edge Cases（Scope 映射 Claims 邊緣情況）

##### 10.3.1 User Property Path 不存在

**測試步驟**：
1.  在 Claims 管理建立 claim，UserPropertyPath 設為 `User.NonExistentProperty`
2.  將該 claim 映射到 scope
3.  登入並請求該 scope

**預期結果**：
-   ✅ Token 仍應成功發放
-   ⚠️ 該 claim 不應出現在 token 中（或值為 null/empty）
-   ⚠️ 後端應記錄警告日誌
-   ❌ 不應拋出例外導致登入失敗

**程式碼位置**：`Web.IdP/Pages/Connect/Authorize.cshtml.cs` → `ResolveUserProperty()`

##### 10.3.2 Null Property 值且 AlwaysInclude=false

**測試步驟**：
1.  建立 claim 映射到 `User.PhoneNumber`（可能為 null）
2.  設定 `AlwaysInclude = false`
3.  登入時 user.PhoneNumber 為 null

**預期結果**：
-   ✅ Token 成功發放
-   ✅ 該 claim 不應出現在 token 中（因為 AlwaysInclude=false）
-   ✅ 如果 AlwaysInclude=true，應包含空字串

**程式碼位置**：`AddScopeMappedClaimsAsync()` 的邏輯

##### 10.3.3 Scope 無對應的 Claims

**測試步驟**：
1.  建立新 scope（如 `custom_scope`）
2.  不映射任何 claims 到該 scope
3.  請求該 scope

**預期結果**：
-   ✅ 授權流程正常
-   ✅ Token 中不包含額外 claims（只有標準 claims）
-   ✅ Scope 仍出現在 token 的 `scope` claim 中

##### 10.3.4 循環參照的 Property Path

**測試步驟**：
1.  建立 claim，UserPropertyPath 為 `User.User.User...`（如果可能）
2.  或建立自引用的複雜物件圖

**預期結果**：
-   ❌ 應偵測並中止無限迴圈
-   ❌ 返回 null 或記錄錯誤
-   ✅ 不應造成 StackOverflowException

**建議**：
-   限制 property path 深度（如最多 5 層）
-   添加迴圈偵測機制

#### 10.4 Database/Infrastructure Failures（資料庫/基礎設施失敗）

##### 10.4.1 資料庫連線中斷

**測試步驟**：
1.  啟動應用並登入
2.  停止 PostgreSQL：`docker compose stop postgres-service`
3.  嘗試授權或 token 操作

**預期結果**：
-   ❌ 返回 500 Internal Server Error 或友善錯誤頁面
-   ❌ 記錄詳細錯誤日誌
-   ✅ 不應洩漏資料庫連線字串或敏感資訊

**恢復步驟**：
```powershell
// See docs/examples/development_guide_db_failure_recovery.ps1.example
```

##### 10.4.2 EF Core Concurrency Conflicts

**測試步驟**：
1.  同時從兩個瀏覽器對同一個 authorization 進行操作
2.  或在同一時間更新同一個 token

**預期結果**：
-   ❌ 其中一個操作失敗並返回錯誤
-   ❌ 錯誤：`DbUpdateConcurrencyException`
-   ✅ 應重試或提示使用者刷新

**程式碼位置**：所有 `SaveChangesAsync()` 呼叫應包含 try-catch

##### 10.4.3 Redis Cache 不可用（如使用分散式快取）

**測試步驟**：
1.  如果配置了 Redis，停止 Redis 服務
2.  嘗試登入或操作

**預期結果**：
- Redis is selected at startup; there is no runtime fallback to memory or DB.
  `Redis:Enabled=false` selects process-local memory and is not shared session
  storage for multiple nodes.
- ASP.NET session includes enrollment, reauthentication, linking, consent,
  device and password-change records. An unreadable store is different from a
  successful read returning no record. Access explicitly loads the session and
  each mutation confirms its write before returning to the caller. An unavailable
  confirmation stops the affected step with HTTP 503 and localized retry guidance;
  API and `/connect` responses remain JSON. A failed request is not recommitted
  by session middleware after its response.
- Each session load/write and Email MFA cooldown cache operation has a five-second
  caller wait bound. This is an IO bound, not a whole-request SLA: preceding DB,
  provider, email delivery and rendering work have separate timing. No security
  lifetime changes. A timed-out remote write has an unknown outcome, not a proven
  rollback; do not infer completion from an HTTP response, cookie or cache log.
- Pending AMR is ceremony evidence: a confirmed missing/expired/mismatched record
  still contributes no inherited methods. Temporary two-factor cookie identity
  and DB security-stamp checks remain separate. The access-level confirmation
  also stops callers that access only optional pending AMR during an outage;
  this is a deliberate availability tradeoff, not a claim that missing AMR
  bypasses authentication. Cookie completion that accesses session helpers is
  therefore affected. Token/refresh, cookie validation
  and logout paths without session access do not acquire a Redis preflight.
- Email MFA cooldown is a send-rate gate, not OTP proof. Its read and 60-second
  reservation must succeed before the pending code is changed or mail is sent.
  A later delivery failure can retain that reservation until expiry. Cleanup
  after durable OTP consumption remains best effort, bounded to five seconds;
  cache failure cannot undo the successful verification. OTP lifetime is still
  ten minutes. This cache gate does not claim atomic concurrent-send exclusion.
- Restore Redis, return to the previous page and submit again. A retry must pass
  ordinary account, stamp, purpose, nonce, factor and expiry checks. If the
  ceremony expired or was consumed, restart sign-in. No automatic credential,
  factor or write replay is added. Keep all nodes on the same shared Redis/DB/keys.

Focused simulated coverage: `SessionAvailabilityTests` exercises the actual
ASP.NET session implementation with injected cache read/write failures and slow
IO; `MfaServiceTests` covers the independent send gate and nonfatal cleanup.
These checks do not establish real Redis outage/recovery or multi-node acceptance.

#### 10.5 UI/UX Failure Paths（UI/UX 失敗路徑）

##### 10.5.1 重複的 Claim Name

**測試步驟**：
1.  在 Admin Claims UI 建立 claim，Name = `email`
2.  嘗試建立另一個 Name = `email` 的 claim

**預期結果**：
-   ❌ 應顯示驗證錯誤
-   ❌ 錯誤訊息：「Claim name 已存在」
-   ✅ 表單不應提交
-   ✅ 使用者可修正錯誤並重試

##### 10.5.2 映射到不存在的 Claim

**測試步驟**：
1.  建立 scope mapping 並選擇某個 claim
2.  刪除該 claim（但不刪除 mapping）
3.  嘗試請求該 scope

**預期結果**：
-   ⚠️ Token 仍應發放
-   ⚠️ 忽略無效的 mapping
-   ⚠️ 記錄警告日誌
-   🔧 **建議**：刪除 claim 時應級聯刪除或警告相關 mappings

##### 10.5.3 刪除已映射的 Claim

**測試步驟**：
1.  建立 claim 並映射到多個 scopes
2.  嘗試刪除該 claim

**預期選項**：
-   **選項 A（嚴格）**：阻止刪除，顯示錯誤訊息：「此 claim 正被 X 個 scopes 使用」
-   **選項 B（級聯）**：刪除 claim 並同時刪除所有 mappings（需確認）
-   **選項 C（軟刪除）**：標記為已刪除但保留資料

**目前實作**：需檢查並實作適當的保護機制

##### 10.5.4 無效的 UserPropertyPath 格式

**測試步驟**：
1.  建立 claim，UserPropertyPath = `User..Email` 或 `.Email` 或其他無效格式
2.  映射到 scope 並登入

**預期結果**：
-   ✅ 表單驗證應在輸入時檢查格式
-   ⚠️ 如果繞過驗證，後端應安全處理
-   ⚠️ 記錄警告並返回 null

**建議驗證規則**：
-   只允許 `a-zA-Z0-9._` 字元
-   不能以 `.` 開頭或結尾
-   不能有連續的 `..`
-   長度限制（如最多 200 字元）

### 11. 測試優先順序

| 優先級 | 說明 |
|--------|------|
| 🔴 高 | 必須測試 |
| 🟡 中 | 應該測試 |
| 🟢 低 | 建議測試 |

**🔴 高優先級（必須測試）**
1.  ✅ 使用者拒絕授權
2.  ✅ 無效 Client ID / Redirect URI（安全性）
3.  ✅ Token 過期驗證
4.  ✅ 資料庫連線失敗處理

**🟡 中優先級（應該測試）**
5.  ⚠️ PKCE 驗證失敗
6.  ⚠️ Scope-mapped claims 邊緣情況
7.  ⚠️ Concurrency conflicts

**🟢 低優先級（建議測試）**
8.  ⚙️ UI 驗證錯誤訊息
9.  ⚙️ Cache 降級處理

### 12. 自動化測試實作建議



#### Unit Test 範例

```csharp
// See docs/examples/development_guide_unit_test_example.cs.example
```

### 13. 日誌監控建議

#### 應記錄的關鍵錯誤

1.  **安全事件**：
    -   無效的 client_id 或 redirect_uri
    -   Token 簽章驗證失敗
    -   異常的授權請求模式

2.  **業務邏輯錯誤**：
    -   Property path 解析失敗
    -   Scope mapping 找不到 claim
    -   資料庫操作失敗

3.  **基礎設施問題**：
    -   資料庫連線失敗
    -   Cache 服務不可用
    -   外部 API 呼叫失敗

#### 日誌等級指引

-   **Critical**: 應用無法繼續運行（資料庫完全無法連線）
-   **Error**: 操作失敗但應用可繼續（單一 token 發放失敗）
-   **Warning**: 預期外情況但已處理（property path 不存在）
-   **Information**: 正常業務事件（使用者登入、授權）

### 14. 開發建議

1.  **保持 Vite dev server 運行**：避免頻繁重啟，HMR（熱模組替換）會自動重新加載修改
2.  **使用獨立終端機**：分別運行 IdP 和 Vite，方便查看各自的 log
3.  **定期清理進程**：測試結束後執行 `taskkill` 避免殘留進程
4.  **檢查語系資源檔**：如果新增語系，記得在 `Resources/` 目錄添加對應的 `.resx` 檔案

---

## 🛠️ 技術堆疊

### Backend

-   **Framework**: ASP.NET Core 11 (.NET 11 SDK)
-   **Database**: PostgreSQL 17
-   **ORM**: Entity Framework Core 10
-   **Authentication**: OpenIddict 7.x
-   **Authorization**: Role-based (`Admin`, `User`)
-   **Testing**: xUnit, Moq

### Frontend

-   **Build Tool**: Vite 5.4.21
-   **Framework**: Vue.js 3.5.13 (Composition API)
-   **Styling**: Tailwind CSS 3.4.17
-   **Layout**: Bootstrap 5.3.2 (CDN)
-   **Icons**: Bootstrap Icons 1.11.1
-   **Testing**: Manual Testing, System Tests (HttpClient)

### Development

-   **IDE**: Visual Studio Code / Rider
-   **Version Control**: Git (Conventional Commits)
-   **Containerization**: Docker (PostgreSQL)
-   **API Testing**: Swagger UI

---

## Hybrid 架構模式

### 檔案結構範例

以 **Users Management** 為例：

```text
// See docs/examples/development_guide_hybrid_architecture_file_structure.txt.example
```

### 1. Razor Page 範本

**`Pages/Admin/Users.cshtml`**

```cshtml
// See docs/examples/development_guide_razor_page_template.cshtml.example
```

**`Pages/Admin/Users.cshtml.cs`**

```csharp
// See docs/examples/development_guide_razor_page_model_template.cs.example
```

### 2. Vue SPA 入口點

**`ClientApp/src/admin/users/style.css`** ⚠️ **必須建立**

```css
// See docs/examples/development_guide_vue_spa_style_css.css.example
```

**`ClientApp/src/admin/users/main.js`** ⚠️ **必須 import style.css**

```javascript
// See docs/examples/development_guide_vue_spa_main_js.js.example
```

### 3. Vue 主組件範本

**`ClientApp/src/admin/users/UsersApp.vue`**

```vue
// See docs/examples/development_guide_vue_main_component_template.vue.example
```

---

## API 實作範本

### 1. DTOs

**`Core.Application/DTOs/UserSummaryDto.cs`** (List 用)

```csharp
// See docs/examples/development_guide_user_summary_dto.cs.example
```

**`Core.Application/DTOs/UserDetailDto.cs`** (詳細資料用)

```csharp
// See docs/examples/development_guide_user_detail_dto.cs.example
```

**`Core.Application/DTOs/CreateUserDto.cs`** (建立用)

```csharp
// See docs/examples/development_guide_create_user_dto.cs.example
```

### 2. Service Interface

**`Core.Application/IUserManagementService.cs`**

```csharp
// See docs/examples/development_guide_user_management_service_interface.cs.example
```

### 3. Service Implementation

**`Infrastructure/Services/UserManagementService.cs`**

```csharp
// See docs/examples/development_guide_user_management_service_implementation.cs.example
```

### 4. API Controller

**`Web.IdP/Api/Admin/UsersController.cs`**

```csharp
// See docs/examples/development_guide_users_controller.cs.example
```

---

## UI 實作範本

### Vue 組件範例

#### 1. List Component

**`UserList.vue`**

```vue
// See docs/examples/development_guide_user_list_component.vue.example
```

#### 2. Form Component

**`UserFormModal.vue`**

```vue
// See docs/examples/development_guide_user_form_modal_component.vue.example
```

---

## UI 間距規範

> Phase 4.7 引入的 **統一 Spacing Scale**，協助 Admin 頁面達成一致視覺節奏。採語義化輔助 class，不強制覆蓋既有 Tailwind 用法。

### 間距刻度 (Scale)

| 名稱 | 值 (rem) | 建議用途 |
|------|---------|----------|
| xs   | 0.25    | 緊密圖示、徽章間距 |
| sm   | 0.5     | 紧密表單、標籤 |
| md   | 0.75    | 一般表單欄位垂直間距 |
| lg   | 1.0     | 卡片內邊距、分組分隔 |
| xl   | 1.5     | 區塊段落、模態主要分區 |
| xxl  | 2.0     | 稀疏大分隔 (謹慎使用) |

### 語義化 Class 來源

檔案：`ClientApp/src/admin/shared/spacing.css`

| Class | 說明 |
|-------|------|
| `.space-card` / `-tight` / `-wide` | 卡片容器 padding 標準化 |
| `.space-form-group` / `-tight` / `-wide` | 表單欄位群組垂直間距 |
| `.space-modal-body`, `.space-modal-footer` | 模態內容/底部一致化 |
| `.space-table-cell` / `-tight` / `-wide` | 表格儲存格 padding 範圍 |
| `.space-section` / `-tight` | 區塊垂直分隔 |
| `.space-stack-*` (`xs&#124;sm&#124;md&#124;lg&#124;xl`) | 同層兄弟元素縱向節奏 (`> * + *`) |

### 使用範例

```vue
// See docs/examples/development_guide_ui_spacing_example.vue.example
```

### 採用策略

1.  漸進式：新頁/新組件優先使用 `.space-*`。
2.  不強制重構：舊組件逐步替換裸露的 `p-* mb-*`。
3.  模態統一：Body → `.space-modal-body`；Footer → `.space-modal-footer`。
4.  表格列高度：標準 `.space-table-cell`；密集列表用 `-tight`。
5.  垂直節奏：複數欄位群組使用 `.space-stack-md` 取代多個 `mt-*`。

### 驗證清單

-   各頁卡片/模態/表單是否使用語義化間距 class
-   不混用多種 px/py/margin magic numbers
-   表格列高度在 Users / Roles / Clients / Scopes / Claims 一致
-   手機與桌面密度合理 (tight 不犧牲可用性)

### 後續擴充可能

-   Grid gap 語義化 class
-   以 PostCSS 產生 spacing utilities
-   與 E2E 視覺驗證（快照 diff）整合

---

## 常見陷阱

### 1. ❌ 忘記 import Tailwind CSS

**症狀：** 整個排版跑掉，Vue 組件沒有樣式

**原因：** 沒有在 `main.js` 中 import `'./style.css'`

**解決：**

```javascript
// See docs/examples/development_guide_tailwind_import_pitfall.js.example
```

### 2. ❌ 重複執行 `npm run dev`

**症狀：** Port 衝突錯誤

**原因：** Vite dev server 已經在運行

**解決：**

```bash
// See docs/examples/development_guide_npm_run_dev_pitfall.bash.example
```

### 3. ❌ 在開發時執行 `npm run build`

**症狀：** 開發流程中斷，HMR 失效

**原因：** Build 是用於生產環境

**解決：** 開發時只用 `npm run dev`，不要執行 build

### 4. ❌ API 路徑錯誤

**症狀：** 404 Not Found

**原因：** API endpoint 路徑不正確

**解決：** 確認 controller route: `[Route("api/admin/users")]`

### 5. ❌ 忘記 `[Authorize]` 屬性

**症狀：** 未授權用戶可以訪問 admin 功能

**原因：** Razor Page 或 API Controller 沒有加授權檢查

**解決：**

```csharp
// See docs/examples/development_guide_authorize_attribute_pitfall.cs.example
```

### 6. ❌ DTO Validation 不完整

**症狀：** 無效資料進入資料庫

**原因：** 缺少 `[Required]`, `[EmailAddress]` 等驗證屬性

**解決：**

```csharp
// See docs/examples/development_guide_dto_validation_pitfall.cs.example
```

### 7. ❌ 未處理錯誤

**症狀：** 500 Internal Server Error，沒有錯誤訊息

**原因：** API Controller 沒有 try-catch

**解決：**

```csharp
// See docs/examples/development_guide_error_handling_pitfall.cs.example
```

---

## 參考資料

-   **完整需求：** `idp_req_details.md`
-   **專案進度：** `PROJECT_PROGRESS.md`
-   **架構決策：** `ARCHITECTURE.md`
-   **未來增強：** `FEATURES.md`

---

**記住：遵循這些範本和最佳實踐，可以確保程式碼品質和一致性！** 🚀

## Branches and release publication

- `dev` is the permanent integration branch for development, audits and tests.
  Feature branches merge into `dev`; a normal branch push publishes no image.
- `main` contains approved release content. Promote `dev` through a release PR
  only after its required review and verification are complete.
- `main` requires PRs, including administrator changes. Both permanent branches
  prohibit force pushes and branch deletion. Direct normal pushes to `dev` remain
  available for integration work.
- Use `deployment/release-idp.sh` from a clean local `main` that matches the
  freshly fetched `origin/main`. It rejects other branches and unpublished local
  commits before creating or pushing a version tag.
- The image workflow accepts manual publication only from `main`; both manual
  and `v*` tag publication require the checked-out commit to equal the current
  `origin/main` tip before registry login or build/push.
- If `main` advances before a tag workflow starts, that older tag is rejected.
  Review and release the current main commit; do not overwrite an existing tag.
- Local configuration, secrets and generated test/agent output stay outside Git.
  Preserve local commit backups before changing history; backups are not release
  refs and must not be pushed.

Publishing an image and deploying it are separate operator actions. Creating or
pushing `dev`, merging a release PR, or changing branch protection performs no
deployment and creates no release tag by itself.
