using ChatApi.Contracts;
using ChatApi.Data.Entities;
using ChatApi.Data.Repositories;

namespace ChatApi.Application;

public sealed class ReportService
{
    private readonly IReportRepository _reports;
    private readonly IChatRepository _chats;
    private readonly IMessageRepository _messages;
    private readonly MatchQueue _queue;

    public ReportService(
        IReportRepository reports,
        IChatRepository chats,
        IMessageRepository messages,
        MatchQueue queue)
    {
        _reports = reports;
        _chats = chats;
        _messages = messages;
        _queue = queue;
    }

    public async Task<ReportResponse> CreateAsync(
        Guid userId,
        CreateReportRequest request)
    {
        if (request.ChatId == Guid.Empty)
        {
            throw new ArgumentException(
                "Необходимо указать chatId.");
        }

        if (request.Reason is not
            ("insults" or
             "spam" or
             "inappropriate_content" or
             "other"))
        {
            throw new ArgumentException(
                "Недопустимая причина жалобы.");
        }

        await _queue.Gate.WaitAsync();

        try
        {
            ChatSession? chat =
                await _chats.GetByIdAsync(request.ChatId);

            if (chat is null ||
                (chat.UserOneId != userId &&
                 chat.UserTwoId != userId))
            {
                throw new KeyNotFoundException(
                    "Чат не найден или недоступен.");
            }

            if (chat.Status != "active" &&
                chat.Status != "saved")
            {
                throw new InvalidOperationException(
                    "Нельзя пожаловаться на завершённый чат.");
            }

            bool isTemporary = chat.Status == "active";

            List<Message> messages =
                await _messages.GetByChatIdAsync(chat.Id);

            if (isTemporary)
            {
                if (request.MessageId is not null)
                {
                    throw new ArgumentException(
                        "Для временного чата messageId не нужен.");
                }
            }
            else
            {
                if (request.MessageId is null)
                {
                    throw new ArgumentException(
                        "Необходимо указать сообщение.");
                }

                Message? message = messages
                    .FirstOrDefault(m =>
                        m.Id == request.MessageId.Value);

                if (message is null)
                {
                    throw new KeyNotFoundException(
                        "Сообщение не найдено.");
                }

                if (message.SenderId == userId)
                {
                    throw new ArgumentException(
                        "Нельзя пожаловаться на своё сообщение.");
                }

                messages = new List<Message>
                {
                    message,
                };
            }

            Report report = new()
            {
                Id = Guid.NewGuid(),
                ChatId = chat.Id,
                ReporterId = userId,
                MessageId = request.MessageId,
                Reason = request.Reason,
                Status = "pending",
                CreatedAt = DateTime.UtcNow,
            };

            await _reports.CreateAsync(
                report,
                messages,
                isTemporary);

            return ToResponse(report);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<List<ReportResponse>> GetAllAsync()
    {
        List<Report> reports =
            await _reports.GetAllAsync();

        return reports
            .Select(ToResponse)
            .ToList();
    }

    public async Task<ReportDetailResponse> GetDetailAsync(
        Guid reportId)
    {
        await _queue.Gate.WaitAsync();

        try
        {
            Report? report =
                await _reports.GetByIdAsync(reportId);

            if (report is null)
            {
                throw new KeyNotFoundException(
                    "Жалоба не найдена.");
            }

            List<ReportEvidence> evidence =
                await _reports.GetEvidenceAsync(reportId);

            return new ReportDetailResponse(
                ToResponse(report),
                evidence.Select(e => new MessageResponse(
                    e.OriginalMessageId,
                    report.ChatId,
                    e.SenderId,
                    e.Body,
                    e.SentAt))
                .ToList());
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    public async Task<ReportResponse> ReviewAsync(
        Guid reportId,
        string? status)
    {
        if (status is not ("resolved" or "rejected"))
        {
            throw new ArgumentException(
                "Статус должен быть resolved или rejected.");
        }

        await _queue.Gate.WaitAsync();

        try
        {
            Report? report =
                await _reports.GetByIdAsync(reportId);

            if (report is null)
            {
                throw new KeyNotFoundException(
                    "Жалоба не найдена.");
            }

            if (report.Status != "pending")
            {
                throw new InvalidOperationException(
                    "Жалоба уже рассмотрена.");
            }

            await _reports.ReviewAsync(report, status);

            return ToResponse(report);
        }
        finally
        {
            _queue.Gate.Release();
        }
    }

    private static ReportResponse ToResponse(
        Report report)
    {
        return new ReportResponse(
            report.Id,
            report.ChatId,
            report.MessageId,
            report.Reason,
            report.Status,
            report.CreatedAt,
            report.ReviewedAt);
    }
}