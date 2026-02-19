namespace TABMS.API.Modules.StandardsLibrary.Services;

using TABMS.API.Shared.DTOs;

public interface IStandardsLibraryService
{
    Task<List<StandardReferenceDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<StandardReferenceDto?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<List<StandardReferenceDto>> SearchAsync(StandardsSearchRequest request, CancellationToken cancellationToken = default);
}

public class StandardsLibraryService : IStandardsLibraryService
{
    private static readonly IReadOnlyList<StandardReferenceDto> Catalog = new List<StandardReferenceDto>
    {
        new() { Code = "ISO 9001", Title = "Quality Management Systems", Category = "Quality", Domain = "General", Description = "Requirements for quality management systems and continual improvement.", Region = "Global", Version = "2015", IsMandatory = false },
        new() { Code = "ISO 14001", Title = "Environmental Management Systems", Category = "Environment", Domain = "General", Description = "Framework for environmental management and compliance obligations.", Region = "Global", Version = "2015", IsMandatory = false },
        new() { Code = "ISO 27001", Title = "Information Security Management", Category = "Security", Domain = "IT", Description = "Requirements for establishing, implementing, maintaining and continually improving ISMS.", Region = "Global", Version = "2022", IsMandatory = true },
        new() { Code = "ISO 45001", Title = "Occupational Health and Safety", Category = "Safety", Domain = "Operations", Description = "Requirements for OH&S management systems to improve worker safety.", Region = "Global", Version = "2018", IsMandatory = false },
        new() { Code = "IEC 61508", Title = "Functional Safety of E/E/PE Systems", Category = "Safety", Domain = "Industrial", Description = "Functional safety framework for electrical/electronic/programmable safety-related systems.", Region = "Global", Version = "2010", IsMandatory = true },
        new() { Code = "IEC 62443", Title = "Industrial Communication Networks Security", Category = "Security", Domain = "Industrial", Description = "Cybersecurity standards for industrial automation and control systems.", Region = "Global", Version = "Series", IsMandatory = true },
        new() { Code = "IEC 61850", Title = "Power Utility Automation Communication", Category = "Interoperability", Domain = "Energy", Description = "Communication networks and systems in substations and utility automation.", Region = "Global", Version = "Series", IsMandatory = false },
        new() { Code = "ISO 31000", Title = "Risk Management Guidelines", Category = "Risk", Domain = "General", Description = "Guidelines and principles for enterprise risk management.", Region = "Global", Version = "2018", IsMandatory = false },
        new() { Code = "ISO 21500", Title = "Project Management Guidance", Category = "Governance", Domain = "PMO", Description = "Guidance on project management concepts and processes.", Region = "Global", Version = "2021", IsMandatory = false },
        new() { Code = "IEC 61439", Title = "Low-voltage Switchgear Assemblies", Category = "Electrical", Domain = "Manufacturing", Description = "Requirements for low-voltage switchgear and controlgear assemblies.", Region = "Global", Version = "Series", IsMandatory = true }
    };

    public Task<List<StandardReferenceDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Catalog.ToList());
    }

    public Task<StandardReferenceDto?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var result = Catalog.FirstOrDefault(s => s.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(result);
    }

    public Task<List<StandardReferenceDto>> SearchAsync(StandardsSearchRequest request, CancellationToken cancellationToken = default)
    {
        IEnumerable<StandardReferenceDto> query = Catalog;

        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var q = request.Query.Trim();
            query = query.Where(s =>
                s.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.Description.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(request.Domain))
        {
            query = query.Where(s => s.Domain.Equals(request.Domain, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            query = query.Where(s => s.Category.Equals(request.Category, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(request.Region))
        {
            query = query.Where(s => (s.Region ?? string.Empty).Equals(request.Region, StringComparison.OrdinalIgnoreCase));
        }

        if (request.MandatoryOnly == true)
        {
            query = query.Where(s => s.IsMandatory);
        }

        return Task.FromResult(query.OrderBy(s => s.Code).ToList());
    }
}
