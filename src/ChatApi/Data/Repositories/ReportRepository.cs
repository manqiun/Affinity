using ChatApi.Data.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ChatApi.Data.Repositories;

public sealed class ReportRepository : IReportRepository
{
    private readonly AffinityDbContext _db;

    public ReportRepository(AffinityDbContext db)
    {
        _db = db;
    }

    public async Task<List<Report>> GetAllAsync()
    {
        return await _db.Reports
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<Report?> GetByIdAsync(Guid reportId)
    {
        return await _db.Reports
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == reportId);
    }

    public async Task<List<ReportEvidence>> GetEvidenceAsync(
        Guid reportId)
    {
        return await _db.ReportEvidence
            .AsNoTracking()
            .Where(e => e.ReportId == reportId)
            .OrderBy(e => e.SentAt)
            .ThenBy(e => e.OriginalMessageId)
            .ToListAsync();
    }

    public async Task CreateAsync(
        Report report,
        IReadOnlyCollection<Message> messages,
        bool isTemporary)
    {
        await using IDbContextTransaction transaction =
            await _db.Database.BeginTransactionAsync();

        if (isTemporary)
        {
            bool alreadyReported = await _db.Reports
                .AnyAsync(r =>
                    r.ChatId == report.ChatId &&
                    r.ReporterId == report.ReporterId &&
                    r.MessageId == null);

            if (alreadyReported)
            {
                throw new InvalidOperationException(
                    "Вы уже отправили жалобу на этот чат.");
            }
        }

        _db.Reports.Add(report);

        IEnumerable<ReportEvidence> evidence =
            messages.Select(m => new ReportEvidence
            {
                Id = Guid.NewGuid(),
                ReportId = report.Id,
                OriginalMessageId = m.Id,
                SenderId = m.SenderId,
                Body = m.Body,
                SentAt = m.SentAt,
            });

        _db.ReportEvidence.AddRange(evidence);

        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
    }

    public async Task ReviewAsync(
        Report report,
        string status)
    {
        await using IDbContextTransaction transaction =
            await _db.Database.BeginTransactionAsync();

        DateTime reviewedAt = DateTime.UtcNow;

        int updated = await _db.Reports
            .Where(r =>
                r.Id == report.Id &&
                r.Status == "pending")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.Status, status)
                .SetProperty(
                    r => r.ReviewedAt, reviewedAt));

        if (updated != 1)
        {
            throw new InvalidOperationException(
                "Жалоба уже рассмотрена.");
        }

        await _db.ReportEvidence
            .Where(e => e.ReportId == report.Id)
            .ExecuteDeleteAsync();

        bool hasOpenReports = await _db.Reports
            .AnyAsync(r =>
                r.ChatId == report.ChatId &&
                r.Status == "pending");

        bool chatEnded = await _db.ChatSessions
            .AnyAsync(c =>
                c.Id == report.ChatId &&
                c.Status == "ended");

        if (!hasOpenReports && chatEnded)
        {
            await _db.Messages
                .Where(m => m.ChatId == report.ChatId)
                .ExecuteDeleteAsync();
        }

        await transaction.CommitAsync();

        report.Status = status;
        report.ReviewedAt = reviewedAt;

        if (!hasOpenReports && chatEnded)
        {
            report.MessageId = null;
        }
    }
}