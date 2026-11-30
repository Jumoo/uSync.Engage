using Umbraco.Engage.Data.AbTesting;
using Umbraco.Engage.Infrastructure.AbTesting.Mappers.Interfaces;
using Umbraco.Engage.Infrastructure.AbTesting.Models;
using Umbraco.Engage.Infrastructure.AbTesting.Repositories.Interfaces;

namespace uSync.Engage.Services;

/// <summary>
///  reads A/B tests and their variants from Engage's tables, not its cache.
/// </summary>
/// <remarks>
///  <c>IAbTestRepository.GetAll()</c> answers from a cache that Engage only refreshes when a
///  test is saved. adding a variant doesn't refresh it, and tests with no pages or document
///  types aren't in it at all. <c>GetById</c> reads the database, and so does this.
/// </remarks>
public class AbTestReader
{
    private readonly IDbAbTestRepository _dbAbTestRepository;
    private readonly IAbTestMapper _abTestMapper;
    private readonly IAbTestVariantRepository _variantRepository;

    public AbTestReader(
        IDbAbTestRepository dbAbTestRepository,
        IAbTestMapper abTestMapper,
        IAbTestVariantRepository variantRepository)
    {
        _dbAbTestRepository = dbAbTestRepository;
        _abTestMapper = abTestMapper;
        _variantRepository = variantRepository;
    }

    public IEnumerable<AbTest> GetAll()
        => _dbAbTestRepository.GetAll().Select(_abTestMapper.Map).ToList();

    public AbTestVariant? GetVariant(long id)
        => _variantRepository.GetById(id);

    public AbTestVariant? GetVariant(Guid key)
        => GetAll().SelectMany(x => x.Variants).FirstOrDefault(x => x.Key == key);
}
