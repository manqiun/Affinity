namespace ChatApi.Contracts;

public sealed record ReportDetailResponse(
    ReportResponse Report,
    List<MessageResponse> Evidence);