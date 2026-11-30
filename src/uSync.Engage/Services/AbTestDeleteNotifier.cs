using Microsoft.Extensions.DependencyInjection;

using Umbraco.Engage.Infrastructure.AbTesting.Models;
using Umbraco.Engage.Infrastructure.AbTesting.Repositories.Interfaces;

namespace uSync.Engage.Services;

/// <summary>
///  raised when an A/B test is deleted.
/// </summary>
/// <remarks>
///  Engage has no event for this, so <see cref="NotifyingAbTestRepository"/> wraps its
///  repository and tells us. kept apart from the handlers, which need the repository too.
/// </remarks>
public class AbTestDeleteNotifier
{
    public event Action? Deleted;

    internal void RaiseDeleted() => Deleted?.Invoke();
}

/// <summary>
///  Engage's A/B test repository, with a <see cref="AbTestDeleteNotifier.Deleted"/> after a delete.
/// </summary>
internal class NotifyingAbTestRepository : IAbTestRepository
{
    private readonly IAbTestRepository _inner;
    private readonly AbTestDeleteNotifier _notifier;

    public NotifyingAbTestRepository(IAbTestRepository inner, AbTestDeleteNotifier notifier)
    {
        _inner = inner;
        _notifier = notifier;
    }

    public void Delete(long abTestId)
    {
        _inner.Delete(abTestId);
        _notifier.RaiseDeleted();
    }

    public void Delete(Guid key)
    {
        _inner.Delete(key);
        _notifier.RaiseDeleted();
    }

    public void Save(AbTest test) => _inner.Save(test);
    public void DeleteVariantPropertyData(long testId) => _inner.DeleteVariantPropertyData(testId);
    public AbTest? GetById(long id) => _inner.GetById(id);
    public AbTest? GetById(Guid key) => _inner.GetById(key);
    public IEnumerable<AbTest> GetAll() => _inner.GetAll();
    public IEnumerable<AbTest> GetAllForContent(int contentId, string? culture = null) => _inner.GetAllForContent(contentId, culture);
    public IEnumerable<AbTest> GetAllForContentType(int contentTypeId, string? culture = null) => _inner.GetAllForContentType(contentTypeId, culture);

    /// <summary>
    ///  wrap Engage's registration of the repository, when it's one we know how to build.
    /// </summary>
    internal static void Decorate(IServiceCollection services)
    {
        var descriptor = services.LastOrDefault(x => x.ServiceType == typeof(IAbTestRepository));
        if (descriptor?.ImplementationType is null || descriptor.IsKeyedService) return;

        var implementationType = descriptor.ImplementationType;
        services.Remove(descriptor);
        services.Add(new ServiceDescriptor(typeof(IAbTestRepository),
            sp => new NotifyingAbTestRepository(
                (IAbTestRepository)ActivatorUtilities.CreateInstance(sp, implementationType),
                sp.GetRequiredService<AbTestDeleteNotifier>()),
            descriptor.Lifetime));
    }
}
