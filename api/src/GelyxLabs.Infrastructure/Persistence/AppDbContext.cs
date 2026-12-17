using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence.Configurations;
using GelyxLabs.Infrastructure.Persistence.Interceptors;

namespace GelyxLabs.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<AppUser, AppRole, Guid>
{
    private readonly AuditableEntityInterceptor _auditableInterceptor;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        AuditableEntityInterceptor auditableInterceptor)
        : base(options)
    {
        _auditableInterceptor = auditableInterceptor;
    }

    public new DbSet<AppUser> Users => Set<AppUser>();
    public new DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TwoFactorRecoveryCode> TwoFactorRecoveryCodes => Set<TwoFactorRecoveryCode>();
    public DbSet<AppModule> Modules => Set<AppModule>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadActivity> LeadActivities => Set<LeadActivity>();
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<MeetingInvitation> MeetingInvitations => Set<MeetingInvitation>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<Advisor> Advisors => Set<Advisor>();
    public DbSet<MeetingType> MeetingTypes => Set<MeetingType>();
    public DbSet<MeetingReminder> MeetingReminders => Set<MeetingReminder>();
    public DbSet<ClientProject> ClientProjects => Set<ClientProject>();
    public DbSet<ProjectIntake> ProjectIntakes => Set<ProjectIntake>();
    public DbSet<ProjectIntakeItem> ProjectIntakeItems => Set<ProjectIntakeItem>();
    public DbSet<FinalQuote> FinalQuotes => Set<FinalQuote>();
    public DbSet<QuoteSignature> QuoteSignatures => Set<QuoteSignature>();
    public DbSet<PaymentReceipt> PaymentReceipts => Set<PaymentReceipt>();
    public DbSet<PaymentMilestone> PaymentMilestones => Set<PaymentMilestone>();
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();
    public DbSet<CalendarSyncState> CalendarSyncStates => Set<CalendarSyncState>();
    public DbSet<NpsSurvey> NpsSurveys => Set<NpsSurvey>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<AgentConfig> AgentConfigs => Set<AgentConfig>();
    public DbSet<AgentVersion> AgentVersions => Set<AgentVersion>();
    public DbSet<AgentTool> AgentTools => Set<AgentTool>();
    public DbSet<Conversation> AiConversations => Set<Conversation>();
    public DbSet<Message> AiMessages => Set<Message>();
    public DbSet<AiUsageRecord> AiUsageRecords => Set<AiUsageRecord>();
    public DbSet<ToolExecution> AiToolExecutions => Set<ToolExecution>();
    public DbSet<KnowledgeDocument> AiKnowledgeDocuments => Set<KnowledgeDocument>();
    public DbSet<KnowledgeChunk> AiKnowledgeChunks => Set<KnowledgeChunk>();
    public DbSet<ChannelConnection> ChannelConnections => Set<ChannelConnection>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<FollowUpTask> FollowUpTasks => Set<FollowUpTask>();
    public DbSet<BillingProfile> BillingProfiles => Set<BillingProfile>();
    public DbSet<Invoice> Invoices => Set<Invoice>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableInterceptor);
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfiguration(new AppUserConfiguration());
        builder.ApplyConfiguration(new AppRoleConfiguration());
        builder.ApplyConfiguration(new RefreshTokenConfiguration());
        builder.ApplyConfiguration(new TwoFactorRecoveryCodeConfiguration());
        builder.ApplyConfiguration(new AppModuleConfiguration());
        builder.ApplyConfiguration(new PermissionConfiguration());
        builder.ApplyConfiguration(new RolePermissionConfiguration());
        builder.ApplyConfiguration(new AuditLogConfiguration());
        builder.ApplyConfiguration(new AppSettingConfiguration());
        builder.ApplyConfiguration(new ProjectConfiguration());
        builder.ApplyConfiguration(new LeadConfiguration());
        builder.ApplyConfiguration(new LeadActivityConfiguration());
        builder.ApplyConfiguration(new MeetingConfiguration());
        builder.ApplyConfiguration(new MeetingInvitationConfiguration());
        builder.ApplyConfiguration(new HolidayConfiguration());
        builder.ApplyConfiguration(new AdvisorConfiguration());
        builder.ApplyConfiguration(new MeetingTypeConfiguration());
        builder.ApplyConfiguration(new MeetingReminderConfiguration());
        builder.ApplyConfiguration(new ClientProjectConfiguration());
        builder.ApplyConfiguration(new ProjectIntakeConfiguration());
        builder.ApplyConfiguration(new ProjectIntakeItemConfiguration());
        builder.ApplyConfiguration(new FinalQuoteConfiguration());
        builder.ApplyConfiguration(new QuoteSignatureConfiguration());
        builder.ApplyConfiguration(new PaymentReceiptConfiguration());
        builder.ApplyConfiguration(new PaymentMilestoneConfiguration());
        builder.ApplyConfiguration(new StoredFileConfiguration());
        builder.ApplyConfiguration(new CatalogItemConfiguration());
        builder.ApplyConfiguration(new NotificationConfiguration());
        builder.ApplyConfiguration(new NotificationReadConfiguration());
        builder.ApplyConfiguration(new CalendarSyncStateConfiguration());
        builder.ApplyConfiguration(new NpsSurveyConfiguration());
        builder.ApplyConfiguration(new WorkspaceConfiguration());
        builder.ApplyConfiguration(new AgentConfigConfiguration());
        builder.ApplyConfiguration(new AgentVersionConfiguration());
        builder.ApplyConfiguration(new AgentToolConfiguration());
        builder.ApplyConfiguration(new ConversationConfiguration());
        builder.ApplyConfiguration(new MessageConfiguration());
        builder.ApplyConfiguration(new AiUsageRecordConfiguration());
        builder.ApplyConfiguration(new ToolExecutionConfiguration());
        builder.ApplyConfiguration(new KnowledgeDocumentConfiguration());
        builder.ApplyConfiguration(new KnowledgeChunkConfiguration());
        builder.ApplyConfiguration(new ChannelConnectionConfiguration());
        builder.ApplyConfiguration(new WebhookEventConfiguration());
        builder.ApplyConfiguration(new OutboxMessageConfiguration());
        builder.ApplyConfiguration(new FollowUpTaskConfiguration());
        builder.ApplyConfiguration(new BillingProfileConfiguration());
        builder.ApplyConfiguration(new InvoiceConfiguration());

        builder.HasDefaultSchema("public");
    }
}
