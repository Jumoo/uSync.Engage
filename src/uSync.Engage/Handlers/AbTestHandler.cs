using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Strings;
using Umbraco.Engage.Infrastructure.AbTesting.Models;

using uSync.BackOffice.Configuration;
using uSync.BackOffice.Services;
using uSync.BackOffice.SyncHandlers;
using uSync.BackOffice.SyncHandlers.Interfaces;
using uSync.BackOffice.SyncHandlers.Models;
using uSync.Core;
using uSync.Engage.Services;

namespace uSync.Engage.Handlers;

[SyncHandler("engageAbTestHandler", "AB Tests", EngageConstants.Folders.AbTests, EngageConstants.Priorities.AbTests,
    Icon = "icon-split-alt", EntityType = EngageConstants.UdiEntityType.AbTest)]
public class AbTestHandler : EngageSyncHandlerBase<AbTest>, ISyncHandler
{
    private readonly AbTestReader _abTestReader;

    public AbTestHandler(
        ILogger<SyncHandlerRoot<AbTest, AbTest>> logger,
        AppCaches appCaches,
        IShortStringHelper shortStringHelper,
        ISyncFileService syncFileService,
        ISyncEventService mutexService,
        ISyncConfigService uSyncConfig,
        ISyncItemFactory itemFactory,
        AbTestReader abTestReader)
        : base(logger, appCaches, shortStringHelper, syncFileService, mutexService, uSyncConfig, itemFactory)
    {
        _abTestReader = abTestReader;
    }

    // not IAbTestRepository.GetAll(), which is a cache that misses new variants.
    protected override IEnumerable<AbTest> GetAllItems()
        => _abTestReader.GetAll();
}
