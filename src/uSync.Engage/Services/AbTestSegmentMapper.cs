using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;
using Umbraco.Engage.Data.UmbracoSegments;
using Umbraco.Engage.Infrastructure.AbTesting;
using Umbraco.Engage.Infrastructure.AbTesting.Models;
using Umbraco.Engage.Infrastructure.AbTesting.Repositories.Interfaces;

using uSync.Core.Mapping;

namespace uSync.Engage.Services;

/// <summary>
///  maps the content segments of A/B test variants between sites.
/// </summary>
/// <remarks>
///  Engage names a variant's segment after its numeric id (engage_ab-testing_8), which is
///  different on every site. in uSync files it's written with the variant's key instead
///  (engage_ab-testing_key_{key}), and turned back into this site's id on import.
///
///  the key form has a letter straight after the prefix, Engage reads its segments with
///  'prefix + digits', which a key (a guid can start with digits) could otherwise match.
///
///  content is imported before A/B tests, so the first time a test comes to a site its
///  variants don't exist when the content does, and the content keeps the key form. the A/B
///  test import then moves those values onto the variant's segment (<see cref="MoveKeyedValues"/>).
/// </remarks>
public class AbTestSegmentMapper : ISyncSegmentMapper
{
    private const string KeyMarker = "key_";

    private readonly IAbTestRepository _abTestRepository;
    private readonly IAbTestingSegmentNameProvider _segmentNameProvider;
    private readonly IContentService _contentService;
    private readonly IPropertyDataRepository _propertyDataRepository;
    private readonly ILogger<AbTestSegmentMapper> _logger;

    public AbTestSegmentMapper(
        IAbTestRepository abTestRepository,
        IAbTestingSegmentNameProvider segmentNameProvider,
        IContentService contentService,
        IPropertyDataRepository propertyDataRepository,
        ILogger<AbTestSegmentMapper> logger)
    {
        _abTestRepository = abTestRepository;
        _segmentNameProvider = segmentNameProvider;
        _contentService = contentService;
        _propertyDataRepository = propertyDataRepository;
        _logger = logger;
    }

    private string Prefix => _segmentNameProvider.VariantSegmentPrefix;

    public bool IsMapper(string segment)
        => segment.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    public Task<string> GetExportSegmentAsync(string segment)
    {
        if (!long.TryParse(segment.AsSpan(Prefix.Length), out var id))
            return Task.FromResult(segment);

        var variant = GetVariants().FirstOrDefault(x => x.Id == id);
        return Task.FromResult(variant is null ? segment : KeySegment(variant.Key));
    }

    public Task<string> GetImportSegmentAsync(string segment)
    {
        var key = GetKey(segment);
        if (key is null) return Task.FromResult(segment);

        var variant = GetVariants().FirstOrDefault(x => x.Key == key);
        return Task.FromResult(variant is null || variant.Id == 0 ? segment : IdSegment(variant.Id));
    }

    /// <summary>
    ///  move any values content was imported with before this test's variants existed
    ///  (still in the key form) onto the variants' segments.
    /// </summary>
    /// <returns>the names of the pages that were changed.</returns>
    public IEnumerable<string> MoveKeyedValues(AbTest test)
    {
        var moves = test.Variants
            .Where(x => x.Id > 0)
            .ToDictionary(x => KeySegment(x.Key), x => IdSegment(x.Id), StringComparer.OrdinalIgnoreCase);

        if (moves.Count == 0) return [];

        var changed = new List<string>();

        foreach (var nodeId in test.UmbracoPageVariants.Select(x => x.NodeId).Distinct())
        {
            var content = _contentService.GetById(nodeId);
            if (content is null) continue;

            try
            {
                var republish = content.Published && !content.Edited;

                if (MoveValues(content, moves))
                {
                    SaveContent(content, republish);

                    // setting a value to null leaves an empty row, which would export as a
                    // second value for the variant's segment. Engage's own clean up removes
                    // the rows (from every version) and refreshes the content cache.
                    _propertyDataRepository.DeleteSegmentData(moves.Keys, [nodeId]);

                    changed.Add(content.Name ?? nodeId.ToString());
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to move A/B test variant values on {content}", content.Name);
            }
        }

        return changed;
    }

    private static bool MoveValues(IContent content, IDictionary<string, string> moves)
    {
        var changed = false;

        foreach (var property in content.Properties)
        {
            foreach (var value in property.Values.ToList())
            {
                if (value.Segment is null || !moves.TryGetValue(value.Segment, out var target))
                    continue;

                content.SetValue(property.Alias, value.EditedValue, value.Culture, target);
                changed = true;
            }
        }

        return changed;
    }

    /// <remarks>
    ///  publishes again if the page was published with nothing waiting, so the moved values
    ///  are live like the rest of the page (uSync has just imported it). otherwise only saves,
    ///  so this doesn't publish someone's unfinished edits.
    /// </remarks>
    private void SaveContent(IContent content, bool republish)
    {
        _contentService.Save(content);

        if (!republish) return;

        var cultures = content.ContentType.VariesByCulture()
            ? content.PublishedCultures.ToArray()
            : ["*"];

        _contentService.Publish(content, cultures);
    }

    private IEnumerable<AbTestVariant> GetVariants()
        => _abTestRepository.GetAll().SelectMany(x => x.Variants);

    private string KeySegment(Guid key) => $"{Prefix}{KeyMarker}{key:D}";

    private string IdSegment(long id) => $"{Prefix}{id}";

    private Guid? GetKey(string segment)
    {
        var rest = segment.AsSpan(Prefix.Length);
        if (!rest.StartsWith(KeyMarker, StringComparison.OrdinalIgnoreCase)) return null;
        return Guid.TryParse(rest[KeyMarker.Length..], out var key) ? key : null;
    }
}
