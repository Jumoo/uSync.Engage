using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Strings;
using Umbraco.Engage.Infrastructure.AbTesting.Project;

using uSync.BackOffice.Configuration;
using uSync.BackOffice.Services;
using uSync.BackOffice.SyncHandlers;
using uSync.BackOffice.SyncHandlers.Interfaces;
using uSync.BackOffice.SyncHandlers.Models;
using uSync.Core;

namespace uSync.Engage.Handlers;

/// <remarks>
///  Engage raises no event when a project is saved, so projects are only exported by a full
///  export (or when a test in them is saved, see <see cref="AbTestHandler"/>).
/// </remarks>
[SyncHandler("engageAbTestProjectHandler", "AB Projects", EngageConstants.Folders.AbTestProjects, EngageConstants.Priorities.AbTestProjects,
    Icon = "icon-folder", EntityType = EngageConstants.UdiEntityType.AbTestProject)]
public class AbTestProjectHandler : EngageSyncHandlerBase<AbTestProject>, ISyncHandler
{
    private readonly IAbTestProjectRepository _projectRepository;

    public AbTestProjectHandler(
        ILogger<SyncHandlerRoot<AbTestProject, AbTestProject>> logger,
        AppCaches appCaches,
        IShortStringHelper shortStringHelper,
        ISyncFileService syncFileService,
        ISyncEventService mutexService,
        ISyncConfigService uSyncConfig,
        ISyncItemFactory itemFactory,
        IAbTestProjectRepository projectRepository)
        : base(logger, appCaches, shortStringHelper, syncFileService, mutexService, uSyncConfig, itemFactory)
    {
        _projectRepository = projectRepository;
    }

    protected override IEnumerable<AbTestProject> GetAllItems()
        => _projectRepository.GetAll();
}
