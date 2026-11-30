using System.Xml.Linq;

using Microsoft.Extensions.Logging;

using Umbraco.Engage.Infrastructure.AbTesting.Project;

using uSync.Core;
using uSync.Core.Models;
using uSync.Core.Serialization;

namespace uSync.Engage.Serializers;

/// <remarks>
///  a project is only a name and description, the tests in it are their own items
///  (they point at the project by key).
/// </remarks>
[SyncSerializer("6B0E3B0B-8C51-4E0B-9C8B-4E7A3C2B5D11", "Engage A/B Test Project Serializer", EngageConstants.ItemTypes.AbTestProject)]
public class AbTestProjectSerializer : EngageSerializerBase<AbTestProject>
{
    private readonly IAbTestProjectRepository _projectRepository;

    public AbTestProjectSerializer(
        ILogger<SyncSerializerRoot<AbTestProject>> logger,
        IAbTestProjectRepository projectRepository)
        : base(logger)
    {
        _projectRepository = projectRepository;
    }

    public override Guid ItemKey(AbTestProject item) => item.Key;

    public override string ItemAlias(AbTestProject item) => item.Name;

    protected override Task<AbTestProject?> FindByKeyAsync(Guid key)
        => Task.FromResult(_projectRepository.GetById(key));

    protected override Task<AbTestProject?> FindByNameAsync(string name)
        => Task.FromResult(_projectRepository.GetAll().FirstOrDefault(x => name.Equals(x.Name, StringComparison.OrdinalIgnoreCase)));

    public override Task SaveItemAsync(AbTestProject item)
    {
        if (item.Id == 0)
            _projectRepository.Create(item);
        else
            _projectRepository.Update(item);

        return Task.CompletedTask;
    }

    public override Task DeleteItemAsync(AbTestProject item)
    {
        _projectRepository.Delete(item.Key);
        return Task.CompletedTask;
    }

    protected override Task<SyncAttempt<XElement>> SerializeCoreAsync(AbTestProject item, SyncSerializerOptions options)
    {
        var node = InitializeBaseNode(item, item.Name);

        node.Add(new XElement("Info",
            new XElement("Name", item.Name),
            new XElement("Description", item.Description ?? string.Empty),
            new XElement("Archived", item.Archived)));

        return Task.FromResult(SucceedExport(item.Name, node));
    }

    protected override async Task<SyncAttempt<AbTestProject>> DeserializeCoreAsync(XElement node, SyncSerializerOptions options)
    {
        var key = node.GetKey();
        var alias = node.GetAlias();

        var existing = await FindItemAsync(node);
        var info = node.Element("Info");

        // the project's properties are read only, so it's built new each time.
        var project = new AbTestProject(
            existing?.Id ?? 0,
            existing?.Key ?? key,
            info?.Element("Name").ValueOrDefault(alias) ?? alias,
            info?.Element("Description").ValueOrDefault(string.Empty) ?? string.Empty,
            existing?.Created ?? DateTime.UtcNow,
            existing?.CreatedByUmbracoUserKey ?? ImportUserKey,
            false,
            info?.Element("Archived").ValueOrDefault(false) ?? false,
            DateTime.UtcNow,
            ImportUserKey,
            existing?.AbTests ?? []);

        await SaveItemAsync(project);

        return Succeed(alias, _projectRepository.GetById(project.Key) ?? project, []);
    }
}
