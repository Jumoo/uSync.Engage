using Umbraco.Engage.Infrastructure.Analytics.Goals;
using Umbraco.Engage.Infrastructure.Analytics.TrafficFilters.Models;
using Umbraco.Engage.Infrastructure.Personalization.Campaign;
using Umbraco.Engage.Infrastructure.Personalization.CustomerJourney;
using Umbraco.Engage.Infrastructure.Personalization.Personas;
using Umbraco.Engage.Infrastructure.Personalization.Segments;

using Umbraco.Cms.Core;

using uSync.Core;
using uSync.Core.Dependency;
using uSync.Core.Sync;
using uSync.Engage.Services;

namespace uSync.Engage.Sync;

// document type and user group permissions have no menu of their own in Engage's
// backoffice, so there is nothing to push them from.

[SyncItemManager(EngageConstants.UdiEntityType.PersonaGroup)]
public class PersonaGroupSyncItemManager : EngageSyncItemManagerBase<PersonaGroup>
{
    public PersonaGroupSyncItemManager(ISyncItemFactory itemFactory)
        : base(itemFactory)
    { }

    protected override string Icon => "icon-users";
}

[SyncItemManager(EngageConstants.UdiEntityType.CustomerJourneyGroup)]
public class CustomerJourneyGroupSyncItemManager : EngageSyncItemManagerBase<CustomerJourneyGroup>
{
    public CustomerJourneyGroupSyncItemManager(ISyncItemFactory itemFactory)
        : base(itemFactory)
    { }

    // ours first: the base class builds the item's udi from the first one.
    public override string[] EntityTypes => [
        EngageConstants.UdiEntityType.CustomerJourneyGroup,
        EngageConstants.ClientEntityType.CustomerJourneyGroup];

    protected override string Icon => "icon-footprints";
}

[SyncItemManager(EngageConstants.UdiEntityType.Goal)]
public class GoalSyncItemManager : EngageSyncItemManagerBase<IGoal>
{
    public GoalSyncItemManager(ISyncItemFactory itemFactory)
        : base(itemFactory)
    { }

    protected override string Icon => "icon-target";
}

[SyncItemManager(EngageConstants.UdiEntityType.CampaignGroup)]
public class CampaignGroupSyncItemManager : EngageSyncItemManagerBase<CampaignGroup>
{
    public CampaignGroupSyncItemManager(ISyncItemFactory itemFactory)
        : base(itemFactory)
    { }

    protected override string Icon => "icon-megaphone";
}

[SyncItemManager(EngageConstants.UdiEntityType.Segment)]
public class SegmentSyncItemManager : EngageSyncItemManagerBase<Segment>
{
    public SegmentSyncItemManager(ISyncItemFactory itemFactory)
        : base(itemFactory)
    { }

    protected override string Icon => "icon-filter";
}

[SyncItemManager(EngageConstants.UdiEntityType.TrafficFilter)]
public class TrafficFilterSyncItemManager : EngageSyncItemManagerBase<TrafficFilter>
{
    public TrafficFilterSyncItemManager(ISyncItemFactory itemFactory)
        : base(itemFactory)
    { }

    protected override string Icon => "icon-block";
}

/// <remarks>
///  a project is a folder for its tests, so they're its children: "Include children" in
///  Publisher's push and pull dialogs (on by default) sends them with the project. Engage's
///  A/B test editor has no actions menu, so this is how a test is pushed.
/// </remarks>
[SyncItemManager(EngageConstants.UdiEntityType.AbTestProject)]
public class AbTestProjectSyncItemManager : EngageSyncItemManagerBase<Umbraco.Engage.Infrastructure.AbTesting.Project.AbTestProject>
{
    private readonly AbTestReader _abTestReader;

    public AbTestProjectSyncItemManager(ISyncItemFactory itemFactory, AbTestReader abTestReader)
        : base(itemFactory)
    {
        _abTestReader = abTestReader;
    }

    protected override string Icon => "icon-folder";

    protected override Task<IEnumerable<SyncItem>> GetDescendantsAsync(SyncItem item, DependencyFlags flags)
    {
        if (item.Udi is not GuidUdi projectUdi) return Task.FromResult(Enumerable.Empty<SyncItem>());

        return Task.FromResult<IEnumerable<SyncItem>>(_abTestReader.GetAll()
            .Where(x => x.ProjectKey == projectUdi.Guid)
            .OrderBy(x => x.Key)
            .Select(x => new SyncItem(flags)
            {
                Name = x.Name ?? x.Key.ToString(),
                Icon = "icon-split-alt",
                Udi = Udi.Create(EngageConstants.UdiEntityType.AbTest, x.Key)
            })
            .ToList());
    }
}

[SyncItemManager(EngageConstants.UdiEntityType.AbTest)]
public class AbTestSyncItemManager : EngageSyncItemManagerBase<Umbraco.Engage.Infrastructure.AbTesting.Models.AbTest>
{
    public AbTestSyncItemManager(ISyncItemFactory itemFactory)
        : base(itemFactory)
    { }

    protected override string Icon => "icon-split-alt";
}
