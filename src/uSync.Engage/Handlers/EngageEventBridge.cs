using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Engage.Infrastructure.AbTesting.Models;
using Umbraco.Engage.Infrastructure.Events;
using Umbraco.Extensions;

using uSync.BackOffice;
using uSync.BackOffice.Configuration;
using uSync.BackOffice.SyncHandlers;
using uSync.BackOffice.SyncHandlers.Interfaces;
using uSync.BackOffice.SyncHandlers.Models;
using uSync.Engage.Services;

namespace uSync.Engage.Handlers;

/// <summary>
///  passes Engage's own events on to the uSync handlers, so changes are exported on save.
/// </summary>
/// <remarks>
///  Engage raises these from its repositories (so for our imports too, which the handlers
///  ignore while uSync is paused) and doesn't go through Umbraco notifications. the 'Saving'
///  events are raised once, on the server that made the change, after it's committed.
///
///  Engage's event list is static, this registers once the site has started.
/// </remarks>
internal class EngageEventBridge :
    INotificationAsyncHandler<UmbracoApplicationStartedNotification>,
    IEventHandler<PersonaGroupSavingEvent>,
    IEventHandler<CustomerJourneyGroupSavingEvent>,
    IEventHandler<GoalsSavingEvent>,
    IEventHandler<CampaignGroupSavingEvent>,
    IEventHandler<SegmentSavingEvent>,
    IEventHandler<SegmentDeletingEvent>,
    IEventHandler<TrafficFilterSavingEvent>,
    IEventHandler<AbTestSavingEvent>,
    IEventHandler<AbTestVariantSavingEvent>
{
    private readonly SyncHandlerCollection _handlers;
    private readonly AbTestDeleteNotifier _abTestDeleteNotifier;
    private readonly ISyncConfigService _syncConfig;
    private readonly EngageReferenceMapper _referenceMapper;
    private readonly ILogger<EngageEventBridge> _logger;

    private bool _registering;

    public EngageEventBridge(
        SyncHandlerCollection handlers,
        AbTestDeleteNotifier abTestDeleteNotifier,
        ISyncConfigService syncConfig,
        EngageReferenceMapper referenceMapper,
        ILogger<EngageEventBridge> logger)
    {
        _handlers = handlers;
        _abTestDeleteNotifier = abTestDeleteNotifier;
        _syncConfig = syncConfig;
        _referenceMapper = referenceMapper;
        _logger = logger;
    }

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        // what's there now, so the first change after a restart can still spot a delete.
        foreach (var handler in _handlers.Handlers.OfType<IEngageSyncHandler>())
        {
            try
            {
                await handler.TakeSnapshotAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to read the current Engage items for {handler}", handler.GetType().Name);
            }
        }

        // Register replays the last event of each type raised since startup (e.g. by an import
        // at startup), those changes have already happened, so they're ignored here.
        _registering = true;
        try
        {
            SystemEventService.Register<PersonaGroupSavingEvent>(this);
            SystemEventService.Register<CustomerJourneyGroupSavingEvent>(this);
            SystemEventService.Register<GoalsSavingEvent>(this);
            SystemEventService.Register<CampaignGroupSavingEvent>(this);
            SystemEventService.Register<SegmentSavingEvent>(this);
            SystemEventService.Register<SegmentDeletingEvent>(this);
            SystemEventService.Register<TrafficFilterSavingEvent>(this);
            SystemEventService.Register<AbTestSavingEvent>(this);
            SystemEventService.Register<AbTestVariantSavingEvent>(this);
        }
        finally
        {
            _registering = false;
        }

        // Engage has no event for a deleted A/B test, see NotifyingAbTestRepository.
        _abTestDeleteNotifier.Deleted += AbTestsChanged;
    }

    public void Handle(PersonaGroupSavingEvent @event) => ItemsChanged<PersonaGroupHandler>();
    public void Handle(CustomerJourneyGroupSavingEvent @event) => ItemsChanged<CustomerJourneyGroupHandler>();
    public void Handle(GoalsSavingEvent @event) => ItemsChanged<GoalHandler>();
    public void Handle(CampaignGroupSavingEvent @event) => ItemsChanged<CampaignGroupHandler>();
    public void Handle(SegmentSavingEvent @event) => ItemsChanged<SegmentHandler>();
    public void Handle(SegmentDeletingEvent @event) => ItemsChanged<SegmentHandler>();
    public void Handle(TrafficFilterSavingEvent @event) => ItemsChanged<TrafficFilterHandler>();

    // projects raise no events of their own, a new test is usually the first thing in a new
    // project, so they're exported along with the tests.
    public void Handle(AbTestSavingEvent @event)
    {
        ItemsChanged<AbTestProjectHandler>();
        AbTestsChanged();
    }

    public void Handle(AbTestVariantSavingEvent @event) => AbTestsChanged();

    /// <remarks>
    ///  when a variant or test goes, Engage deletes its values from the test's pages in SQL,
    ///  without saving the content, so the pages are exported again here too. new variants
    ///  get their values the same way (Engage copies the page into them).
    /// </remarks>
    private void AbTestsChanged()
    {
        var tests = ItemsChanged<AbTestHandler>().OfType<AbTest>();
        var pages = tests.SelectMany(x => x.UmbracoPageVariants ?? []).Select(x => x.NodeId).Distinct().ToList();
        if (pages.Count == 0) return;

        var contentHandler = _handlers.Handlers.FirstOrDefault(x => x.EntityType == Constants.UdiEntityType.Document);
        if (contentHandler is null || !ExportsOnSave(contentHandler)) return;

        var folders = _syncConfig.GetFolders().Select(x => Path.Combine(x, contentHandler.DefaultFolder)).ToArray();

        foreach (var nodeId in pages)
        {
            try
            {
                var key = _referenceMapper.GetContentKey(nodeId);
                if (key is null) continue;

                contentHandler.ExportAsync(Udi.Create(Constants.UdiEntityType.Document, key.Value), folders, contentHandler.DefaultConfig)
                    .GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to export the content of A/B test page {nodeId}", nodeId);
            }
        }
    }

    // the same checks a handler makes before exporting on save.
    private bool ExportsOnSave(ISyncHandler handler)
    {
        var config = handler.DefaultConfig;
        if (!config.Enabled) return false;

        var group = string.IsNullOrWhiteSpace(config.Group) ? handler.Group : config.Group;
        var exportOnSave = _syncConfig.Settings.ExportOnSave;

        return (exportOnSave.InvariantContains(uSync.BackOffice.uSync.EverythingGroupName) || exportOnSave.InvariantContains(group))
            && HandlerActions.Save.IsValidAction(config.Actions);
    }

    // Engage's events are synchronous.
    private IReadOnlyCollection<object> ItemsChanged<THandler>() where THandler : IEngageSyncHandler
    {
        if (_registering) return [];

        return _handlers.Handlers.OfType<THandler>().FirstOrDefault()?
            .EngageItemsChangedAsync().GetAwaiter().GetResult() ?? [];
    }
}
