using System.Globalization;
using System.Xml.Linq;

using Microsoft.Extensions.Logging;

using Umbraco.Engage.Infrastructure.AbTesting;
using Umbraco.Engage.Infrastructure.AbTesting.Enums;
using Umbraco.Engage.Infrastructure.AbTesting.Models;
using Umbraco.Engage.Infrastructure.AbTesting.Repositories.Interfaces;
using Umbraco.Engage.Infrastructure.Analytics.Goals;

using uSync.Core;
using uSync.Core.Models;
using uSync.Core.Serialization;
using uSync.Engage.Services;

namespace uSync.Engage.Serializers;

/// <summary>
///  an A/B test's set up: its variants, the pages or document types it runs on, its goal and
///  its schedule.
/// </summary>
/// <remarks>
///  only the configuration is synced. results (visitors, pageviews, the winner, whether
///  and when it was completed or stopped) belong to the site they were recorded on, so an
///  import keeps whatever this site already has for them.
///
///  variants, pages and document types are matched on key by Engage, but saved by their
///  row id, so this site's ids are copied onto them before saving.
///
///  removing a variant (or the test) makes Engage delete that variant's segment values from
///  the test's pages.
/// </remarks>
[SyncSerializer("1E3C2D4F-7A6B-4C5D-8E9F-0A1B2C3D4E5F", "Engage A/B Test Serializer", EngageConstants.ItemTypes.AbTest)]
public class AbTestSerializer : EngageSerializerBase<AbTest>
{
    private readonly IAbTestRepository _abTestRepository;
    private readonly IGoalService _goalService;
    private readonly IAbTestingSegmentNameProvider _segmentNameProvider;
    private readonly EngageReferenceMapper _referenceMapper;
    private readonly AbTestSegmentMapper _segmentMapper;
    private readonly AbTestReader _abTestReader;

    public AbTestSerializer(
        ILogger<SyncSerializerRoot<AbTest>> logger,
        IAbTestRepository abTestRepository,
        IGoalService goalService,
        IAbTestingSegmentNameProvider segmentNameProvider,
        EngageReferenceMapper referenceMapper,
        AbTestSegmentMapper segmentMapper,
        AbTestReader abTestReader)
        : base(logger)
    {
        _abTestRepository = abTestRepository;
        _abTestReader = abTestReader;
        _goalService = goalService;
        _segmentNameProvider = segmentNameProvider;
        _referenceMapper = referenceMapper;
        _segmentMapper = segmentMapper;
    }

    public override Guid ItemKey(AbTest item) => item.Key;

    public override string ItemAlias(AbTest item) => item.Name ?? item.Key.ToString();

    protected override Task<AbTest?> FindByKeyAsync(Guid key)
        => Task.FromResult(_abTestRepository.GetById(key));

    protected override Task<AbTest?> FindByNameAsync(string name)
        => Task.FromResult(_abTestReader.GetAll().FirstOrDefault(x => name.Equals(x.Name, StringComparison.OrdinalIgnoreCase)));

    public override Task SaveItemAsync(AbTest item)
    {
        _abTestRepository.Save(item);
        return Task.CompletedTask;
    }

    public override Task DeleteItemAsync(AbTest item)
    {
        _abTestRepository.Delete(item.Key);
        return Task.CompletedTask;
    }

    protected override Task<SyncAttempt<XElement>> SerializeCoreAsync(AbTest item, SyncSerializerOptions options)
    {
        var alias = ItemAlias(item);
        var node = InitializeBaseNode(item, alias);

        node.Add(new XElement("Info",
            new XElement("Name", item.Name ?? string.Empty),
            new XElement("Description", item.Description ?? string.Empty),
            new XElement("TestType", item.TestType?.ToString() ?? string.Empty),
            new XElement("Project", item.ProjectKey?.ToString() ?? string.Empty),
            new XElement("Goal", item.Goal?.Key.ToString() ?? string.Empty),
            new XElement("ParticipationPercentage", FormatNumber(item.ParticipationPercentage)),
            new XElement("MinimumDetectableEffect", FormatNumber(item.MinimumDetectableEffect)),
            new XElement("EstimatedDailyVisitors", item.EstimatedDailyVisitors?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
            new XElement("BaselineConversionRate", FormatNumber(item.BaselineConversionRate)),
            new XElement("ViableVisitorThreshold", item.ViableVisitorThreshold?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
            new XElement("StartTime", FormatDate(item.StartTime)),
            new XElement("EndTime", FormatDate(item.EndTime))));

        var variants = new XElement("Variants");
        // not by Created, which isn't synced: a variant added later on one site is created
        // with the others on the next.
        foreach (var variant in item.Variants.OrderByDescending(x => x.IsBenchmark).ThenBy(x => x.Key))
        {
            variants.Add(new XElement("Variant",
                new XAttribute("Key", variant.Key),
                new XAttribute("Benchmark", variant.IsBenchmark),
                new XElement("Name", variant.Name ?? string.Empty),
                new XElement("Description", variant.Description ?? string.Empty),
                new XElement("RedirectNode", variant.RedirectNodeKey?.ToString() ?? string.Empty),
                new XElement("IsDisabled", variant.IsDisabled),
                new XElement("Css", new XCData(variant.Css ?? string.Empty)),
                new XElement("Javascript", new XCData(variant.Javascript ?? string.Empty))));
        }
        node.Add(variants);

        var pages = new XElement("Pages");
        foreach (var page in item.UmbracoPageVariants.OrderBy(x => x.Key))
        {
            pages.Add(new XElement("Page",
                new XAttribute("Key", page.Key),
                new XAttribute("Culture", page.Culture ?? string.Empty),
                _referenceMapper.GetContentKey(page.NodeId)?.ToString() ?? string.Empty));
        }
        node.Add(pages);

        var contentTypes = new XElement("ContentTypes");
        foreach (var contentType in item.ContentTypes.OrderBy(x => x.Key))
        {
            contentTypes.Add(new XElement("ContentType",
                new XAttribute("Key", contentType.Key),
                new XAttribute("Culture", contentType.Culture ?? string.Empty),
                _referenceMapper.GetDocumentTypeKey(contentType.ContentTypeId)?.ToString() ?? string.Empty));
        }
        node.Add(contentTypes);

        return Task.FromResult(SucceedExport(alias, node));
    }

    protected override async Task<SyncAttempt<AbTest>> DeserializeCoreAsync(XElement node, SyncSerializerOptions options)
    {
        var key = node.GetKey();
        var alias = node.GetAlias();
        var changes = new List<uSyncChange>();

        var variantNodes = node.Element("Variants")?.Elements("Variant").ToList() ?? [];
        if (variantNodes.Count == 0)
        {
            // saving a test with no variants would make Engage delete every variant's content.
            return SyncAttempt<AbTest>.Fail(alias, ChangeType.Fail, "The file has no variants, the test was not imported");
        }

        var existing = await FindItemAsync(node);
        var info = node.Element("Info");

        var test = new AbTest
        {
            Id = existing?.Id ?? 0,
            Key = existing?.Key ?? key,
            Name = info?.Element("Name").ValueOrDefault(alias) ?? alias,
            Description = info?.Element("Description").ValueOrDefault(string.Empty),
            TestType = GetNullableEnum<AbTestType>(info?.Element("TestType")),
            ProjectKey = GetNullableGuid(info?.Element("Project")),
            ParticipationPercentage = GetNullableFloat(info?.Element("ParticipationPercentage")),
            MinimumDetectableEffect = GetNullableFloat(info?.Element("MinimumDetectableEffect")),
            EstimatedDailyVisitors = GetNullableInt(info?.Element("EstimatedDailyVisitors")),
            BaselineConversionRate = GetNullableFloat(info?.Element("BaselineConversionRate")),
            ViableVisitorThreshold = GetNullableInt(info?.Element("ViableVisitorThreshold")),
            StartTime = GetNullableDate(info?.Element("StartTime")),
            EndTime = GetNullableDate(info?.Element("EndTime")),
            Created = existing?.Created ?? DateTime.UtcNow,
            CreatedByUmbracoUserKey = existing?.CreatedByUmbracoUserKey ?? ImportUserKey,

            // results: kept from this site.
            IsCompleted = existing?.IsCompleted ?? false,
            CompletedOn = existing?.CompletedOn,
            CompletedByUmbracoUserKey = existing?.CompletedByUmbracoUserKey,
            StoppedByUmbracoUserKey = existing?.StoppedByUmbracoUserKey,
            Winner = existing?.Winner,
        };

        var goalKey = GetNullableGuid(info?.Element("Goal"));
        if (goalKey is not null)
        {
            test.Goal = _goalService.GetById(goalKey.Value);
            if (test.Goal is null)
                changes.Add(uSyncChange.Warning("Goal", goalKey.Value.ToString(), $"Goal {goalKey} not found, the test has no goal"));
        }

        test.Variants = [.. variantNodes.Select(x => CreateVariant(x, test, existing))];
        test.UmbracoPageVariants = [.. GetPages(node.Element("Pages"), test, existing, changes)];
        test.ContentTypes = [.. GetContentTypes(node.Element("ContentTypes"), test, changes)];

        _abTestRepository.Save(test);

        var saved = _abTestRepository.GetById(test.Key) ?? test;

        // content imported before this test's variants existed is still on the key form of
        // their segments.
        foreach (var page in _segmentMapper.MoveKeyedValues(saved))
        {
            changes.Add(uSyncChange.Update("Variant content", page, "key segment", "variant segment"));
        }

        return Succeed(alias, saved, changes);
    }

    private AbTestVariant CreateVariant(XElement node, AbTest test, AbTest? existingTest)
    {
        var key = node.Attribute("Key").ValueOrDefault(Guid.Empty);
        var existing = existingTest?.Variants.FirstOrDefault(x => x.Key == key);
        var isDisabled = node.Element("IsDisabled").ValueOrDefault(false);

        return new AbTestVariant(_segmentNameProvider)
        {
            Id = existing?.Id ?? 0,
            Key = key,
            AbTest = test,
            Name = node.Element("Name").ValueOrDefault(string.Empty),
            Description = node.Element("Description").ValueOrDefault(string.Empty),
            RedirectNodeKey = GetNullableGuid(node.Element("RedirectNode")),
            Css = NullIfEmpty(node.Element("Css").ValueOrDefault(string.Empty)),
            Javascript = NullIfEmpty(node.Element("Javascript").ValueOrDefault(string.Empty)),
            IsBenchmark = node.Attribute("Benchmark").ValueOrDefault(false),
            IsDisabled = isDisabled,
            Disabled = isDisabled ? existing?.Disabled ?? DateTime.UtcNow : null,
            DisabledByUmbracoUserKey = isDisabled ? existing?.DisabledByUmbracoUserKey ?? ImportUserKey : null,
            Created = existing?.Created ?? DateTime.UtcNow,
            CreatedByUmbracoUserKey = existing?.CreatedByUmbracoUserKey ?? ImportUserKey,
        };
    }

    private IEnumerable<AbTestUmbracoPageVariant> GetPages(XElement? node, AbTest test, AbTest? existingTest, List<uSyncChange> changes)
    {
        foreach (var page in node?.Elements("Page") ?? [])
        {
            var key = page.Attribute("Key").ValueOrDefault(Guid.Empty);
            var contentKey = page.ValueOrDefault(Guid.Empty);
            var nodeId = contentKey == Guid.Empty ? null : _referenceMapper.GetContentId(contentKey);
            if (nodeId is null)
            {
                changes.Add(uSyncChange.Warning("Pages", contentKey.ToString(), $"Content {contentKey} not found, the test won't run on it"));
                continue;
            }

            yield return new AbTestUmbracoPageVariant
            {
                Id = existingTest?.UmbracoPageVariants.FirstOrDefault(x => x.Key == key)?.Id ?? 0,
                Key = key,
                AbTest = test,
                NodeId = nodeId.Value,
                Culture = NullIfEmpty(page.Attribute("Culture").ValueOrDefault(string.Empty)),
            };
        }
    }

    private IEnumerable<AbTestContentType> GetContentTypes(XElement? node, AbTest test, List<uSyncChange> changes)
    {
        foreach (var contentType in node?.Elements("ContentType") ?? [])
        {
            var key = contentType.Attribute("Key").ValueOrDefault(Guid.Empty);
            var documentTypeKey = contentType.ValueOrDefault(Guid.Empty);
            var contentTypeId = documentTypeKey == Guid.Empty ? null : _referenceMapper.GetDocumentTypeId(documentTypeKey);
            if (contentTypeId is null)
            {
                changes.Add(uSyncChange.Warning("ContentTypes", documentTypeKey.ToString(), $"Document type {documentTypeKey} not found, the test won't run on it"));
                continue;
            }

            yield return new AbTestContentType
            {
                Key = key,
                AbTest = test,
                ContentTypeId = contentTypeId.Value,
                Culture = NullIfEmpty(contentType.Attribute("Culture").ValueOrDefault(string.Empty)),
            };
        }
    }

    private static string FormatNumber(float? value)
        => value?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string FormatDate(DateTime? value)
        => value?.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture) ?? string.Empty;

    private static float? GetNullableFloat(XElement? element)
        => float.TryParse(element?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static DateTime? GetNullableDate(XElement? element)
        => DateTime.TryParse(element?.Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var value) ? value : null;

    private static Guid? GetNullableGuid(XElement? element)
        => Guid.TryParse(element?.Value, out var value) && value != Guid.Empty ? value : null;

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrEmpty(value) ? null : value;
}
