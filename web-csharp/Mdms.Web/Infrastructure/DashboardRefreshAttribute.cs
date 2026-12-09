namespace Mdms.Web.Infrastructure;

/// <summary>Marks same-origin background reads that should not count as user activity.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class DashboardRefreshAttribute : Attribute;
