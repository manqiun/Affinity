using ChatApi.Data.Entities;

namespace ChatApi.Data.Repositories;

public interface IReportRepository
{
    Task<List<Report>> GetAllAsync();

    Task<Report?> GetByIdAsync(Guid reportId);

    Task<List<ReportEvidence>> GetEvidenceAsync(
        Guid reportId);

    Task CreateAsync(
        Report report,
        IReadOnlyCollection<Message> messages,
        bool isTemporary);

    Task ReviewAsync(
        Report report,
        string status);
}