using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Strings;
using Umbraco.Engage.Infrastructure.AbTesting.Models;
using Umbraco.Engage.Infrastructure.AbTesting.Repositories.Interfaces;

using uSync.BackOffice.Configuration;
using uSync.BackOffice.Services;
using uSync.BackOffice.SyncHandlers;
using uSync.BackOffice.SyncHandlers.Interfaces;
using uSync.BackOffice.SyncHandlers.Models;
using uSync.Core;

namespace uSync.Engage.Handlers;

[SyncHandler("engageAbTestHandler", "AB Tests", EngageConstants.Folders.AbTests, EngageConstants.Priorities.AbTests,
    Icon = "icon-split-alt", EntityType = EngageConstants.UdiEntityType.AbTest)]
public class AbTestHandler : EngageSyncHandlerBase<AbTest>, ISyncHandler
{
    private readonly IAbTestRepository _abTestRepository;

    public AbTestHandler(
        ILogger<SyncHandlerRoot<AbTest, AbTest>> logger,
        AppCaches appCaches,
        IShortStringHelper shortStringHelper,
        ISyncFileService syncFileService,
        ISyncEventService mutexService,
        ISyncConfigService uSyncConfig,
        ISyncItemFactory itemFactory,
        IAbTestRepository abTestRepository)
        : base(logger, appCaches, shortStringHelper, syncFileService, mutexService, uSyncConfig, itemFactory)
    {
        _abTestRepository = abTestRepository;
    }

    protected override IEnumerable<AbTest> GetAllItems()
        => _abTestRepository.GetAll();
}
