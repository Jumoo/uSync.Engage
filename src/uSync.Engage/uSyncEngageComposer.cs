using Microsoft.Extensions.DependencyInjection;

using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Infrastructure.Manifest;
using Umbraco.Engage.Common.Composing;

using uSync.BackOffice;
using uSync.Core.Extensions;
using uSync.Core.Mapping;
using uSync.Engage.Handlers;
using uSync.Engage.Services;

namespace uSync.Engage;

[ComposeAfter(typeof(UmbracoEngageApplicationComposer))]
public class uSyncEngageComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.AdduSyncEngage();
    }
}

public static class BuilderuSyncEngageExtension
{
    public static IUmbracoBuilder AdduSyncEngage(this IUmbracoBuilder builder)
    {
        // uSync only runs where the backoffice does.
        if (builder.IsUmbracoBackOfficeEnabled() is false)
            return builder;

        builder.AdduSync();

        builder.Services.AddSingleton<EngageReferenceMapper>();
        builder.Services.AddSingleton<AbTestReader>();

        // Engage raises no event when an A/B test is deleted, this tells us instead.
        builder.Services.AddSingleton<AbTestDeleteNotifier>();
        NotifyingAbTestRepository.Decorate(builder.Services);

        // A/B test variant segments are named after Engage's numeric ids, this writes them
        // with the variant's key in the uSync files.
        builder.WithCollectionBuilder<SyncSegmentMapperCollectionBuilder>()
            .Add<AbTestSegmentMapper>();

        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, EngageEventBridge>();

        foreach (var entityType in EngageConstants.UdiEntityType.All)
        {
            UdiParser.RegisterUdiType(entityType, UdiType.GuidUdi);
        }

        // uSync.Complete's push and pull menus only show when the backoffice entity type
        // parses as a udi, so Engage's own name for journeys has to be known as well.
        UdiParser.RegisterUdiType(EngageConstants.ClientEntityType.CustomerJourneyGroup, UdiType.GuidUdi);

        builder.Services.AddSingleton<IPackageManifestReader, uSyncEngageManifestReader>();

        return builder;
    }
}
