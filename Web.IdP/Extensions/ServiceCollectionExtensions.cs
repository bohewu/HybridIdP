using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using global::Infrastructure;
using Core.Domain;
using Core.Domain.Entities;
using Core.Domain.Events;
using Web.IdP.Infrastructure.Identity;
using HybridIdP.Infrastructure.Identity;
using global::Infrastructure.Identity;
using Core.Domain.Constants;
using global::Infrastructure.Services;
using global::Infrastructure.Options;
using global::Infrastructure.Directory;
using Core.Application;
using Core.Application.Ports;
using Core.Application.Options;
using Web.IdP.Services;
using Web.IdP.Options;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Npgsql;
using Quartz;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Validation.AspNetCore;
using System.Security.Cryptography.X509Certificates; // For X509CertificateLoader
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Web.IdP;
using Web.IdP.Services.Localization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using System.Text.Json;
using Web.IdP.Helpers;

namespace Web.IdP.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCustomApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Core Services
        services.AddHttpContextAccessor();
        services.AddScoped<IMigrationIssuanceGuard, MigrationIssuanceGuard>();
        services.AddSingleton<ProviderLifecycleClock>();
        services.AddScoped<ICurrentUserLifecycleEligibility>(provider => new CurrentUserLifecycleEligibility(
            provider.GetRequiredService<IApplicationDbContext>(),
            provider.GetRequiredService<IOptions<ProviderLifecycleOptions>>(),
            provider.GetRequiredService<IProviderLifecycleClient>(),
            provider.GetRequiredService<ProviderLifecycleClock>()));
        services.AddScoped<Core.Application.Interfaces.IAccountLifecycleEligibility>(provider =>
            provider.GetRequiredService<ICurrentUserLifecycleEligibility>());
        services.AddScoped<ApplicationCookieCurrentStateValidator>(provider =>
            new ApplicationCookieCurrentStateValidator(
                provider.GetRequiredService<ICurrentUserLifecycleEligibility>(),
                provider.GetRequiredService<IMigrationIssuanceGuard>()));
        services.AddScoped<ITurnstileService, TurnstileService>();
        services.AddScoped<AdministrativeMfaResetService>();
        services.AddScoped<IJitProvisioningService, JitProvisioningService>();
        services.AddHttpClient(MonitoringService.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(MonitoringService.CreatePrimaryHandler);
        services.AddHttpClient<IProofProvider, ProviderProofProvider>()
            .ConfigurePrimaryHttpMessageHandler(ProviderProofProvider.CreatePrimaryHandler);
        services.AddHttpClient<IProviderMetadataRefreshService, ProviderMetadataRefreshService>()
            .ConfigurePrimaryHttpMessageHandler(ProviderMetadataRefreshService.CreatePrimaryHandler);
        services.AddHttpClient<IProviderLifecycleClient, ProviderLifecycleClient>(client =>
                client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(ProviderLifecycleClient.CreatePrimaryHandler)
            .RemoveAllLoggers();
        services.AddHttpClient<IRecoveryIdentityVerificationClient, RecoveryIdentityVerificationClient>(client =>
                client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(RecoveryIdentityVerificationClient.CreatePrimaryHandler)
            .RemoveAllLoggers();
        services.AddHttpClient(LegacyPasswordSyncHttpClient.Name)
            .ConfigurePrimaryHttpMessageHandler(LegacyPasswordSyncHttpClient.CreatePrimaryHandler);
        services.AddSingleton<ILegacyPasswordSyncTargetResolver, ConfiguredLegacyPasswordSyncTargetResolver>();
        services.AddSingleton<ILegacyPasswordSyncRequestFactory, LegacyPasswordSyncRequestFactory>();
        services.AddScoped<ILegacyPasswordSyncTransport, LegacyPasswordSyncHttpTransport>();
        services.AddScoped<ILegacyPasswordSyncCoordinator, LegacyPasswordSyncCoordinator>();
        services.AddScoped<IRecoveryVerificationPolicyEvaluator, RecoveryVerificationPolicyEvaluator>();
        services.AddScoped<IRecoveryDefaultDestinationEvaluator, RecoveryVerificationPolicyEvaluator>();
        services.AddScoped<IRecoveryDestinationResolver, RecoveryDestinationResolver>();
        services.AddScoped<RecoveryThrottleService>();
        services.AddScoped<RecoveryPrecheckService>();
        services.AddScoped<IRecoveryPrecheckService>(provider => provider.GetRequiredService<RecoveryPrecheckService>());
        services.AddScoped<RecoveryOtpDeliveryService>(provider =>
        {
            var mailOptions = provider.GetRequiredService<IOptionsSnapshot<EmailOptions>>();
            return new RecoveryOtpDeliveryService(new SmtpDispatcher(mailOptions,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<SmtpDispatcher>.Instance), mailOptions);
        });
        services.AddScoped<IForgotPasswordRoutingEvaluator, ForgotPasswordRoutingEvaluator>();
        services.AddScoped<INativePasswordRecoveryProofService, NativePasswordRecoveryProofService>();
        services.AddScoped<INativeRecoveryAssistanceService, NativeRecoveryAssistanceService>();
        services.AddScoped<NativePasswordRecoveryResetService>();
        services.AddScoped<INativePasswordRecoveryResetService>(provider =>
            provider.GetRequiredService<NativePasswordRecoveryResetService>());
        services.AddScoped<INativeDirectoryRecoveryReconciliationService>(provider =>
            provider.GetRequiredService<NativePasswordRecoveryResetService>());
        services.AddScoped<IDirectoryCredentialOperatorResolutionService,
            DirectoryCredentialOperatorResolutionService>();
        services.AddScoped<INativeDirectoryRecoveryBarrier, NativeDirectoryRecoveryBarrier>();
        services.AddSingleton<LdapProtectedDirectoryTransport>();
        services.AddSingleton<IProtectedDirectoryIdentityTransport>(provider =>
            provider.GetRequiredService<LdapProtectedDirectoryTransport>());
        services.AddSingleton<IProtectedDirectoryCredentialTransport>(provider =>
            provider.GetRequiredService<LdapProtectedDirectoryTransport>());
        services.AddScoped<IDirectoryIdentityLookup, ProtectedDirectoryIdentityLookup>();
        services.AddScoped<ProtectedDirectoryCredentialService>();
        services.AddScoped<IDirectoryCredentialAuthenticator>(provider =>
            provider.GetRequiredService<ProtectedDirectoryCredentialService>());
        services.AddScoped<IDirectoryCredentialResetter>(provider =>
            provider.GetRequiredService<ProtectedDirectoryCredentialService>());
        services.AddScoped<IDirectoryCredentialVerifier>(provider =>
            provider.GetRequiredService<ProtectedDirectoryCredentialService>());
        services.AddScoped<IDirectoryTemporaryCredentialCapability>(provider =>
            provider.GetRequiredService<ProtectedDirectoryCredentialService>());
        services.AddScoped<IDirectoryRequiredCredentialChangeService, DirectoryRequiredCredentialChangeService>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IStage1BindingRefreshService, Stage1BindingRefreshService>();
        services.AddScoped<INativeFieldPolicyService, NativeFieldPolicyService>();
        services.AddScoped<Func<INeutralQueryService>>(provider => () => provider.GetRequiredService<INeutralQueryService>());
        services.AddScoped<INeutralQueryService, NeutralQueryService>();
        services.AddScoped<NeutralMetadataEvidenceStore>();
        services.AddScoped<INeutralMetadataEvidenceReader>(provider => provider.GetRequiredService<NeutralMetadataEvidenceStore>());
        services.AddOptions<ProviderNativeProfileOptions>()
            .Bind(configuration.GetSection(ProviderNativeProfileOptions.Section));
        services.AddHttpClient<IProviderNativeProfileClient, ProviderNativeProfileClient>()
            .ConfigurePrimaryHttpMessageHandler(ProviderNativeProfileClient.CreatePrimaryHandler);
        services.AddScoped<IAdminProfileSyncService, AdminProfileSyncService>();
        services.AddOptions<Core.Application.Options.NativeFieldPolicyOptions>()
            .Bind(configuration.GetSection(Core.Application.Options.NativeFieldPolicyOptions.Section));
        services.AddScoped<ICredentialMigrationPolicy, CredentialMigrationPolicy>();
        services.AddScoped<ICredentialMigrationStateStore, CredentialMigrationStateStore>();
        services.AddScoped<ILegacyPasswordSyncAttemptStore, LegacyPasswordSyncAttemptStore>();
        services.AddScoped<IMigrationContinuationStore, MigrationContinuationStore>();
        services.AddScoped<IMigrationRecoveryAuthorizer, HttpContextMigrationRecoveryAuthorizer>();
        services.AddScoped<IMigrationRecoveryEvidenceReader, MigrationRecoveryEvidenceReader>();
        services.AddScoped<ICredentialMigrationRecoveryService, CredentialMigrationRecoveryService>();
        services.AddScoped<ISanitizedMigrationAudit, SanitizedMigrationAudit>();
        services.AddScoped<IStage2CredentialMigrationService, Stage2CredentialMigrationService>();
        services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, MyUserClaimsPrincipalFactory>();

        // Identity Management
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IRoleManagementService, RoleManagementService>();
        services.AddScoped<IScopeService, ScopeService>();
        services.AddScoped<IPersonService, PersonService>();
        services.AddScoped<global::Infrastructure.Authorization.PersonOperationAuthorization>();
        services.AddScoped<IOpenIddictSubjectTokenRevoker, OpenIddictSubjectTokenRevoker>();
        services.AddScoped<IPersonLifecycleService, PersonLifecycleService>(); // Phase 18
        services.AddScoped<ILocalizationService, LocalizationService>();
        services.AddScoped<ILocalizationManagementService, LocalizationManagementService>();
        services.AddScoped<IApiResourceService, ApiResourceService>();
        services.AddScoped<global::Infrastructure.Authorization.IApiScopeUsagePolicy, global::Infrastructure.Authorization.ApiScopeUsagePolicy>();
        services.AddScoped<IClientService, ClientService>();
        services.AddScoped<IClientAllowedScopesService, ClientAllowedScopesService>();
        services.AddScoped<IClientScopeRequestProcessor, ClientScopeRequestProcessor>();
        services.AddScoped<IClaimsService, ClaimsService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<IImpersonationService, ImpersonationService>();
        services.AddScoped<IEmailMfaAttemptStore, EmailMfaAttemptStore>();
        services.AddScoped<IAccountRecoveryCodeService, AccountRecoveryCodeService>();
        services.AddScoped<IMfaService, MfaService>(); // Phase 20: MFA
        services.AddScoped<Core.Application.Interfaces.IEmailTemplateService, EmailTemplateService>(); // Phase 20.3: Email MFA Templates
        services.AddScoped<IRecoveryProofAuthorizer, HttpContextRecoveryProofAuthorizer>();
        services.AddScoped<IRecoveryProofAudit, RecoveryProofAudit>();
        services.AddScoped<RecoveryEmailStepUpService>();
        services.AddScoped<IRecoveryEmailPreferenceService, RecoveryEmailPreferenceService>();
        services.AddScoped<RecoveryNotificationService>(provider =>
        {
            var mailOptions = provider.GetRequiredService<IOptionsSnapshot<Core.Application.Options.EmailOptions>>();
            return new RecoveryNotificationService(provider.GetRequiredService<ApplicationDbContext>(),
                new SmtpDispatcher(mailOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<SmtpDispatcher>.Instance),
                mailOptions, provider.GetService<TimeProvider>());
        });
        services.AddHostedService<global::Infrastructure.BackgroundServices.RecoveryNotificationProcessor>();
        services.AddScoped<RecoveryEmailService>();
        services.AddScoped<IRecoveryEmailService>(provider => provider.GetRequiredService<RecoveryEmailService>());
        services.AddScoped<MigrationOtpProofService>();
        services.AddScoped<IMigrationOtpProofService>(provider => provider.GetRequiredService<MigrationOtpProofService>());
        services.AddScoped<IRecoveryAssistanceService, RecoveryAssistanceService>();
        services.AddScoped<IAdminTemporaryCredentialService, AdminTemporaryCredentialService>();
        services.AddScoped<IRecoveryAssistanceContextService, RecoveryAssistanceContextService>();

        // Connect/OIDC Services
        services.AddScoped<IAuthorizationService, AuthorizationService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IUserInfoService, UserInfoService>();
        services.AddScoped<IIntrospectionService, IntrospectionService>();
        services.AddScoped<IRevocationService, RevocationService>();
        services.AddScoped<IDeviceFlowService, DeviceFlowService>();
        services.AddScoped<ClaimsEnrichmentService>();
        services.AddScoped<IClaimsEnrichmentService>(sp => sp.GetRequiredService<ClaimsEnrichmentService>());
        services.AddScoped<IClaimsPreviewService, ClaimsPreviewService>();

        // Settings & Infrastructure
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<IBrandingService, BrandingService>();
        services.AddScoped<ISecurityPolicyService, SecurityPolicyService>();
        services.AddScoped<ILoginService, LoginService>();
        services.AddScoped<IExternalSignInCoordinator, ExternalSignInCoordinator>();
        services.AddScoped<ILoginHistoryService, LoginHistoryService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAccountManagementService, AccountManagementService>();
        services.AddScoped<IMonitoringService, MonitoringService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IDynamicLoggingService, DynamicLoggingService>();
        services.AddScoped<IOperationalAdminBootstrapService, OperationalAdminBootstrapService>();
        services.AddHostedService<LogSettingsSyncService>();

        // Domain Event Handlers
        services.AddScoped<IDomainEventHandler<UserCreatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<UserUpdatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<UserDeletedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<UserRoleAssignedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<UserPasswordChangedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<UserAccountStatusChangedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ClientCreatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ClientUpdatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ClientDeletedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ClientSecretChangedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ClientScopeChangedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<RoleCreatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<RoleUpdatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<RoleDeletedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<RolePermissionChangedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ScopeCreatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ScopeUpdatedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ScopeDeletedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<ScopeClaimChangedEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<LoginAttemptEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<LogoutEvent>, AuditService>();
        services.AddScoped<IDomainEventHandler<SecurityPolicyUpdatedEvent>, AuditService>();
        
        services.AddScoped<INotificationService, FakeNotificationService>();
        services.AddScoped<IDomainEventPublisher, DomainEventPublisher>();

        // Options Configuration
        services.Configure<AppInfoOptions>(configuration.GetSection(AppInfoOptions.Section));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.Section));
        services.Configure<OperationalAdminBootstrapOptions>(
            configuration.GetSection(OperationalAdminBootstrapOptions.Section));
        services.Configure<AuditOptions>(configuration.GetSection(AuditOptions.SectionName));
        services.Configure<BrandingOptions>(configuration.GetSection(BrandingOptions.Section));
        services.Configure<LoginNoticesOptions>(configuration.GetSection(LoginNoticesOptions.Section));
        services.Configure<ExternalLoginOptions>(configuration.GetSection(ExternalLoginOptions.Section));
        services.Configure<PrivilegedRoleProtectionOptions>(configuration.GetSection(PrivilegedRoleProtectionOptions.Section));
        services.Configure<ClientAdminApiHardeningOptions>(configuration.GetSection(ClientAdminApiHardeningOptions.Section));
        services.Configure<PrivilegedTestAdminBootstrapOptions>(
            configuration.GetSection(PrivilegedTestAdminBootstrapOptions.Section));
        services.Configure<LayoutAssetInjectionOptions>(configuration.GetSection(LayoutAssetInjectionOptions.Section));
        services.Configure<CspExtensionOptions>(configuration.GetSection(CspExtensionOptions.Section));
        services.Configure<TurnstileOptions>(configuration.GetSection(TurnstileOptions.Section));
        services.Configure<RedirectUriSecurityPolicyOptions>(configuration.GetSection(RedirectUriSecurityPolicyOptions.Section));
        services.AddSingleton<IValidateOptions<DirectoryIntegrationOptions>, DirectoryIntegrationOptionsValidator>();
        services.AddSingleton<IValidateOptions<CredentialMigrationOptions>, CredentialMigrationOptionsValidator>();
        services.AddSingleton<IValidateOptions<ProviderProofOptions>, ProviderProofOptionsValidator>();
        services.AddSingleton<IValidateOptions<ProviderProfileOptions>, ProviderProfileOptionsValidator>();
        services.AddOptions<ProviderProfileOptions>()
            .Bind(configuration.GetSection(ProviderProfileOptions.Section)).ValidateOnStart();
        services.AddHttpClient<ProviderProfileClient>()
            .ConfigurePrimaryHttpMessageHandler(ProviderProfileClient.CreatePrimaryHandler);
        services.AddScoped<ProviderProfileService>();
        services.AddScoped<IProviderProfileService>(sp => sp.GetRequiredService<ProviderProfileService>());
        services.AddScoped<IProviderProfileSnapshotReader>(sp => sp.GetRequiredService<ProviderProfileService>());
        services.AddScoped<IProviderProfilePreviewReader>(sp => sp.GetRequiredService<ProviderProfileService>());
        services.AddSingleton<IValidateOptions<ProviderMetadataRefreshOptions>, ProviderMetadataRefreshOptionsValidator>();
        services.AddSingleton<IValidateOptions<LegacyPasswordSyncOptions>, LegacyPasswordSyncOptionsValidator>();
        services.AddSingleton<IValidateOptions<RecoveryVerificationPolicyOptions>, RecoveryVerificationPolicyOptionsValidator>();
        services.AddSingleton<IValidateOptions<RecoveryEmailSelectionOptions>, RecoveryEmailSelectionOptionsValidator>();
        services.AddSingleton<IValidateOptions<RecoveryIdentityVerificationOptions>, RecoveryIdentityVerificationOptionsValidator>();
        services.AddSingleton<IValidateOptions<ProviderLifecycleOptions>, ProviderLifecycleOptionsValidator>();
        services.AddSingleton<IValidateOptions<ForgotPasswordRecoveryOptions>, ForgotPasswordRecoveryOptionsValidator>();
        services.AddSingleton<IValidateOptions<DirectoryLookupOptions>, DirectoryLookupOptionsValidator>();
        services.AddOptions<DirectoryIntegrationOptions>()
            .Bind(configuration.GetSection(DirectoryIntegrationOptions.Section))
            .ValidateOnStart();
        services.AddOptions<CredentialMigrationOptions>()
            .Bind(configuration.GetSection(CredentialMigrationOptions.Section))
            .ValidateOnStart();
        services.AddOptions<ProviderProofOptions>()
            .Bind(configuration.GetSection(ProviderProofOptions.Section))
            .ValidateOnStart();
        services.AddOptions<ProviderMetadataRefreshOptions>()
            .Bind(configuration.GetSection(ProviderMetadataRefreshOptions.Section))
            .ValidateOnStart();
        services.AddOptions<LegacyPasswordSyncOptions>()
            .Bind(configuration.GetSection(LegacyPasswordSyncOptions.Section))
            .ValidateOnStart();
        services.AddOptions<RecoveryVerificationPolicyOptions>()
            .Bind(configuration.GetSection(RecoveryVerificationPolicyOptions.Section))
            .ValidateOnStart();
        services.AddOptions<RecoveryEmailSelectionOptions>()
            .Bind(configuration.GetSection(RecoveryEmailSelectionOptions.Section))
            .ValidateOnStart();
        services.AddOptions<RecoveryIdentityVerificationOptions>()
            .Bind(configuration.GetSection(RecoveryIdentityVerificationOptions.Section))
            .ValidateOnStart();
        services.AddOptions<ProviderLifecycleOptions>()
            .Bind(configuration.GetSection(ProviderLifecycleOptions.Section))
            .ValidateOnStart();
        services.AddOptions<RecoveryThrottleOptions>()
            .Bind(configuration.GetSection(RecoveryThrottleOptions.Section))
            .Validate<IOptions<RecoveryIdentityVerificationOptions>, IOptions<RecoveryEmailSelectionOptions>>(
                (options, identity, selection) => !(identity.Value.Enabled || selection.Value.Enabled) ||
                    !string.IsNullOrWhiteSpace(options.HashKey) && options.HashKey.Length >= 32,
                "Recovery ceremony requires a shared throttle hash key of at least 32 characters from secure configuration.")
            .ValidateOnStart();
        services.AddOptions<ForgotPasswordRecoveryOptions>()
            .Bind(configuration.GetSection(ForgotPasswordRecoveryOptions.Section))
            .ValidateOnStart();
        services.AddOptions<DirectoryLookupOptions>()
            .Bind(configuration.GetSection(DirectoryLookupOptions.Section))
            .ValidateOnStart();
        services.Configure<DirectoryCredentialTransportOptions>(
            configuration.GetSection(DirectoryCredentialTransportOptions.Section));
        services.Configure<DirectoryNativeProfileOptions>(
            configuration.GetSection(DirectoryNativeProfileOptions.Section));
        services.Configure<ObservabilityOptions>(options =>
        {
            configuration.GetSection(ObservabilityOptions.MonitoringSection).Bind(options);
            configuration.GetSection(ObservabilityOptions.ObservabilitySection).Bind(options);
        });
        services.Configure<ProxyOptions>(configuration.GetSection(ProxyOptions.Section));
        
        // Dynamic Settings Overrides
        services.AddSingleton<IPostConfigureOptions<EmailOptions>, ConfigureEmailOptions>();

        return services;
    }

    public static IServiceCollection AddCustomObservability(this IServiceCollection services, IConfiguration configuration, string databaseProvider, string connectionString, string? redisConnectionString)
    {
        // Configure OpenTelemetry
        var appInfoOptions = new AppInfoOptions();
        configuration.GetSection(AppInfoOptions.Section).Bind(appInfoOptions);

        var observabilityOptions = new ObservabilityOptions();
        configuration.GetSection(ObservabilityOptions.ObservabilitySection).Bind(observabilityOptions);

        if (observabilityOptions.Enabled)
        {
            var serviceName = appInfoOptions.ServiceName;
            var serviceVersion = appInfoOptions.ServiceVersion;

            services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName: serviceName, serviceVersion: serviceVersion))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(options =>
                {
                    options.RecordException = true;
                    options.Filter = httpContext =>
                    {
                        // Don't trace static assets and Vite HMR
                        var path = httpContext.Request.Path.Value ?? string.Empty;
                        return !path.StartsWith("/@") && !path.StartsWith("/node_modules");
                    };
                })
                .AddHttpClientInstrumentation(options =>
                {
                    options.RecordException = true;
                })
                .AddEntityFrameworkCoreInstrumentation()
                .AddConsoleExporter())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddProcessInstrumentation()
                .AddPrometheusExporter());
        }

        // Add Health Checks
        var healthChecksBuilder = services.AddHealthChecks();

        if (databaseProvider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            healthChecksBuilder.AddCheck("Database (PostgreSQL)", () =>
            {
                try
                {
                    using var conn = new Npgsql.NpgsqlConnection(connectionString);
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "SELECT 1";
                    cmd.ExecuteScalar();
                    return HealthCheckResult.Healthy();
                }
                catch (Exception ex)
                {
                    return HealthCheckResult.Unhealthy(exception: ex);
                }
            }, tags: ["db", "postgresql"]);
        }
        else
        {
            healthChecksBuilder.AddSqlServer(connectionString);
        }

        // Add Redis Health Check if connection string is available
        // Note: Redis enabled check is done by caller via checking connectionString nullability/validity if desired
        // Or we check config here.
        // Assuming redisConnectionString is provided only if enabled+valid.
        if (!string.IsNullOrEmpty(redisConnectionString))
        {
            healthChecksBuilder.AddRedis(redisConnectionString);
        }

        // Add Monitoring Background Service
        services.AddHostedService<global::Infrastructure.BackgroundServices.MonitoringBackgroundService>();

        return services;
    }

    public static IServiceCollection AddCustomIdentityAndAccess(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment, string databaseProvider, string connectionString, bool migrateOnly = false)
    {
        Startup.DataProtectionStartup.ConfigureServices(services, configuration, environment);

        // Add DbContext
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            if (databaseProvider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
            {
                options.UseNpgsql(connectionString, sqlOptions =>
                    sqlOptions.MigrationsAssembly("Infrastructure.Migrations.Postgres"));
            }
            else
            {
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    // Preserve SQL Server 2019 dialect compatibility under EF Core 11 (default changed to 160).
                    sqlOptions.UseCompatibilityLevel(150);
                    sqlOptions.MigrationsAssembly("Infrastructure.Migrations.SqlServer");
                });
            }
            options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
            options.UseOpenIddict<Guid>();
        });
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());

        // Schema-only execution must not require website identities or signing certificates.
        if (migrateOnly) return services;

        // Add Identity
        services.AddIdentity<ApplicationUser, ApplicationRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddPasswordValidator<DynamicPasswordValidator>()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<LocalizedIdentityErrorDescriber>();

        // Configure External Logins
        var externalLoginOptions = new Core.Application.Options.ExternalLoginOptions();
        configuration.GetSection(Core.Application.Options.ExternalLoginOptions.Section).Bind(externalLoginOptions);
        
        var authBuilder = services.AddAuthentication();

        if (externalLoginOptions.Google.Enabled)
        {
            authBuilder.AddGoogle(options =>
            {
                options.ClientId = externalLoginOptions.Google.ClientId;
                options.ClientSecret = externalLoginOptions.Google.ClientSecret;
                options.SaveTokens = true;
                options.ClaimActions.MapJsonKey(
                    AuthConstants.Claims.ExternalEmailVerified,
                    "verified_email",
                    ClaimValueTypes.Boolean);

                // 2026-01-09: Force account selection & Hosted Domain support
                options.Events.OnRedirectToAuthorizationEndpoint = context =>
                {
                    var uri = context.RedirectUri;
                    
                    if (externalLoginOptions.ForceAccountSelection)
                    {
                        uri = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(uri, "prompt", "select_account");
                    }

                    if (!string.IsNullOrEmpty(externalLoginOptions.Google.HostedDomain))
                    {
                        uri = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(uri, "hd", externalLoginOptions.Google.HostedDomain);
                    }

                    context.Response.Redirect(uri);
                    return Task.CompletedTask;
                };
            });
        }

        if (externalLoginOptions.Microsoft.Enabled)
        {
            authBuilder.AddMicrosoftAccount(options =>
            {
                options.ClientId = externalLoginOptions.Microsoft.ClientId;
                options.ClientSecret = externalLoginOptions.Microsoft.ClientSecret;
                options.SaveTokens = true;

                // Microsoft Graph doesn't expose an email_verified claim. Treat the
                // mapped email as binding-safe only when it is the account's UPN, whose
                // domain must belong to the tenant's verified-domain collection.
                options.Events.OnCreatingTicket = context =>
                {
                    var mappedEmail = context.Principal?.FindFirstValue(ClaimTypes.Email);
                    var userPrincipalName =
                        context.User.TryGetProperty("userPrincipalName", out var upnElement) &&
                        upnElement.ValueKind == JsonValueKind.String
                            ? upnElement.GetString()
                            : null;

                    if (context.Principal?.Identity is ClaimsIdentity identity &&
                        !string.IsNullOrWhiteSpace(mappedEmail) &&
                        string.Equals(mappedEmail, userPrincipalName, StringComparison.OrdinalIgnoreCase))
                    {
                        identity.AddClaim(new Claim(
                            AuthConstants.Claims.ExternalEmailVerified,
                            bool.TrueString,
                            ClaimValueTypes.Boolean));
                    }

                    return Task.CompletedTask;
                };

                // 2026-01-09: Force account selection for Microsoft
                // 2026-01-09: Force account selection for Microsoft
                options.Events.OnRedirectToAuthorizationEndpoint = context =>
                {
                    var uri = context.RedirectUri;
                    if (externalLoginOptions.ForceAccountSelection)
                    {
                        uri = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(uri, "prompt", "select_account");
                    }
                    context.Response.Redirect(uri);
                    return Task.CompletedTask;
                };
            });
        }

        // Configure SecurityStampValidatorOptions from configuration (e.g. for testing)
        services.AddOptions<SecurityStampValidatorOptions>()
            .Configure<Microsoft.Extensions.Options.IOptions<IdentityOptions>>((options, identityOptions) =>
        {
            // Validate security stamp every 1 minute to ensure role/permission changes take effect quickly
            // but avoiding issues with Impersonation/Simulated Login where strict per-request validation can fail.
            options.ValidationInterval = TimeSpan.FromMinutes(1);
            
            var interval = configuration.GetValue<int?>("Security:ValidationIntervalSeconds");
            if (interval.HasValue)
            {
                options.ValidationInterval = TimeSpan.FromSeconds(interval.Value);
            }

            // CRITICAL: Handle impersonation persistence during security stamp refresh.
            // OnRefreshingPrincipal gives access to the *cookie* principal (CurrentPrincipal) 
            // which contains the impersonation state, unlike HttpContext.User which might be stale/admin.
            options.OnRefreshingPrincipal = context =>
            {
                if (context.CurrentPrincipal?.Identity is ClaimsIdentity currentIdentity &&
                    context.NewPrincipal?.Identity is ClaimsIdentity newIdentity)
                {
                    AuthorizationAuthenticationSession.CopyAssurance(context.CurrentPrincipal, context.NewPrincipal,
                        identityOptions.Value.ClaimsIdentity.SecurityStampClaimType);
                    // 1. Restore Actor Identity
                    if (currentIdentity.Actor != null && newIdentity.Actor == null)
                    {
                        newIdentity.Actor = currentIdentity.Actor;
                    }
                    else if (newIdentity.Actor == null) 
                    {
                        // 1.1 Robustness: Reconstruct Actor if missing object but claim exists
                        var impersonatorIdClaim = currentIdentity.FindFirst(AuthConstants.Claims.ImpersonatorId);
                        if (impersonatorIdClaim != null)
                        {
                            var reconstructedActor = new ClaimsIdentity("Impersonation");
                            reconstructedActor.AddClaim(impersonatorIdClaim);
                            reconstructedActor.AddClaim(new Claim(ClaimTypes.Name, "Administrator"));
                            reconstructedActor.AddClaim(new Claim(ClaimTypes.NameIdentifier, impersonatorIdClaim.Value));
                            newIdentity.Actor = reconstructedActor;
                        }
                    }

                    // 2. Restore ImpersonatorId Claim
                    var impersonatorClaim = currentIdentity.FindFirst(AuthConstants.Claims.ImpersonatorId);
                    if (impersonatorClaim != null && !newIdentity.HasClaim(c => c.Type == AuthConstants.Claims.ImpersonatorId))
                    {
                        newIdentity.AddClaim(impersonatorClaim);
                    }
                }

                return Task.CompletedTask;
            };
        });

        // Configure Application Cookie
        var cookieOptions = new Options.CookieOptions();
        configuration.GetSection(Options.CookieOptions.Section).Bind(cookieOptions);
        
        services.ConfigureApplicationCookie(options =>
        {
            var securityStampValidator = options.Events.OnValidatePrincipal;
            options.Events.OnValidatePrincipal = ApplicationCookieCurrentStateValidator.Compose(securityStampValidator);

            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Name = cookieOptions.GetIdentityCookieName();

            options.Events.OnSigningIn = async context =>
            {
                if (context.Principal != null)
                {
                    if (!await PendingExternalLoginLink.CompleteAsync(context.HttpContext, context.Principal))
                        throw new InvalidOperationException("External login linking could not be completed.");
                    AuthorizationAuthenticationSession.OnSigningIn(context);
                    MfaEnrollmentSession.CompletePending(
                        context.HttpContext,
                        context.Principal);
                    await RecoveryReauthenticationSession.CompleteAsync(context.HttpContext, context.Principal);
                }
            };
            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api") ||
                    context.Request.Path.StartsWithSegments("/metrics") ||
                    context.Request.Path.StartsWithSegments("/monitoringHub"))
                {
                    context.Response.StatusCode = 401;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api") ||
                    context.Request.Path.StartsWithSegments("/metrics") ||
                    context.Request.Path.StartsWithSegments("/monitoringHub"))
                {
                    context.Response.StatusCode = 403;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
        });

        // Configure OpenIddict
        services.AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore()
                    .UseDbContext<ApplicationDbContext>()
                    .ReplaceDefaultEntities<Guid>();
                options.UseQuartz();
            })
            .AddServer(options =>
            {
                options.AddEventHandler(RestoreProviderProfileArrayClaims.Descriptor);
                options.AddEventHandler(ClientProtocolPolicyHandlers.ValidateAuthorization.Descriptor);
                options.AddEventHandler(ClientProtocolPolicyHandlers.ValidatePushedAuthorization.Descriptor);
                options.AddEventHandler(ClientProtocolPolicyHandlers.ValidateTokenAuthentication.Descriptor);
                // Production startup requires a fixed issuer. Development and test
                // environments may omit it and use OpenIddict's request-derived issuer.
                var issuerUri = configuration["OpenIddict:Issuer"];
                if (!string.IsNullOrEmpty(issuerUri))
                {
                    options.SetIssuer(new Uri(issuerUri));
                }

                options.SetAuthorizationEndpointUris("/connect/authorize")
                       .SetTokenEndpointUris("/connect/token")
                       .SetUserInfoEndpointUris("/connect/userinfo")
                       .SetIntrospectionEndpointUris("/connect/introspect")
                       .SetRevocationEndpointUris("/connect/revoke")
                       .SetPushedAuthorizationEndpointUris("/connect/par")
                       .SetEndSessionEndpointUris("/connect/logout")
                       .SetDeviceAuthorizationEndpointUris("/connect/device")
                       .SetEndUserVerificationEndpointUris("/connect/verify");

                var tokenOptions = new Web.IdP.Options.TokenOptions();
                configuration.GetSection(Web.IdP.Options.TokenOptions.SectionName).Bind(tokenOptions);

                options.AllowAuthorizationCodeFlow();

                options.AllowRefreshTokenFlow()
                       .SetRefreshTokenLifetime(TimeSpan.FromMinutes(tokenOptions.RefreshTokenLifetimeMinutes))
                       .SetRefreshTokenReuseLeeway(TimeSpan.FromSeconds(tokenOptions.RefreshTokenReuseLeewaySeconds));

                options.SetAccessTokenLifetime(TimeSpan.FromMinutes(tokenOptions.AccessTokenLifetimeMinutes));

                options.AllowClientCredentialsFlow();

                // Resource Owner Password Credentials (ROPC) flow
                // Note: ROPC is discouraged for public clients but useful for testing
                options.AllowPasswordFlow();

                options.AllowDeviceAuthorizationFlow()
                       .SetDeviceCodeLifetime(TimeSpan.FromMinutes(tokenOptions.DeviceCodeLifetimeMinutes));

                var encryptionCertPath = configuration["Certificates:EncryptionCertificatePath"];
                var encryptionCertPassword = configuration["Certificates:EncryptionCertificatePassword"];
                var signingCertPath = configuration["Certificates:SigningCertificatePath"];
                var signingCertPassword = configuration["Certificates:SigningCertificatePassword"];
                var useEphemeralKeysForTesting =
                    configuration.GetValue<bool>("OpenIddict:UseEphemeralKeysForTesting");

                if (useEphemeralKeysForTesting)
                {
                    if (!environment.IsDevelopment() && !environment.IsEnvironment("Test"))
                    {
                        throw new InvalidOperationException(
                            "OpenIddict ephemeral keys are restricted to Development and Test environments.");
                    }

                    options.AddEphemeralEncryptionKey()
                           .AddEphemeralSigningKey();
                }
                else if (!string.IsNullOrEmpty(encryptionCertPath) && File.Exists(encryptionCertPath) &&
                    !string.IsNullOrEmpty(signingCertPath) && File.Exists(signingCertPath))
                {
                    options.AddEncryptionCertificate(X509CertificateLoader.LoadPkcs12FromFile(encryptionCertPath, encryptionCertPassword));
                    options.AddSigningCertificate(X509CertificateLoader.LoadPkcs12FromFile(signingCertPath, signingCertPassword));
                }
                else if (environment.IsDevelopment() || environment.IsEnvironment("Test"))
                {
                    options.AddDevelopmentEncryptionCertificate()
                           .AddDevelopmentSigningCertificate();
                }
                else
                {
                    throw new InvalidOperationException(
                        "Configured signing and encryption PFX files are required outside Development and Test. " +
                        "Set Certificates:SigningCertificatePath and Certificates:EncryptionCertificatePath to existing files.");
                }

                options.UseAspNetCore()
                       .EnableAuthorizationEndpointPassthrough()
                       .EnableTokenEndpointPassthrough()
                       .EnableUserInfoEndpointPassthrough()
                       .EnableEndSessionEndpointPassthrough()
                       .EnableEndUserVerificationEndpointPassthrough()
                       .EnableStatusCodePagesIntegration();
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });
            
        // Configure Authorization
        services.AddAuthorization(options =>
        {
            var permissions = Core.Domain.Constants.Permissions.GetAll();
            foreach (var permission in permissions)
            {
                options.AddPolicy(permission, policy =>
                    policy.Requirements.Add(new global::Infrastructure.Authorization.PermissionRequirement(permission)));
            }

            options.AddPolicy(DataSourceAdministrationRequirement.InteractivePolicy, policy =>
                policy.AddRequirements(new DataSourceAdministrationRequirement(false)));
            options.AddPolicy(DataSourceAdministrationRequirement.AdministrationPolicy, policy =>
                policy.AddRequirements(new DataSourceAdministrationRequirement(true)));

            options.AddPolicy("HasAnyAdminAccess", policy =>
            {
                policy.Requirements.Add(new global::Infrastructure.Authorization.HasAnyPermissionRequirement(
                    Core.Domain.Constants.Permissions.Clients.Read,
                    Core.Domain.Constants.Permissions.Scopes.Read,
                    Core.Domain.Constants.Permissions.Users.Read,
                    Core.Domain.Constants.Permissions.Roles.Read,
                    Core.Domain.Constants.Permissions.Persons.Read,
                    Core.Domain.Constants.Permissions.Claims.Read,
                    Core.Domain.Constants.Permissions.Settings.Read,
                    Core.Domain.Constants.Permissions.Audit.Read
                ));
            });

            options.AddPolicy("PrometheusMetrics", policy =>
            {
                policy.Requirements.Add(new global::Infrastructure.Authorization.IpWhitelistRequirement());
            });
            options.AddPolicy("DependencyReadiness", policy => policy.RequireAssertion(context =>
            {
                if (context.Resource is not HttpContext httpContext) return false;
                return global::Infrastructure.Configuration.ForwardedHeadersHelper.IsTrustedReadinessAddress(
                    httpContext.Connection.RemoteIpAddress,
                    httpContext.RequestServices.GetRequiredService<IOptions<ProxyOptions>>().Value);
            }));
        });

        // Register Authorization Handlers
        services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, DataSourceAdministrationAuthorizationHandler>();
        services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, global::Infrastructure.Authorization.PermissionAuthorizationHandler>();
        services.AddScoped<global::Infrastructure.Authorization.IAdministrativeAuthorizationBoundary, global::Infrastructure.Authorization.AdministrativeAuthorizationBoundary>();
        services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, global::Infrastructure.Authorization.HasAnyPermissionAuthorizationHandler>();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, global::Infrastructure.Authorization.IpWhitelistAuthorizationHandler>();
        services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, global::Infrastructure.Authorization.ScopeAuthorizationHandler>();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, global::Infrastructure.Authorization.ScopeAuthorizationPolicyProvider>();
        
        return services;
    }

    public static IServiceCollection AddCustomPlatformServices(this IServiceCollection services, IConfiguration configuration, bool redisEnabled, string? redisConnectionString)
    {
        // Custom Vite Manifest Service
        services.AddSingleton<IViteManifestService, ViteManifestService>();

        // Add SignalR
        services.AddSignalR();

        // Turnstile Services
        services.AddSingleton<ITurnstileStateService, TurnstileStateService>();
        services.AddHostedService<CloudflareConnectivityService>();
        services.AddHttpClient<CloudflareConnectivityService>();

        // Cache Configuration
        if (redisEnabled && !string.IsNullOrEmpty(redisConnectionString))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
                options.InstanceName = configuration["Redis:InstanceName"] ?? "HybridIdP_";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        // Quartz.NET
        services.AddQuartz(options =>
        {
            options.UseSimpleTypeLoader();
            options.UseInMemoryStore();

            // Phase 18.4: PersonLifecycleJob - runs daily at midnight to process scheduled transitions
            var jobKey = new JobKey(
                global::Infrastructure.Jobs.PersonLifecycleJobConstants.JobName,
                global::Infrastructure.Jobs.PersonLifecycleJobConstants.JobGroup);

            options.AddJob<global::Infrastructure.Jobs.PersonLifecycleJob>(opts => opts.WithIdentity(jobKey));
            options.AddTrigger(opts => opts
                .ForJob(jobKey)
                .WithIdentity(global::Infrastructure.Jobs.PersonLifecycleJobConstants.TriggerName)
                .WithCronSchedule(global::Infrastructure.Jobs.PersonLifecycleJobConstants.DefaultCronSchedule)
                .WithDescription("Daily job to process Person lifecycle transitions (auto-activate/terminate)"));
        });
        services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);

        // Session (reuse cookieOptions from identity setup scope - re-read for clarity)
        services.AddSession(options =>
        {
            var cookieOpts = new Options.CookieOptions();
            configuration.GetSection(Options.CookieOptions.Section).Bind(cookieOpts);
            
            options.IdleTimeout = TimeSpan.FromMinutes(5); // Short timeout for login sessions
            options.IOTimeout = ConfirmedSessionStore.IoTimeout;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax; // Consistent with Identity cookies
            options.Cookie.IsEssential = true;
            options.Cookie.Name = cookieOpts.GetSessionCookieName();
        });
        services.AddTransient<Microsoft.AspNetCore.Session.ISessionStore, ConfirmedSessionStore>();

        // Antiforgery
        services.AddAntiforgery(options =>
        {
            var cookieOpts = new Options.CookieOptions();
            configuration.GetSection(Options.CookieOptions.Section).Bind(cookieOpts);
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax; // Changed from Strict to Lax to avoid issues during redirects
            options.Cookie.Name = cookieOpts.GetAntiforgeryCookieName();
            // Use X-XSRF-TOKEN header (standard name for SPAs like Angular/Vue)
            options.HeaderName = "X-XSRF-TOKEN";
        });

        // MVC & Localization support - using custom JSON localizer
        services.AddJsonLocalization(options =>
        {
            options.ResourcesPath = "Resources";
            options.AdditionalAssemblyPrefixes = [ "Infrastructure" ];
        });

        services.AddMvc()
            .AddViewLocalization(LanguageViewLocationExpanderFormat.Suffix)
            .AddDataAnnotationsLocalization(options =>
            {
                options.DataAnnotationLocalizerProvider = (type, factory) =>
                    factory.Create(typeof(SharedResource));
            });

        return services;
    }

    public static IServiceCollection AddCustomRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddRateLimiter(options => options.AddConcurrencyLimiter("dependency-readiness", limiter =>
        {
            limiter.PermitLimit = 2;
            limiter.QueueLimit = 0;
        }));
        var rateLimitingOptions = new RateLimitingOptions();
        configuration.GetSection(RateLimitingOptions.Section).Bind(rateLimitingOptions);
        var nativeRecoveryEnabled = configuration.GetValue<bool>(
            $"{ForgotPasswordRecoveryOptions.Section}:NativeRecoveryEnabled");
        if (nativeRecoveryEnabled && !rateLimitingOptions.Enabled)
        {
            throw new InvalidOperationException(
                "Native password recovery requires rate limiting to be enabled.");
        }

        if (rateLimitingOptions.Enabled)
        {
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                // Native OpenIddict handlers run during authentication, before MVC
                // endpoint policies can protect these requests.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                {
                    var path = httpContext.Request.Path.Value?.TrimEnd('/');
                    var device = string.Equals(path, "/connect/device", StringComparison.OrdinalIgnoreCase);
                    var verification = string.Equals(path, "/connect/verify", StringComparison.OrdinalIgnoreCase);
                    if (!device && !verification) return RateLimitPartition.GetNoLimiter("other");
                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"{(device ? "device" : "verification")}:ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = device ? rateLimitingOptions.TokenPermitLimit : rateLimitingOptions.AuthorizePermitLimit,
                            Window = TimeSpan.FromSeconds(device ? rateLimitingOptions.TokenWindowSeconds : rateLimitingOptions.AuthorizeWindowSeconds),
                            QueueLimit = rateLimitingOptions.QueueLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        });
                });
                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (string.Equals(context.HttpContext.Request.Path.Value?.TrimEnd('/'),
                        "/connect/device", StringComparison.OrdinalIgnoreCase))
                    {
                        context.HttpContext.Response.ContentType = "application/json";
                        context.HttpContext.Response.Headers.CacheControl = "no-store";
                        context.HttpContext.Response.Headers.Pragma = "no-cache";
                        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds)
                                .ToString(System.Globalization.CultureInfo.InvariantCulture);
                        await context.HttpContext.Response.WriteAsync(JsonSerializer.Serialize(new
                        {
                            error = OpenIddictConstants.Errors.TemporarilyUnavailable,
                            error_description = "Too many device authorization requests. Try again later."
                        }), cancellationToken);
                        return;
                    }
                    if (context.HttpContext.Request.Method == HttpMethods.Post &&
                        context.HttpContext.Request.Path.Equals(
                            "/api/operational-bootstrap/admin"))
                    {
                        context.HttpContext.Response.ContentType = "application/json";
                        await context.HttpContext.Response.WriteAsync(
                            JsonSerializer.Serialize(new
                            {
                                code = "operational_bootstrap_unavailable",
                                correlationId = Guid.NewGuid().ToString("N")
                            }),
                            cancellationToken);
                    }
                };

                // Default policy - per IP address, general purpose
                options.AddPolicy("default", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 60,
                            Window = TimeSpan.FromSeconds(60),
                            QueueLimit = rateLimitingOptions.QueueLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        }));
                
                // Login endpoint policy - per IP address
                options.AddPolicy("login", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = rateLimitingOptions.LoginPermitLimit,
                            Window = TimeSpan.FromSeconds(rateLimitingOptions.LoginWindowSeconds),
                            QueueLimit = rateLimitingOptions.QueueLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        }));
                
                // Token endpoint policy - per source IP. Client credentials have
                // not been authenticated at this middleware boundary and must not
                // create attacker-controlled limiter partitions.
                options.AddPolicy("token", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = rateLimitingOptions.TokenPermitLimit,
                            Window = TimeSpan.FromSeconds(rateLimitingOptions.TokenWindowSeconds),
                            QueueLimit = rateLimitingOptions.QueueLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        }));

                // Authorize endpoint policy - per source IP. The client ID has not
                // been validated at this middleware boundary and must not create
                // attacker-controlled limiter partitions.
                options.AddPolicy("authorize", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = rateLimitingOptions.AuthorizePermitLimit,
                            Window = TimeSpan.FromSeconds(rateLimitingOptions.AuthorizeWindowSeconds),
                            QueueLimit = rateLimitingOptions.QueueLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        }));
                
                // Admin API policy - per client ID or IP
                options.AddPolicy("admin-api", httpContext =>
                {
                    var clientId = httpContext.User?.FindFirst("client_id")?.Value;
                    if (string.IsNullOrEmpty(clientId))
                    {
                        clientId = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    }
                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: clientId,
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = rateLimitingOptions.AdminApiPermitLimit,
                            Window = TimeSpan.FromSeconds(rateLimitingOptions.AdminApiWindowSeconds),
                            QueueLimit = rateLimitingOptions.QueueLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        });
                });

                // Operational bootstrap policy - per IP address, defense in depth only
                options.AddPolicy("operational-bootstrap", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = Math.Max(
                                1,
                                rateLimitingOptions.OperationalBootstrapPermitLimit),
                            Window = TimeSpan.FromSeconds(Math.Max(
                                1,
                                rateLimitingOptions.OperationalBootstrapWindowSeconds)),
                            QueueLimit = 0,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                        }));
            });
        }
        return services;
    }
}
