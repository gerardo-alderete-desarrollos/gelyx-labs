namespace GelyxLabs.Api;

using GelyxLabs.Application.Abstractions.Calendar;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Abstractions.Messaging;
using GelyxLabs.Application.Abstractions.Token;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Api.Services.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

public static class DependencyInjection
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration? configuration = null, IHostEnvironment? environment = null)
    {
        services.AddScoped<ITokenService, Services.Identity.TokenService>();
        services.AddScoped<IRefreshTokenService, Services.Identity.RefreshTokenService>();
        IConfiguration emailConfiguration = (IConfiguration?)configuration?.GetSection(EmailOptions.SectionName)
            ?? new ConfigurationBuilder().Build();
        services.AddOptions<EmailOptions>()
            .Bind(emailConfiguration)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
        services.AddHttpClient<ResendEmailSender>(client => client.BaseAddress = new Uri("https://api.resend.com/"));
        services.AddHttpClient<GmailApiEmailSender>();
        services.AddHttpClient<Services.Calendar.GoogleCalendarService>();
        services.AddScoped<IGoogleCalendar>(sp => sp.GetRequiredService<Services.Calendar.GoogleCalendarService>());
        services.AddScoped<ICalendarSynchronizer, CalendarSynchronizer>();
        services.AddHostedService<Services.Meetings.CalendarSyncBackgroundService>();
        services.AddHostedService<Services.Meetings.MeetingReminderService>();
        services.AddHostedService<Services.ClientProjects.IntakeReminderService>();
        if (environment is null || !environment.IsEnvironment("Testing"))
        {
            // The outbox poller is deterministic in production; integration tests exercise it by hand.
            services.AddHostedService<Services.GelyxAi.OutboxProcessorService>();
            services.AddHostedService<Services.GelyxAi.ConversationRetentionService>();
            services.AddHostedService<Services.GelyxAi.AiCostAlertService>();
        }
        IConfiguration whatsAppConfiguration = (IConfiguration?)configuration?.GetSection(Services.Messaging.WhatsAppOptions.SectionName)
            ?? new ConfigurationBuilder().Build();
        services.AddOptions<Services.Messaging.WhatsAppOptions>().Bind(whatsAppConfiguration);
        services.AddHttpClient<Services.Messaging.WhatsAppCloudSender>();
        services.AddScoped<IWhatsAppSender>(sp => sp.GetRequiredService<Services.Messaging.WhatsAppCloudSender>());
        services.AddScoped<SmtpEmailSender>();
        services.AddScoped<LoggingEmailSender>();
        services.AddScoped<IEmailSender>(serviceProvider =>
        {
            var provider = serviceProvider.GetRequiredService<IOptions<EmailOptions>>().Value.Provider;
            return provider.ToLowerInvariant() switch
            {
                "resend" => serviceProvider.GetRequiredService<ResendEmailSender>(),
                "smtp" => serviceProvider.GetRequiredService<SmtpEmailSender>(),
                "gmailapi" => serviceProvider.GetRequiredService<GmailApiEmailSender>(),
                _ => serviceProvider.GetRequiredService<LoggingEmailSender>()
            };
        });
        services.AddSingleton<EmailQueueService>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueueService>());
        services.AddHostedService(sp => sp.GetRequiredService<EmailQueueService>());
        return services;
    }
}
