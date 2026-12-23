namespace GelyxLabs.Application;

using GelyxLabs.Application.Abstractions.Dispatching;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddTransient<IDispatcher, Dispatcher>();
        services.Scan(scan => scan.FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo(typeof(Abstractions.Cqrs.ICommandHandler<>)))
            .AsImplementedInterfaces()
            .WithTransientLifetime());
        services.Scan(scan => scan.FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo(typeof(Abstractions.Cqrs.ICommandHandler<,>)))
            .AsImplementedInterfaces()
            .WithTransientLifetime());
        services.Scan(scan => scan.FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo(typeof(Abstractions.Cqrs.IQueryHandler<,>)))
            .AsImplementedInterfaces()
            .WithTransientLifetime());
        services.Scan(scan => scan.FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo(typeof(IModuleDefinition)))
            .As<IModuleDefinition>()
            .WithTransientLifetime());
        services.AddScoped<Features.ClientProjects.IProjectStatusAutomation, Features.ClientProjects.ProjectStatusAutomation>();
        services.AddScoped<Features.GelyxAi.IAgentOrchestrator, Features.GelyxAi.AgentOrchestrator>();
        services.AddScoped<Features.GelyxAi.IAiToolRegistry, Features.GelyxAi.AiToolRegistry>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.GetServiceCatalogTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.RecommendServiceTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.CreateLeadTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.GetBookingLinkTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.RequestHumanContactTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.SearchLeadsTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.GetLeadDetailsTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.SummarizeConversationTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.GetPendingFollowUpsTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.CreateFollowUpTaskTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.DraftFollowUpEmailTool>();
        services.AddScoped<Features.GelyxAi.IAiTool, Features.GelyxAi.GetSalesMetricsTool>();
        return services;
    }
}
